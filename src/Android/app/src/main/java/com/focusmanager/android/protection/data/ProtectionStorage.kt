package com.focusmanager.android.protection.data

import android.database.sqlite.SQLiteException
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileSessionRow
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.protection.domain.AllowanceStatus
import com.focusmanager.android.protection.domain.DeviceCalendar
import com.focusmanager.android.protection.domain.EmergencyAllowance
import com.focusmanager.android.protection.domain.EmergencyCommit
import com.focusmanager.android.protection.domain.EmergencyConfig
import com.focusmanager.android.protection.domain.EmergencyExit
import com.focusmanager.android.protection.domain.EmergencyLedger
import com.focusmanager.android.protection.domain.EmergencyLedgerSnapshot
import com.focusmanager.android.protection.domain.EmergencyState
import com.focusmanager.android.protection.domain.EmergencyStatus
import com.focusmanager.android.protection.domain.EmergencyWaitSnapshot
import com.focusmanager.android.protection.domain.ExitChallenge
import com.focusmanager.android.protection.domain.ExitChallengeStatus
import com.focusmanager.android.protection.domain.PhraseInputMethod
import com.focusmanager.android.protection.domain.PhraseResult
import com.focusmanager.android.protection.domain.ProtectionLevel
import com.focusmanager.android.protection.domain.RecoveryLanguage
import com.focusmanager.android.protection.domain.VisibleWaitSnapshot
import com.focusmanager.android.protection.domain.WaitScreenState
import com.focusmanager.android.triggers.core.ProtectedClock
import java.time.DateTimeException
import java.time.LocalDate
import java.util.UUID
import java.util.concurrent.Callable
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** Local Room adapters; no service, UI, platform protection or system session caller. */
internal class ProtectionStorage(
    private val database: FocusManagerDatabase,
    private val clock: ProtectedClock,
    private val calendar: DeviceCalendar,
) {
    private val dao = database.protectionDao()
    private val version = ProtectionStorageCodec.currentVersion

    suspend fun started(sessionId: String): ProtectionRead<StartedProtection> = transaction { readStarted(sessionId) }

    suspend fun settings(): ProtectionRead<VersionedEmergencySettings> = transaction { readSettings() }

    suspend fun uses(): ProtectionRead<Map<LocalDate, Int>> = transaction { readUses() }

    /** Explicit local initialization/change, never an implicit repair, reset or debit. */
    suspend fun saveSettings(config: EmergencyConfig): ProtectionRead<VersionedEmergencySettings> = transaction {
        if (config.validate().isNotEmpty()) return@transaction ProtectionRead.Corrupt
        val old = readSettings()
        val previous = when (old) {
            is ProtectionRead.Valid -> old.value
            ProtectionRead.Missing -> null
            else -> return@transaction old
        }
        if (previous?.config == config) return@transaction ProtectionRead.Valid(previous)
        if (previous?.revision == Long.MAX_VALUE) return@transaction ProtectionRead.Unavailable
        val next = VersionedEmergencySettings((previous?.revision ?: 0) + 1, config)
        dao.putSettings(EmergencySettingsRow(stateVersion = version, payload = ProtectionStorageCodec.settings(next)))
        ProtectionRead.Valid(next)
    }

    /**
     * The no-side-effect storage side of a future authorized start. No code calls it from the app.
     * Capture the immutable authority with the row, never backfill a retained session.
     */
    suspend fun insertWithStartedProtection(
        session: ProfileSessionRow, expectedProfileRevision: Long, snapshot: StartedProtection,
    ): ProtectionRead<StartedProtection> =
        transaction {
            val p = dao.profile(session.profileId) ?: return@transaction ProtectionRead.Missing
            if (session.id.isBlank() || session.startedAtEpochMs < 0 ||
                ProfileSessionSource.entries.none { it.wire == session.source } ||
                p.schemaVersion != 1 || p.revision != expectedProfileRevision || p.protectionLevel != snapshot.protection.level.name.lowercase() ||
                p.mode !in setOf("blocklist", "allowlist") || !ProtectionStorageCodec.valid(snapshot) ||
                snapshot.deadline?.isPending(clock.read()) == false || dao.hasSession(p.id) || dao.session(session.id) != null
            ) return@transaction ProtectionRead.Unavailable
            if ((snapshot.protection.friction?.requiredPhrase?.length ?: 0) > ProtectionStorageCodec.maximumPayloadChars) {
                return@transaction ProtectionRead.Unavailable
            }
            // Validate the exact stored representation, including escaping, before either row exists.
            val metadata = StartedProtectionRow(session.id, version, ProtectionStorageCodec.started(snapshot))
            if (ProtectionStorageCodec.started(metadata) != ProtectionRead.Valid(snapshot)) {
                return@transaction ProtectionRead.Unavailable
            }
            dao.insertSession(session)
            dao.insertStarted(metadata)
            ProtectionRead.Valid(snapshot)
        }

    suspend fun openExitChallenge(sessionId: String, kind: SavedWaitKind, language: RecoveryLanguage): ProtectionRead<LocalExitChallenge> =
        transaction {
            val subject = when (val loaded = subject(sessionId)) {
                is ProtectionRead.Valid -> loaded.value
                else -> return@transaction loaded.problem()
            }
            val config = subject.snapshot.protection
            val required = when (kind) {
                SavedWaitKind.Friction -> config.friction?.takeIf { config.level == ProtectionLevel.Friction }?.waitSeconds?.times(1_000L)
                SavedWaitKind.Recovery -> config.password?.takeIf { config.level == ProtectionLevel.Password }?.recoveryWaitMinutes?.times(60_000L)
                SavedWaitKind.Emergency -> null
            } ?: return@transaction ProtectionRead.Unavailable
            val data = when (val loaded = findOrCreateWait(sessionId, kind, required, null)) {
                is ProtectionRead.Valid -> loaded.value
                else -> return@transaction loaded.problem()
            }
            val saved = VisibleWaitSnapshot(data.creditedMillis)
            val machine = when (kind) {
                SavedWaitKind.Friction -> ExitChallenge.friction(checkNotNull(config.friction), clock, saved)
                SavedWaitKind.Recovery -> ExitChallenge.recovery(checkNotNull(config.password), language, clock, saved)
                SavedWaitKind.Emergency -> error("Only an emergency handle can open this wait")
            }
            ProtectionRead.Valid(ExitHandle(subject, kind, data, machine))
        }

    suspend fun openEmergency(sessionId: String): ProtectionRead<LocalEmergency> = transaction {
        val subject = when (val loaded = subject(sessionId)) {
            is ProtectionRead.Valid -> loaded.value
            else -> return@transaction loaded.problem()
        }
        if (subject.snapshot.protection.level != ProtectionLevel.Strict || !hasPendingDeadline(subject)) {
            return@transaction ProtectionRead.Unavailable
        }
        val policy = when (val loaded = readSettings()) {
            is ProtectionRead.Valid -> loaded.value
            else -> return@transaction loaded.problem()
        }
        val ledger = readUses()
        if (ledger !is ProtectionRead.Valid) return@transaction ledger.problem()
        if (!policy.config.enabled) return@transaction ProtectionRead.Unavailable
        val required = policy.config.delayMinutes * 60_000L
        val existing = readWait(sessionId, SavedWaitKind.Emergency)
        val peek = when (val loaded = findOrCreateWait(sessionId, SavedWaitKind.Emergency, required, policy.revision, persistNew = false)) {
            is ProtectionRead.Valid -> loaded.value
            else -> return@transaction loaded.problem()
        }
        val allowance = BoundAllowance(subject, policy, peek)
        val machine = EmergencyExit(sessionId, subject.snapshot.protection, clock, calendar, allowance)
        val result = machine.request(EmergencyWaitSnapshot(sessionId, policy.config, VisibleWaitSnapshot(peek.creditedMillis)))
        if (result.state != EmergencyState.Waiting) return@transaction ProtectionRead.Unavailable
        if (existing == ProtectionRead.Missing) {
            dao.putWait(ResumableWaitRow(sessionId, SavedWaitKind.Emergency.key, version, ProtectionStorageCodec.wait(peek)))
        }
        ProtectionRead.Valid(EmergencyHandle(subject, policy, peek, machine))
    }

    /** Deliberately discard a stale, readable checkpoint; never overwrite damaged or future records. */
    suspend fun discardStaleEmergencyWait(sessionId: String): ProtectionRead<Unit> = transaction {
        val subject = subject(sessionId)
        if (subject !is ProtectionRead.Valid) return@transaction subject.problem()
        val policy = readSettings()
        if (policy !is ProtectionRead.Valid) return@transaction policy.problem()
        val checkpoint = readWait(sessionId, SavedWaitKind.Emergency)
        if (checkpoint !is ProtectionRead.Valid) return@transaction checkpoint.problem()
        if (checkpoint.value.policyRevision == policy.value.revision) return@transaction ProtectionRead.Unavailable
        dao.removeWait(sessionId, SavedWaitKind.Emergency.key)
        ProtectionRead.Valid(Unit)
    }

    internal interface LocalExitChallenge {
        suspend fun report(screen: WaitScreenState): ProtectionRead<ExitChallengeStatus>
        suspend fun evaluate(): ProtectionRead<ExitChallengeStatus>
        suspend fun phrase(text: String, method: PhraseInputMethod): ProtectionRead<PhraseResult>
        suspend fun cancel(): ProtectionRead<Unit>
    }

    internal interface LocalEmergency {
        suspend fun report(screen: WaitScreenState): ProtectionRead<EmergencyStatus>
        suspend fun evaluate(): ProtectionRead<EmergencyStatus>
        suspend fun confirm(): ProtectionRead<EmergencyStatus>
        suspend fun cancel(): ProtectionRead<EmergencyStatus>
    }

    private inner class ExitHandle(
        private val subject: Subject, private val kind: SavedWaitKind, private val data: StoredWait,
        private val machine: ExitChallenge,
    ) : LocalExitChallenge {
        private val gate = Mutex()
        private var usable = true

        override suspend fun report(screen: WaitScreenState): ProtectionRead<ExitChallengeStatus> = apply { machine.reportScreen(screen) }
        override suspend fun evaluate(): ProtectionRead<ExitChallengeStatus> = apply { machine.evaluate() }
        override suspend fun phrase(text: String, method: PhraseInputMethod): ProtectionRead<PhraseResult> = apply { machine.submitPhrase(text, method) }

        override suspend fun cancel(): ProtectionRead<Unit> = apply(cancel = true) { machine.cancel() }

        private suspend fun <T> apply(cancel: Boolean = false, change: () -> T): ProtectionRead<T> = gate.withLock {
            var completed = false
            try {
                val result = transaction {
                    if (!usable || !sameSubject(subject)) return@transaction ProtectionRead.Unavailable
                    val current = readWait(subject.row.id, kind)
                    if (current !is ProtectionRead.Valid) return@transaction current.problem()
                    if (!sameWait(current.value, data)) return@transaction ProtectionRead.Unavailable
                    val updated = change()
                    if (cancel) dao.removeWait(subject.row.id, kind.key)
                    else persistWait(subject.row.id, kind, current.value, machine.saveProgress().creditedMillis)
                    ProtectionRead.Valid(updated)
                }
                completed = !cancel && result is ProtectionRead.Valid
                result
            } finally {
                if (!completed) usable = false
            }
        }
    }

    private inner class EmergencyHandle(
        private val subject: Subject, private val policy: VersionedEmergencySettings, private val data: StoredWait,
        private val machine: EmergencyExit,
    ) : LocalEmergency {
        private val gate = Mutex()
        private var usable = true

        override suspend fun report(screen: WaitScreenState): ProtectionRead<EmergencyStatus> = apply { machine.reportScreen(screen) }
        override suspend fun evaluate(): ProtectionRead<EmergencyStatus> = apply { machine.evaluate() }
        /** Only the explicit final invocation can request the selected-session transaction. */
        override suspend fun confirm(): ProtectionRead<EmergencyStatus> = apply { machine.confirm() }
        override suspend fun cancel(): ProtectionRead<EmergencyStatus> = apply(cancel = true) { machine.cancel() }

        private suspend fun apply(cancel: Boolean = false, change: () -> EmergencyStatus): ProtectionRead<EmergencyStatus> =
            gate.withLock {
                var completed = false
                try {
                    val result = transaction {
                        if (!usable || !sameSubject(subject)) return@transaction ProtectionRead.Unavailable
                        if (!cancel) {
                            if (!hasPendingDeadline(subject)) return@transaction ProtectionRead.Unavailable
                            val live = readSettings()
                            if (live !is ProtectionRead.Valid) return@transaction live.problem()
                            if (live.value != policy) return@transaction ProtectionRead.Unavailable
                            val ledger = readUses()
                            if (ledger !is ProtectionRead.Valid) return@transaction ledger.problem()
                        }
                        val local = readWait(subject.row.id, SavedWaitKind.Emergency)
                        if (local !is ProtectionRead.Valid) return@transaction local.problem()
                        if (!sameWait(local.value, data)) {
                            return@transaction ProtectionRead.Unavailable
                        }
                        val updated = change()
                        when (updated.state) {
                            EmergencyState.Waiting -> {
                                val saved = checkNotNull(machine.saveWait())
                                persistWait(subject.row.id, SavedWaitKind.Emergency, local.value, saved.progress.creditedMillis)
                            }
                            EmergencyState.Cancelled -> dao.removeWait(subject.row.id, SavedWaitKind.Emergency.key)
                            EmergencyState.Granted, EmergencyState.Denied, EmergencyState.Idle -> Unit
                        }
                        ProtectionRead.Valid(updated)
                    }
                    completed = result is ProtectionRead.Valid && result.value.state == EmergencyState.Waiting
                    result
                } finally {
                    if (!completed) usable = false
                }
            }
    }

    /** Only EmergencyExit can reach this port, while the parent Room transaction is open. */
    private inner class BoundAllowance(
        private val subject: Subject, private val captured: VersionedEmergencySettings, private val wait: StoredWait,
    ) : EmergencyAllowance {
        override val settings: EmergencyConfig
            get() = (readSettings() as? ProtectionRead.Valid)?.value?.config ?: captured.config.copy(enabled = false)
        override val stateLost: Boolean
            get() = readUses() !is ProtectionRead.Valid

        override fun status(deviceDate: LocalDate): AllowanceStatus? =
            (readUses() as? ProtectionRead.Valid)?.value?.let { values ->
                val current = settings
                if (current.validate().isNotEmpty()) null else EmergencyLedger(current, EmergencyLedgerSnapshot(values)).status(deviceDate)
            }

        override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig): EmergencyCommit {
            check(database.inTransaction())
            if (sessionId != subject.row.id || !sameSubject(subject) || !hasPendingDeadline(subject)) {
                return EmergencyCommit.SessionNotActive
            }
            val local = readWait(sessionId, SavedWaitKind.Emergency)
            if (local !is ProtectionRead.Valid || !sameWait(local.value, wait)) return EmergencyCommit.SessionNotActive
            val current = readSettings()
            if (current !is ProtectionRead.Valid) return EmergencyCommit.AllowanceUnavailable
            if (current.value != captured || current.value.config != expectedSettings) return EmergencyCommit.SettingsChanged
            val counts = readUses()
            if (counts !is ProtectionRead.Valid) return EmergencyCommit.AllowanceUnavailable
            val quota = EmergencyLedger(expectedSettings, EmergencyLedgerSnapshot(counts.value))
            val credit = quota.tryCommit(sessionId, deviceDate, expectedSettings)
            if (credit != EmergencyCommit.Committed) return credit
            val count = checkNotNull(quota.snapshot().usesByDate?.get(deviceDate))
            dao.putUse(EmergencyUseRow(deviceDate.toString(), version, ProtectionStorageCodec.uses(count)))
            // Throw rather than return rejection: Room must roll back a debit if ending fails.
            val row = subject.row
            if (dao.finishSelected(row.id, row.profileId, row.source, row.startedAtEpochMs) != 1) throw CommitAborted()
            return EmergencyCommit.Committed
        }
    }

    private data class Subject(val row: ProfileSessionRow, val snapshot: StartedProtection, val metadata: StartedProtectionRow)
    private fun subject(id: String): ProtectionRead<Subject> {
        val row = dao.session(id) ?: return ProtectionRead.Missing
        if (dao.wrongStartedTypes(id)) return ProtectionRead.Corrupt
        val metadata = dao.started(id) ?: return ProtectionRead.Missing
        if (ProfileSessionSource.entries.none { it.wire == row.source }) return ProtectionRead.Unavailable
        val snapshot = ProtectionStorageCodec.started(metadata)
        return if (snapshot is ProtectionRead.Valid) ProtectionRead.Valid(Subject(row, snapshot.value, metadata)) else snapshot.problem()
    }

    private fun sameSubject(subject: Subject): Boolean =
        dao.session(subject.row.id) == subject.row && !dao.wrongStartedTypes(subject.row.id) && dao.started(subject.row.id) == subject.metadata

    // The DAO lookup already binds the exact session and wait kind. Credited time can advance independently.
    private fun sameWait(now: StoredWait, captured: StoredWait): Boolean =
        now.id == captured.id && now.requiredMillis == captured.requiredMillis && now.policyRevision == captured.policyRevision
    private fun hasPendingDeadline(subject: Subject): Boolean = subject.snapshot.deadline?.isPending(clock.read()) == true

    private fun readStarted(id: String): ProtectionRead<StartedProtection> =
        if (dao.wrongStartedTypes(id)) ProtectionRead.Corrupt
        else dao.started(id)?.let(ProtectionStorageCodec::started) ?: ProtectionRead.Missing

    private fun readSettings(): ProtectionRead<VersionedEmergencySettings> {
        if (dao.wrongSettingsTypes()) return ProtectionRead.Corrupt
        val rows = dao.settings()
        if (rows.isEmpty()) return ProtectionRead.Missing
        if (rows.size != 1) return ProtectionRead.Corrupt
        return ProtectionStorageCodec.settings(rows.single())
    }

    private fun readUses(): ProtectionRead<Map<LocalDate, Int>> {
        if (dao.wrongUseTypes()) return ProtectionRead.Corrupt
        val data = linkedMapOf<LocalDate, Int>()
        for (row in dao.uses()) {
            val date = try { LocalDate.parse(row.deviceDate) } catch (_: DateTimeException) { return ProtectionRead.Corrupt }
            if (date.toString() != row.deviceDate) return ProtectionRead.Corrupt
            val entry = ProtectionStorageCodec.uses(row)
            if (entry !is ProtectionRead.Valid) return entry.problem()
            data[date] = entry.value
        }
        return ProtectionRead.Valid(data)
    }

    private fun readWait(sessionId: String, kind: SavedWaitKind): ProtectionRead<StoredWait> =
        if (dao.wrongWaitTypes(sessionId, kind.key)) ProtectionRead.Corrupt
        else dao.wait(sessionId, kind.key)?.let(ProtectionStorageCodec::wait) ?: ProtectionRead.Missing

    private fun findOrCreateWait(
        sessionId: String, kind: SavedWaitKind, required: Long, revision: Long?, persistNew: Boolean = true,
    ): ProtectionRead<StoredWait> = when (val stored = readWait(sessionId, kind)) {
        ProtectionRead.Missing -> {
            val fresh = StoredWait(UUID.randomUUID().toString(), 0, required, revision)
            if (persistNew) dao.putWait(ResumableWaitRow(sessionId, kind.key, version, ProtectionStorageCodec.wait(fresh)))
            ProtectionRead.Valid(fresh)
        }
        is ProtectionRead.Valid -> if (stored.value.requiredMillis == required && stored.value.policyRevision == revision) stored
            else ProtectionRead.Unavailable
        else -> stored
    }

    private fun persistWait(sessionId: String, kind: SavedWaitKind, old: StoredWait, credit: Long) {
        // Concurrent handles never add their independently measured time together.
        val next = old.copy(creditedMillis = maxOf(old.creditedMillis, credit))
        if (old != next) dao.putWait(ResumableWaitRow(sessionId, kind.key, version, ProtectionStorageCodec.wait(next)))
    }

    private suspend fun <T> transaction(action: () -> ProtectionRead<T>): ProtectionRead<T> = withContext(Dispatchers.IO) {
        try {
            database.runInTransaction(Callable { action() })
        } catch (_: SQLiteException) {
            ProtectionRead.Unavailable
        } catch (_: CommitAborted) {
            ProtectionRead.Unavailable
        }
    }

    private class CommitAborted : RuntimeException()
}

private fun ProtectionRead<*>.problem(): ProtectionRead<Nothing> = when (this) {
    is ProtectionRead.Valid -> error("Not a storage problem")
    ProtectionRead.Missing -> ProtectionRead.Missing
    ProtectionRead.Corrupt -> ProtectionRead.Corrupt
    ProtectionRead.UnsupportedVersion -> ProtectionRead.UnsupportedVersion
    ProtectionRead.Unavailable -> ProtectionRead.Unavailable
}
