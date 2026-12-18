package com.focusmanager.android.profiles.data

import android.database.sqlite.SQLiteException
import androidx.room.withTransaction
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ActiveProfileEditGuard
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileMutation
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.sites.SiteInputNormalizer
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import com.focusmanager.android.triggers.data.ManualProfileTimerBinding
import com.focusmanager.android.triggers.data.decode
import com.focusmanager.android.triggers.data.encode
import com.focusmanager.android.triggers.data.schedule.NormalProfileScheduleDefinition
import com.focusmanager.android.triggers.data.schedule.NormalProfileScheduleRead
import com.focusmanager.android.triggers.data.schedule.ProfileScheduleSetRow
import com.focusmanager.android.triggers.data.schedule.ProfileScheduleWindowRow
import com.focusmanager.android.triggers.data.schedule.ScheduleDefinitionCodec
import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.data.schedule.activation.FiniteScheduleLeaseClock
import com.focusmanager.android.triggers.data.schedule.activation.SCHEDULE_LEASE_CODEC_VERSION
import com.focusmanager.android.triggers.data.schedule.activation.SCHEDULE_TERMINAL_COMPLETED
import com.focusmanager.android.triggers.data.schedule.activation.SCHEDULE_TERMINAL_SUPPRESSED
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLeaseProgress
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLeaseResult
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLeaseRow
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLeaseTick
import com.focusmanager.android.triggers.data.schedule.activation.OrdinaryParticipationIdentity
import com.focusmanager.android.triggers.data.schedule.activation.OrdinaryScheduleParticipationKey
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleParticipationIntent
import com.focusmanager.android.triggers.data.schedule.activation.SCHEDULE_ONLY_SESSION_SOURCE
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlyAdmission
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySession
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySessionKey
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySessionResult
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlyStartRequest
import com.focusmanager.android.triggers.data.schedule.activation.openExactScheduleOnlyWindow
import com.focusmanager.android.triggers.data.schedule.activation.supportedScheduleOpenings
import com.focusmanager.android.triggers.data.schedule.activation.VisibleCalendarPlan
import com.focusmanager.android.triggers.data.schedule.activation.VisibleScheduleOpportunity
import com.focusmanager.android.triggers.data.schedule.activation.OwnedScheduleCard
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleMountSnapshot
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleExpiryPlan
import com.focusmanager.android.triggers.data.schedule.activation.planScheduleExpiry
import com.focusmanager.android.triggers.data.schedule.activation.elapsedDeadlineOrNull
import java.time.Instant
import java.time.DateTimeException
import java.util.UUID
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map

data class ProfileSettings(
    val name: String,
    val mode: ProfileMode = ProfileMode.ALLOWLIST,
    val sortOrder: Int = 0,
    val protectionLevel: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL,
)

data class StoredProfile(
    val id: String,
    val settings: ProfileSettings,
    val applications: List<String>,
    val websites: List<String>,
    val schemaVersion: Int,
    val createdAtEpochMs: Long,
    val updatedAtEpochMs: Long,
    val revision: Long,
) {
    fun asRules() = ProfileRules(id, settings.mode, applications, websites)
}

data class ActiveProfileSession(
    val id: String,
    val profileId: String,
    val source: ProfileSessionSource,
    val startedAtEpochMs: Long,
)

// Trigger-identified sessions will be defined with the trigger runtime. Do not infer sources.
enum class ProfileSessionSource(internal val wire: String) {
    MANUAL("manual"),
    AUTO_START("autoStart"),
}

enum class StartupProfileMode(internal val wire: String) {
    LAST_USED("lastUsed"),
    EXPLICIT("explicit"),
}

data class AndroidStartupSelection(
    val enabled: Boolean = false,
    val mode: StartupProfileMode = StartupProfileMode.LAST_USED,
    val explicitProfileIds: List<String> = emptyList(),
)

/** The sole enforcement view. Startup preference and legacy baseline state are deliberately absent. */
data class ScheduleEnforcementOwner(val profileId: String, val sessionId: String)

data class ActiveProfileSet(
    val sessions: List<ActiveProfileSession>,
    val rules: List<ProfileRules>,
    /** Persisted rows retained for T103 or future readers; not an authorization to enforce. */
    val hasUnsupportedSessions: Boolean = false,
    val verifiedSchedules: List<ScheduleEnforcementOwner> = emptyList(),
) {
    val hasEnforcementOwners: Boolean get() = sessions.isNotEmpty() || verifiedSchedules.isNotEmpty()

    fun enforcementProfileIds(): Set<String> = buildSet {
        sessions.forEach { add(it.profileId) }
        verifiedSchedules.forEach { add(it.profileId) }
    }
}

enum class ProfileCloseResult { ENDED, NOT_FOUND, PROTECTED, UNAVAILABLE }

data class ProfileStorageSnapshot(
    val profiles: List<StoredProfile>,
    val sessions: List<ActiveProfileSession>,
    /** Null means saved preferences are unreadable, not Off; preserve the stored values. */
    val startup: AndroidStartupSelection?,
    val activeProfileIds: Set<String> = sessions.mapTo(linkedSetOf(), ActiveProfileSession::profileId),
) {
    val activeRules: List<ProfileRules> get() {
        val readableActiveIds = sessions.mapTo(hashSetOf(), ActiveProfileSession::profileId)
        return profiles.filter { it.id in readableActiveIds }.map(StoredProfile::asRules)
    }
    val lastUsedProfileIds: List<String> get() = sessions
        .filter { it.source == ProfileSessionSource.MANUAL }
        .map(ActiveProfileSession::profileId).distinct()

    /** Automatic startup may create only separately selected explicit sessions (T144). */
    val explicitLaunchProfileIds: List<String> get() = startup
        ?.takeIf { it.enabled && it.mode == StartupProfileMode.EXPLICIT }?.explicitProfileIds.orEmpty()
}

sealed interface ProfileWrite {
    data class Applied(val profileId: String) : ProfileWrite
    data object NotFound : ProfileWrite
    data object RejectedActive : ProfileWrite
    data object Invalid : ProfileWrite
    data object Duplicate : ProfileWrite
    data object NotInstalled : ProfileWrite
}

sealed interface ProfileSessionStart {
    data class Applied(
        val started: List<ActiveProfileSession>,
        val alreadyActive: List<ActiveProfileSession>,
    ) : ProfileSessionStart
    data class AlreadyActive(val sessions: List<ActiveProfileSession>) : ProfileSessionStart
    data object InvalidSelection : ProfileSessionStart
}

internal sealed interface TimedManualStart {
    data class Applied(val session: ActiveProfileSession, val timer: TimerIdentity) : TimedManualStart
    data object AlreadyActive : TimedManualStart
    data object InvalidDuration : TimedManualStart
    data object InvalidSelection : TimedManualStart
    data object ClockUnavailable : TimedManualStart
}

/** Data-only repository. The active set is authoritative here; it does not touch the T111 singleton. */
class ProfileRepository(
    private val database: FocusManagerDatabase,
    private val installedApps: InstalledAppSource,
    private val now: () -> Long = System::currentTimeMillis,
) {
    private val dao = database.profileDao()
    private val schedules = database.scheduleDefinitionDao()
    private val scheduleLedger = database.scheduleLedgerDao()

    fun observeSnapshot(): Flow<ProfileStorageSnapshot> =
        dao.observeChanges().map { snapshot() }.distinctUntilChanged()

    fun observeActiveSet(): Flow<ActiveProfileSet> =
        dao.observeChanges().map { activeSet() }.distinctUntilChanged()

    fun observeHasActiveSessions(): Flow<Boolean> =
        dao.observeChanges().map { hasActiveSessions() }.distinctUntilChanged()

    suspend fun hasActiveSessions(): Boolean = dao.activeProfileIds().isNotEmpty()

    suspend fun activeSet(): ActiveProfileSet = database.withTransaction {
        val persisted = dao.sessions()
        if (persisted.isEmpty()) return@withTransaction ActiveProfileSet(emptyList(), emptyList())
        val retainedIds = persisted.mapTo(hashSetOf(), ProfileSessionRow::profileId)
        val normalIds = dao.profiles().filter {
            it.id in retainedIds && it.hasSupportedSettings() && it.protection() == ProfileProtectionLevel.NORMAL
        }.mapTo(hashSetOf(), ProfileRow::id)
        val sessions = persisted.filter { row ->
            row.profileId in normalIds && ProfileSessionSource.entries.any { it.wire == row.source }
        }.map { it.model() }
        val supportedIds = sessions.mapTo(hashSetOf(), ActiveProfileSession::profileId)
        val rules = if (supportedIds.isEmpty()) emptyList() else readProfiles(supportedIds).map(StoredProfile::asRules)
        ActiveProfileSet(sessions, rules, hasUnsupportedSessions = sessions.size != persisted.size)
    }

    suspend fun snapshot(): ProfileStorageSnapshot = database.withTransaction {
        val profiles = readProfiles()
        val readableIds = profiles.mapTo(hashSetOf(), StoredProfile::id)
        val persisted = dao.sessions()
        ProfileStorageSnapshot(
            profiles = profiles,
            sessions = persisted.filter { row ->
                row.profileId in readableIds && ProfileSessionSource.entries.any { it.wire == row.source }
            }.map { it.model() },
            startup = readStartupSelection(readableIds),
            // Unreadable active causes still keep the profile locked against writes and selection.
            activeProfileIds = persisted.mapTo(linkedSetOf(), ProfileSessionRow::profileId),
        )
    }

    private suspend fun readStartupSelection(readableIds: Set<String>): AndroidStartupSelection? {
        val explicit = dao.explicitIds()
        if (!readableIds.containsAll(explicit)) return null
        val row = dao.startup()
        if (row == null) return if (explicit.isEmpty()) AndroidStartupSelection() else null
        val mode = StartupProfileMode.entries.firstOrNull { it.wire == row.mode } ?: return null
        return AndroidStartupSelection(row.enabled, mode, explicit)
    }

    private suspend fun readProfiles(ids: Set<String>? = null): List<StoredProfile> {
        val profiles = dao.profiles().filter { (ids == null || it.id in ids) && it.hasSupportedSettings() }
        if (profiles.isEmpty()) return emptyList()
        val apps = dao.allApps().groupBy(ProfileAppRow::profileId, ProfileAppRow::packageName)
        val sites = dao.allSites().groupBy(ProfileSiteRow::profileId, ProfileSiteRow::pattern)
        return profiles.map { it.model(apps[it.id].orEmpty(), sites[it.id].orEmpty()) }
    }

    suspend fun create(settings: ProfileSettings): ProfileWrite {
        val valid = settings.normalized() ?: return ProfileWrite.Invalid
        val id = UUID.randomUUID().toString()
        val time = now()
        dao.create(
            ProfileRow(id, SUPPORTED_PROFILE_SCHEMA, valid.name, valid.mode.wire(), valid.sortOrder, valid.protectionLevel.wire(), time, time, 1),
        )
        return ProfileWrite.Applied(id)
    }

    suspend fun update(id: String, settings: ProfileSettings): ProfileWrite = mutate(id) { row ->
        val valid = settings.normalized() ?: return@mutate ProfileWrite.Invalid
        dao.update(row.withSettings(valid).touch())
        ProfileWrite.Applied(id)
    }

    suspend fun replace(
        id: String,
        settings: ProfileSettings,
        applications: List<String>,
        websites: List<String>,
    ): ProfileWrite {
        val valid = settings.normalized()
        val packages = applications.map(::packageInput)
        val sites = websites.map(SiteInputNormalizer::normalize)
        val packageNames = packages.filterNotNull()
        val patterns = sites.filterNotNull()
        val validation = when {
            valid == null || packageNames.size != applications.size || patterns.size != websites.size ->
                ProfileWrite.Invalid
            packageNames.distinct().size != packageNames.size || patterns.distinct().size != patterns.size ->
                ProfileWrite.Duplicate
            packageNames.any { !installedApps.isLaunchable(it) } -> ProfileWrite.NotInstalled
            else -> null
        }
        return mutate(id, ProfileMutation.REPLACE) { row ->
            if (validation != null) return@mutate validation
            dao.clearApps(id)
            dao.clearSites(id)
            packageNames.forEach { dao.addApp(ProfileAppRow(id, it)) }
            patterns.forEach { dao.addSite(ProfileSiteRow(id, it)) }
            dao.update(row.withSettings(checkNotNull(valid)).touch())
            ProfileWrite.Applied(id)
        }
    }

    suspend fun delete(id: String): ProfileWrite = mutate(id, ProfileMutation.DELETE) {
        dao.delete(id)
        ProfileWrite.Applied(id)
    }

    suspend fun addApp(id: String, input: String): ProfileWrite {
        val name = packageInput(input)
        val installed = name != null && installedApps.isLaunchable(name)
        return mutate(id) { row ->
            if (name == null) return@mutate ProfileWrite.Invalid
            if (name in dao.apps(id)) return@mutate ProfileWrite.Duplicate
            if (!installed) return@mutate ProfileWrite.NotInstalled
            if (dao.addApp(ProfileAppRow(id, name)) == -1L) return@mutate ProfileWrite.Duplicate
            changed(row)
        }
    }

    suspend fun removeApp(id: String, input: String): ProfileWrite = mutate(id) { row ->
        val name = packageInput(input) ?: return@mutate ProfileWrite.Invalid
        if (dao.removeApp(id, name) == 0) return@mutate ProfileWrite.NotFound
        changed(row)
    }

    internal suspend fun readNormalSchedule(id: String): NormalProfileScheduleRead = try {
        database.withTransaction {
            if (!schedules.validOwnerStorageTypes(id, SUPPORTED_PROFILE_SCHEMA)) {
                return@withTransaction NormalProfileScheduleRead.Unavailable
            }
            val profile = dao.profile(id) ?: return@withTransaction NormalProfileScheduleRead.Unavailable
            readNormalSchedule(profile)
        }
    } catch (_: SQLiteException) {
        NormalProfileScheduleRead.Unavailable
    }

    private suspend fun readNormalSchedule(profile: ProfileRow): NormalProfileScheduleRead {
        if (!profile.hasSupportedSettings() || profile.protection() != ProfileProtectionLevel.NORMAL ||
            schedules.hasInvalidDefinitionStorageTypes(profile.id)
        ) return NormalProfileScheduleRead.Unavailable

        val header = schedules.header(profile.id)
        val windows = schedules.windows(profile.id)
        return ScheduleDefinitionCodec.decode(
            profile.id, profile.revision, header?.header(), windows.map(ProfileScheduleWindowRow::window),
        )
    }

    /** Replace a Normal profile's whole schedule only under its existing inactive-edit guard. */
    internal suspend fun replaceNormalSchedule(
        id: String,
        expectedProfileRevision: Long,
        windows: List<ScheduleWindow>,
    ): ProfileWrite = mutate(id) { profile ->
        if (profile.revision != expectedProfileRevision || profile.revision == Long.MAX_VALUE ||
            !schedules.validOwnerStorageTypes(id, SUPPORTED_PROFILE_SCHEMA) ||
            readNormalSchedule(profile) == NormalProfileScheduleRead.Unavailable
        ) return@mutate ProfileWrite.Invalid

        val revision = profile.revision + 1
        val encoded = ScheduleDefinitionCodec.encode(revision, windows) ?: return@mutate ProfileWrite.Invalid
        schedules.writeHeader(ProfileScheduleSetRow(id, ScheduleDefinitionCodec.VERSION, revision, encoded.size.toLong()))
        schedules.clearWindows(id)
        if (encoded.isNotEmpty()) {
            schedules.insertWindows(encoded.map { row ->
                ProfileScheduleWindowRow(
                    id, row.id, row.revision, row.enabled, row.weekdayMask, row.startMinute, row.endMinute, row.allDay,
                )
            })
        }
        changed(profile)
    }

    suspend fun addSite(id: String, input: String): ProfileWrite = mutate(id) { row ->
        val pattern = SiteInputNormalizer.normalize(input) ?: return@mutate ProfileWrite.Invalid
        if (dao.addSite(ProfileSiteRow(id, pattern)) == -1L) return@mutate ProfileWrite.Duplicate
        changed(row)
    }

    suspend fun removeSite(id: String, input: String): ProfileWrite = mutate(id) { row ->
        // The editor supplies the exact stored key, even for rules predating current input validation.
        if (dao.removeSite(id, input) != 0) return@mutate changed(row)
        val pattern = SiteInputNormalizer.normalize(input) ?: return@mutate ProfileWrite.Invalid
        if (pattern == input || dao.removeSite(id, pattern) == 0) return@mutate ProfileWrite.NotFound
        changed(row)
    }

    /** Visible manual starts may only use readable normal profiles until T103 exists. */
    suspend fun startNormalProfiles(ids: List<String>): ProfileSessionStart =
        startProfiles(ids, ProfileSessionSource.MANUAL, normalOnly = true)

    /**
     * Storage entry point for an explicit, timed manual Normal start. No service is launched.
     * Reserve both rows together. Acquiring the engine gate inside this Room transaction
     * would invert the order of the engine's regular Room store writes.
     */
    internal suspend fun startNormalTimedProfile(
        profileId: String,
        durationMillis: Long,
        clock: ProtectedClock,
    ): TimedManualStart {
        if (durationMillis !in SessionTimerEngine.MINIMUM_MILLIS..SessionTimerEngine.MAXIMUM_MILLIS) {
            return TimedManualStart.InvalidDuration
        }
        return database.withTransaction {
            val profile = dao.profile(profileId)
            if (profile == null || !profile.hasSupportedSettings() ||
                profile.protection() != ProfileProtectionLevel.NORMAL
            ) return@withTransaction TimedManualStart.InvalidSelection
            if (profileId in dao.activeProfileIds()) return@withTransaction TimedManualStart.AlreadyActive

            val reading = clock.read()
            // Refuse to create an unserviceable session through this storage-only port. Once
            // started, the engine retains remaining duration when continuity cannot be proven.
            if (reading.monotonicMillis == null || reading.monotonicMillis < 0 || reading.bootId == null) {
                return@withTransaction TimedManualStart.ClockUnavailable
            }
            val session = ProfileSessionRow(
                UUID.randomUUID().toString(), profileId, ProfileSessionSource.MANUAL.wire, now(),
            )
            val timer = TimerIdentity(checkNotNull(ManualProfileTimerBinding.timerId(session.id)), UUID.randomUUID())
            check(dao.startSession(session) != -1L) { "Session identity already exists" }
            // INSERT, never upsert: any existing checkpoint aborts the entire start.
            val checkpoint = TimerState(
                timer, ProfileProtectionLevel.NORMAL, TimerPhase.RUNNING, durationMillis, 0, reading,
            )
            check(database.sessionTimerDao().insert(checkpoint.encode()) != -1L) { "Profile timer was not inserted" }
            TimedManualStart.Applied(session.model(), timer)
        }
    }

    /** Storage-only entry point for synthetic fixtures and future authorized command adapters. */
    internal suspend fun startProfiles(
        ids: List<String>,
        source: ProfileSessionSource = ProfileSessionSource.MANUAL,
    ): ProfileSessionStart = startProfiles(ids, source, normalOnly = false)

    private suspend fun startProfiles(
        ids: List<String>,
        source: ProfileSessionSource,
        normalOnly: Boolean,
    ): ProfileSessionStart = database.withTransaction {
        val requested = ids.distinct()
        // A transaction serializes this observation and insert. A known active row (including
        // protected) is a Q4 no-op, not authorization to create or reclassify its session.
        val existing = dao.sessions().distinctBy { it.profileId }.associateBy { it.profileId }
        if (requested.isEmpty() || requested.any { id ->
            val row = dao.profile(id)
            val active = existing[id]
            row == null || !row.hasSupportedSettings() ||
                (active != null && ProfileSessionSource.entries.none { it.wire == active.source }) ||
                (normalOnly && active == null && row.protection() != ProfileProtectionLevel.NORMAL)
        }) {
            return@withTransaction ProfileSessionStart.InvalidSelection
        }
        val started = mutableListOf<ActiveProfileSession>()
        val alreadyActive = mutableListOf<ActiveProfileSession>()
        val time = now()
        requested.forEach { id ->
            val active = existing[id]
            if (active != null) {
                alreadyActive += active.model()
            } else {
                val row = ProfileSessionRow(UUID.randomUUID().toString(), id, source.wire, time)
                check(dao.startSession(row) != -1L) { "Session identity already exists" }
                started += row.model()
            }
        }
        if (started.isEmpty()) ProfileSessionStart.AlreadyActive(alreadyActive)
        else ProfileSessionStart.Applied(started, alreadyActive)
    }

    /**
     * Device-local, finite participation only. This must not create/start a session or mount a
     * trigger. Wall and device zone admit an occurrence; only its own elapsed boot can expire it.
     */
    internal suspend fun reconcileNormalScheduleParticipation(
        profileId: String,
        expectedSessionId: String,
        profileRevision: Long,
        definitionRevision: Long,
        intent: ScheduleParticipationIntent = ScheduleParticipationIntent.ReconcileOrOpenCurrent,
        readTick: () -> ScheduleLeaseTick,
    ): ScheduleLeaseResult = database.withTransaction {
        if (!isEligibleOrdinaryScheduleAnchor(profileId, expectedSessionId)) {
            return@withTransaction ScheduleLeaseResult.NoEligibleSession
        }
        if (!schedules.validOwnerStorageTypes(profileId, SUPPORTED_PROFILE_SCHEMA)) {
            return@withTransaction ScheduleLeaseResult.Unavailable
        }
        val profile = dao.profile(profileId) ?: return@withTransaction ScheduleLeaseResult.Unavailable
        val definition = (readNormalSchedule(profile) as? NormalProfileScheduleRead.Defined)?.definition
            ?: return@withTransaction ScheduleLeaseResult.Unavailable
        if (definition.profileRevision != profileRevision || definition.definitionRevision != definitionRevision) {
            return@withTransaction ScheduleLeaseResult.StaleDefinition
        }
        if (scheduleLedger.hasMalformedLeaseStorage(profileId, expectedSessionId)) {
            return@withTransaction ScheduleLeaseResult.Unavailable
        }
        val claims = scheduleLedger.leases(profileId, expectedSessionId)
        if (claims.isNotEmpty()) {
            val owned = claims.singleOrNull()?.takeIf {
                it.profileRevisionAtOpen == profileRevision && it.definitionRevision == definitionRevision
            } ?: return@withTransaction ScheduleLeaseResult.Unavailable
            val clock = owned.boundClock(profileId, expectedSessionId)
                ?: return@withTransaction ScheduleLeaseResult.Unavailable
            if (!intent.accepts(owned.occurrenceStartUtc)) return@withTransaction ScheduleLeaseResult.Inactive
            if (scheduleLedger.hasTerminal(profileId, owned.occurrenceStartUtc)) {
                return@withTransaction ScheduleLeaseResult.Unavailable
            }
            return@withTransaction when (val progress = clock.project(readTick().time)) {
                ScheduleLeaseProgress.Expired -> {
                    finishScheduleLease(owned, expectedSessionId, SCHEDULE_TERMINAL_COMPLETED)
                    ScheduleLeaseResult.Detached // Existing ordinary session is untouched.
                }
                ScheduleLeaseProgress.Unavailable -> ScheduleLeaseResult.Unavailable
                is ScheduleLeaseProgress.Holding -> {
                    if (progress.observedElapsedMillis != owned.lastCheckedElapsedMillis) {
                        check(scheduleLedger.advance(
                            profileId, expectedSessionId, owned.occurrenceStartUtc,
                            owned.lastCheckedElapsedMillis, progress.observedElapsedMillis,
                        ) == 1) { "Schedule lease changed while advancing" }
                    }
                    ScheduleLeaseResult.Holding(clock.startsAt, progress.remainingMillis)
                }
            }
        }

        if (!intent.canOpen()) return@withTransaction ScheduleLeaseResult.Inactive
        // Recompute now inside the authority transaction, not from a buffered activation report.
        val tick = readTick()
        val instant = tick.time.wallClock?.utc ?: return@withTransaction ScheduleLeaseResult.Unavailable
        val zone = tick.deviceZone ?: return@withTransaction ScheduleLeaseResult.Unavailable
        val current = try {
            ScheduleEvaluator.evaluate(definition.windows, instant, zone).current
        } catch (_: DateTimeException) {
            return@withTransaction ScheduleLeaseResult.Unavailable
        } ?: return@withTransaction ScheduleLeaseResult.Inactive
        val clock = FiniteScheduleLeaseClock.open(current, tick) ?: return@withTransaction ScheduleLeaseResult.Unavailable
        val start = clock.startsAt.toString()
        if (!intent.accepts(start)) return@withTransaction ScheduleLeaseResult.Inactive
        if (scheduleLedger.hasTerminal(profileId, start)) return@withTransaction ScheduleLeaseResult.Terminal

        scheduleLedger.insertLease(ScheduleLeaseRow(
            profileId, expectedSessionId, expectedSessionId, SCHEDULE_LEASE_CODEC_VERSION, definitionRevision,
            profileRevision, start, clock.endsAt.toString(), clock.openedAt.toString(), zone.id,
            clock.bootId, clock.openingElapsedMillis, clock.lastCheckedElapsedMillis,
        ))
        ScheduleLeaseResult.Holding(clock.startsAt, clock.totalMillis)
    }

    private suspend fun isEligibleOrdinaryScheduleAnchor(profileId: String, sessionId: String): Boolean =
        ManualProfileTimerBinding.timerId(sessionId) != null &&
            dao.isExactEligibleScheduleAnchor(profileId, sessionId) &&
            !dao.hasRawReservedTimerForSession(sessionId)

    internal suspend fun admitExactOrdinaryScheduleParticipation(
        key: OrdinaryScheduleParticipationKey,
        readTick: () -> ScheduleLeaseTick,
    ): ScheduleLeaseResult = reconcileNormalScheduleParticipation(
        key.profileId, key.sessionId, key.profileRevision, key.definitionRevision,
        ScheduleParticipationIntent.AdmitExact(key.occurrenceStartUtc), readTick,
    )

    internal suspend fun maintainExactOrdinaryScheduleParticipation(
        key: OrdinaryScheduleParticipationKey,
        readTick: () -> ScheduleLeaseTick,
    ): ScheduleLeaseResult = reconcileNormalScheduleParticipation(
        key.profileId, key.sessionId, key.profileRevision, key.definitionRevision,
        ScheduleParticipationIntent.MaintainExact(key.occurrenceStartUtc), readTick,
    )

    internal fun observeOrdinaryScheduleParticipants(): Flow<List<OrdinaryScheduleParticipationKey>> =
        scheduleLedger.observeOrdinaryParticipationIdentities()
            .map { rows -> rows.mapNotNull(OrdinaryParticipationIdentity::keyOrNull) }.distinctUntilChanged()

    /**
     * Uninterpretable claims do not trap an ordinary Normal session. The FK detaches only the
     * live link on deletion; the retained claim cannot authorize another schedule occurrence.
     */
    private suspend fun suppressScheduleForNormalEnd(session: ProfileSessionRow): Boolean {
        if (scheduleLedger.hasMalformedLeaseStorage(session.profileId, session.id)) return false
        val lease = scheduleLedger.leases(session.profileId, session.id).singleOrNull() ?: return false
        if (ManualProfileTimerBinding.timerId(session.id) == null ||
            lease.boundClock(session.profileId, session.id) == null ||
            scheduleLedger.hasTerminal(session.profileId, lease.occurrenceStartUtc)
        ) return false
        finishScheduleLease(lease, session.id, SCHEDULE_TERMINAL_SUPPRESSED)
        return true
    }

    /**
     * Atomic schedule-only authority for a future app-owned caller. This is separate from ordinary
     * session commands and does not request the foreground service or make a raw row readable.
     */
    internal suspend fun startNormalScheduleOnly(
        request: ScheduleOnlyStartRequest,
        readTick: () -> ScheduleLeaseTick,
    ): ScheduleOnlySessionResult = database.withTransaction {
        val key = request.key
        if (ManualProfileTimerBinding.timerId(key.sessionId) == null ||
            key.profileId in dao.activeProfileIds() || dao.hasRawSessionId(key.sessionId) ||
            dao.hasRawReservedTimerForSession(key.sessionId)
        ) return@withTransaction ScheduleOnlySessionResult.NoEligibleSession
        val definition = readScheduleOnlyDefinition(key.profileId) ?: return@withTransaction ScheduleOnlySessionResult.Unavailable
        if (definition.profileRevision != request.profileRevision || definition.definitionRevision != request.definitionRevision) {
            return@withTransaction ScheduleOnlySessionResult.StaleDefinition
        }
        if (scheduleLedger.hasMalformedLeaseStorage(key.profileId, key.sessionId) ||
            scheduleLedger.leases(key.profileId, key.sessionId).isNotEmpty()
        ) return@withTransaction ScheduleOnlySessionResult.Unavailable
        if (scheduleLedger.hasTerminal(key.profileId, key.occurrenceStartUtc.toString())) {
            return@withTransaction ScheduleOnlySessionResult.Terminal
        }

        val clock = when (val admission = openExactScheduleOnlyWindow(definition.windows, key.occurrenceStartUtc, readTick())) {
            is ScheduleOnlyAdmission.Opened -> admission.clock
            ScheduleOnlyAdmission.Inactive -> return@withTransaction ScheduleOnlySessionResult.Inactive
            ScheduleOnlyAdmission.Unavailable -> return@withTransaction ScheduleOnlySessionResult.Unavailable
        }
        val lease = ScheduleLeaseRow(
            key.profileId, key.sessionId, key.sessionId, clock.format.codecVersion,
            definition.definitionRevision, definition.profileRevision, clock.startsAt.toString(),
            clock.endsAt.toString(), clock.openedAt.toString(), clock.deviceZone.id,
            clock.bootId, clock.openingElapsedMillis, clock.lastCheckedElapsedMillis,
        )
        val startedAtMillis = try {
            clock.openedAt.toEpochMilli()
        } catch (_: ArithmeticException) {
            return@withTransaction ScheduleOnlySessionResult.Unavailable
        }
        check(dao.startSession(
            ProfileSessionRow(key.sessionId, key.profileId, SCHEDULE_ONLY_SESSION_SOURCE, startedAtMillis),
        ) != -1L) { "Schedule session identity already exists" }
        scheduleLedger.insertLease(lease)
        ScheduleOnlySessionResult.Holding(lease.scheduleOnlySession(key, clock.totalMillis))
    }

    /**
     * The only typed schedule-only projection. Exact storage ownership and the same elapsed boot
     * must be checked freshly. Verified expiry closes just this lease/session; an unverified new
     * boot is not a recovery decision and leaves the claim unprojected and intact.
     */
    internal suspend fun reconcileNormalScheduleOnly(
        key: ScheduleOnlySessionKey,
        readTick: () -> ScheduleLeaseTick,
    ): ScheduleOnlySessionResult = database.withTransaction {
        if (!isExactScheduleOnlyAnchor(key)) return@withTransaction ScheduleOnlySessionResult.NoEligibleSession
        val owned = readExactScheduleOnlyClaim(key) ?: return@withTransaction ScheduleOnlySessionResult.Unavailable
        when (val progress = owned.clock.project(readTick().time)) {
            ScheduleLeaseProgress.Expired -> {
                closeExactScheduleOnly(owned.row, key, SCHEDULE_TERMINAL_COMPLETED)
                ScheduleOnlySessionResult.Closed
            }
            ScheduleLeaseProgress.Unavailable -> ScheduleOnlySessionResult.Unavailable
            is ScheduleLeaseProgress.Holding -> {
                val lease = owned.row
                if (progress.observedElapsedMillis != lease.lastCheckedElapsedMillis) {
                    check(scheduleLedger.advance(
                        key.profileId, key.sessionId, lease.occurrenceStartUtc,
                        lease.lastCheckedElapsedMillis, progress.observedElapsedMillis,
                    ) == 1) { "Schedule-only lease changed while advancing" }
                }
                ScheduleOnlySessionResult.Holding(lease.scheduleOnlySession(key, progress.remainingMillis))
            }
        }
    }

    internal fun observeScheduleMountChanges(): Flow<Long> = dao.observeChanges()

    internal fun observeAuthoredScheduleChanges() = schedules.observeAuthoredEpochs().distinctUntilChanged().map { Unit }

    internal suspend fun authoredSchedulePlan(tick: ScheduleLeaseTick): VisibleCalendarPlan = database.withTransaction {
        val open = linkedSetOf<VisibleScheduleOpportunity>()
        val upcoming = linkedSetOf<VisibleScheduleOpportunity>()
        for (id in schedules.definedProfileIds()) {
            val definition = readScheduleOnlyDefinition(id) ?: continue
            val windows = supportedScheduleOpenings(definition.windows, tick)
            windows.open?.let { open += VisibleScheduleOpportunity(id, definition.definitionRevision, it) }
            windows.next?.let { upcoming += VisibleScheduleOpportunity(id, definition.definitionRevision, it) }
        }
        VisibleCalendarPlan(open, upcoming)
    }

    internal suspend fun ownedScheduleKeys(): List<ScheduleOnlySessionKey> = database.withTransaction {
        readMountedOwners().map(MountedOwner::key)
    }

    internal data class VisibleScheduleCandidates(
        val standalone: List<Pair<NormalProfileScheduleDefinition, Instant>> = emptyList(),
        val participation: List<OrdinaryScheduleParticipationKey> = emptyList(),
    )

    internal suspend fun openScheduleCandidates(tick: ScheduleLeaseTick): VisibleScheduleCandidates =
        database.withTransaction {
            val now = tick.time.wallClock?.utc ?: return@withTransaction VisibleScheduleCandidates()
            val zone = tick.deviceZone ?: return@withTransaction VisibleScheduleCandidates()
            if (tick.time.bootId == null || tick.time.monotonicMillis == null) return@withTransaction VisibleScheduleCandidates()
            val occupied = dao.sessions().groupBy(ProfileSessionRow::profileId)
            val standalone = mutableListOf<Pair<NormalProfileScheduleDefinition, Instant>>()
            val participation = mutableListOf<OrdinaryScheduleParticipationKey>()
            for (id in schedules.definedProfileIds()) {
                val definition = readScheduleOnlyDefinition(id) ?: continue
                val rows = occupied[id]
                val evaluated = try {
                    if (rows == null) ScheduleEvaluator.evaluateForScheduleOnly(definition.windows, now, zone)
                    else ScheduleEvaluator.evaluate(definition.windows, now, zone)
                } catch (_: DateTimeException) {
                    null
                } ?: continue
                val occurrence = evaluated.current ?: continue
                if (rows == null) {
                    if (FiniteScheduleLeaseClock.openForScheduleOnly(evaluated, tick) != null) {
                        standalone += definition to occurrence.startUtc
                    }
                } else {
                    if (FiniteScheduleLeaseClock.open(occurrence, tick) == null) continue
                    val anchor = rows.singleOrNull() ?: continue
                    if (!isEligibleOrdinaryScheduleAnchor(id, anchor.id)) continue
                    participation += OrdinaryScheduleParticipationKey(
                        id, anchor.id, definition.profileRevision, definition.definitionRevision, occurrence.startUtc,
                    )
                }
            }
            VisibleScheduleCandidates(standalone, participation)
        }

    internal suspend fun scheduleMountSnapshot(
        granted: Set<ScheduleOnlySessionKey>,
        readClock: (() -> ProtectedTimeReading)?,
        settleGrantedExpiry: Boolean = false,
    ): ScheduleMountSnapshot = database.withTransaction {
        val ordinary = activeSet()
        val owners = readMountedOwners()
        val time = readClock?.invoke()
        val verified = mutableListOf<ScheduleEnforcementOwner>()
        val expired = linkedSetOf<ScheduleOnlySessionKey>()
        val unconfirmed = granted.toMutableSet()
        var remaining: Long? = null
        val hasUnverified = dao.countScheduleOnlyRows(SCHEDULE_ONLY_SESSION_SOURCE) != owners.size
        val cards = owners.mapNotNull { owner ->
            val key = owner.key
            val progress = time?.takeIf { key in granted }?.let(owner.claim.clock::project)
            if (progress is ScheduleLeaseProgress.Holding) {
                unconfirmed -= key
                verified += ScheduleEnforcementOwner(key.profileId, key.sessionId)
                remaining = minOf(remaining ?: progress.remainingMillis, progress.remainingMillis)
            } else if (progress == ScheduleLeaseProgress.Expired) {
                expired += key
                if (settleGrantedExpiry) {
                    // Same proof, sample and Room transaction as this publication. No collector
                    // downstream can stop the last FGS before this exact terminal is durable.
                    closeExactScheduleOnly(owner.claim.row, key, SCHEDULE_TERMINAL_COMPLETED)
                    unconfirmed -= key
                    return@mapNotNull null
                }
            }
            OwnedScheduleCard(key, owner.profileName, progress is ScheduleLeaseProgress.Holding,
                (progress as? ScheduleLeaseProgress.Holding)?.elapsedDeadlineOrNull())
        }
        val scheduleIds = verified.mapTo(hashSetOf(), ScheduleEnforcementOwner::profileId)
        val rules = if (scheduleIds.isEmpty()) ordinary.rules else
            (ordinary.rules + readProfiles(scheduleIds).map(StoredProfile::asRules)).sortedBy(ProfileRules::profileId)
        ScheduleMountSnapshot(
            ordinary.copy(
                rules = rules,
                hasUnsupportedSessions = dao.sessions().size != ordinary.sessions.size + verified.size,
                verifiedSchedules = verified,
            ),
            cards,
            hasUnverifiedScheduleStorage = hasUnverified,
            remainingMillis = remaining,
            expired = expired,
            // A missing UUID was already removed. A retained but unreadable grant does not
            // authorize enforcement and also is not successful, exact native-stop evidence.
            hasUnsettledGrantedOwner = settleGrantedExpiry && unconfirmed.any { dao.hasRawSessionId(it.sessionId) },
        )
    }

    /**
     * A private wake can finish exact, existing Normal schedule-only rows; it cannot start or
     * rebind, publish an enforcement owner, or touch an ordinary session's participation. Evidence,
     * terminal writes and the next absolute deadline are computed from the same Room transaction.
     */
    internal suspend fun maintainScheduleOnlyExpiries(readClock: () -> ProtectedTimeReading): ScheduleExpiryPlan =
        database.withTransaction {
            val owners = readMountedOwners().associateBy(MountedOwner::key)
            val incomplete = dao.countScheduleOnlyRows(SCHEDULE_ONLY_SESSION_SOURCE) != owners.size
            val plan = planScheduleExpiry(owners.mapValues { it.value.claim.clock }, incomplete, readClock())
            for (key in plan.expired) {
                closeExactScheduleOnly(owners.getValue(key).claim.row, key, SCHEDULE_TERMINAL_COMPLETED)
            }
            plan
        }

    private suspend fun readMountedOwners(): List<MountedOwner> =
        dao.typedScheduleOnlyRows(SCHEDULE_ONLY_SESSION_SOURCE).mapNotNull { row ->
            if (scheduleLedger.hasMalformedLeaseStorage(row.profileId, row.id)) return@mapNotNull null
            val lease = scheduleLedger.leases(row.profileId, row.id).singleOrNull() ?: return@mapNotNull null
            val start = try { Instant.parse(lease.occurrenceStartUtc) } catch (_: DateTimeException) { return@mapNotNull null }
            val key = ScheduleOnlySessionKey(row.profileId, row.id, start)
            if (!isExactScheduleOnlyAnchor(key)) return@mapNotNull null
            val claim = readExactScheduleOnlyClaim(key) ?: return@mapNotNull null
            val name = dao.profile(row.profileId)?.name ?: return@mapNotNull null
            MountedOwner(key, name, claim)
        }

    private data class MountedOwner(val key: ScheduleOnlySessionKey, val profileName: String, val claim: ExactScheduleOnlyClaim)

    /** Explicit Normal end suppresses the exact proven occurrence, independent of clock continuity. */
    internal suspend fun endNormalScheduleOnly(key: ScheduleOnlySessionKey): ScheduleOnlySessionResult = database.withTransaction {
        if (!isExactScheduleOnlyAnchor(key)) return@withTransaction ScheduleOnlySessionResult.NoEligibleSession
        val owned = readExactScheduleOnlyClaim(key) ?: return@withTransaction ScheduleOnlySessionResult.Unavailable
        closeExactScheduleOnly(owned.row, key, SCHEDULE_TERMINAL_SUPPRESSED)
        ScheduleOnlySessionResult.Closed
    }

    private suspend fun isExactScheduleOnlyAnchor(key: ScheduleOnlySessionKey): Boolean =
        ManualProfileTimerBinding.timerId(key.sessionId) != null &&
            dao.isExactScheduleOnlySession(key.profileId, key.sessionId, SCHEDULE_ONLY_SESSION_SOURCE) &&
            !dao.hasRawReservedTimerForSession(key.sessionId)

    private suspend fun readScheduleOnlyDefinition(profileId: String): NormalProfileScheduleDefinition? {
        if (!schedules.validOwnerStorageTypes(profileId, SUPPORTED_PROFILE_SCHEMA)) return null
        val profile = dao.profile(profileId) ?: return null
        return (readNormalSchedule(profile) as? NormalProfileScheduleRead.Defined)?.definition
    }

    private suspend fun readExactScheduleOnlyClaim(key: ScheduleOnlySessionKey): ExactScheduleOnlyClaim? {
        val definition = readScheduleOnlyDefinition(key.profileId) ?: return null
        if (scheduleLedger.hasMalformedLeaseStorage(key.profileId, key.sessionId)) return null
        val lease = scheduleLedger.leases(key.profileId, key.sessionId).singleOrNull() ?: return null
        if (lease.profileRevisionAtOpen != definition.profileRevision || lease.definitionRevision != definition.definitionRevision ||
            lease.occurrenceStartUtc != key.occurrenceStartUtc.toString() ||
            scheduleLedger.hasTerminal(key.profileId, lease.occurrenceStartUtc)
        ) return null
        val clock = lease.boundScheduleOnlyClock(key.profileId, key.sessionId) ?: return null
        return ExactScheduleOnlyClaim(lease, clock)
    }

    private data class ExactScheduleOnlyClaim(val row: ScheduleLeaseRow, val clock: FiniteScheduleLeaseClock)

    private fun ScheduleLeaseRow.scheduleOnlySession(key: ScheduleOnlySessionKey, millis: Long) =
        ScheduleOnlySession(key, profileRevisionAtOpen, definitionRevision, millis)

    private suspend fun closeExactScheduleOnly(lease: ScheduleLeaseRow, key: ScheduleOnlySessionKey, outcome: String) {
        finishScheduleLease(lease, key.sessionId, outcome)
        check(dao.endSession(key.sessionId) == 1) { "Schedule-only session changed while closing" }
    }

    private suspend fun finishScheduleLease(lease: ScheduleLeaseRow, sessionId: String, outcome: String) {
        scheduleLedger.insertTerminal(lease.terminal(outcome))
        check(scheduleLedger.deleteBoundLease(
            lease.profileId, sessionId, lease.occurrenceStartUtc, lease.definitionRevision,
        ) == 1) { "Schedule lease changed before closing" }
    }
    /**
     * App commands may only end a verified normal session. Future T103 protection authorization
     * needs its own guarded operation; there is no raw end operation on this repository.
     */
    suspend fun endNormalSession(id: String): ProfileCloseResult = database.withTransaction {
        val session = dao.session(id) ?: return@withTransaction ProfileCloseResult.NOT_FOUND
        if (ProfileSessionSource.entries.none { it.wire == session.source }) {
            return@withTransaction ProfileCloseResult.UNAVAILABLE
        }
        val row = dao.profile(session.profileId) ?: return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (!row.hasSupportedSettings()) return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (row.protection() != ProfileProtectionLevel.NORMAL) return@withTransaction ProfileCloseResult.PROTECTED
        val ownedTimer = if (session.source == ProfileSessionSource.MANUAL.wire) {
            ManualProfileTimerBinding.timerId(id)?.let { readableNormalTimer(it) }
        } else null
        val suppressed = suppressScheduleForNormalEnd(session)
        val outcome = endWithCheckpoint(session, ownedTimer)
        check(!suppressed || outcome == ProfileCloseResult.ENDED) { "Schedule suppressed without ending its session" }
        outcome
    }

    /**
     * Commit a delivered timeout only for the same manual session and its exact, durable,
     * unreported expiry. Future composed sources must retain other reasons before ending.
     */
    internal suspend fun expireNormalTimedProfile(timer: TimerIdentity): ProfileCloseResult = database.withTransaction {
        val id = ManualProfileTimerBinding.sessionId(timer.timerId)
            ?: return@withTransaction ProfileCloseResult.NOT_FOUND
        val session = dao.session(id)?.takeIf { it.source == ProfileSessionSource.MANUAL.wire }
            ?: return@withTransaction ProfileCloseResult.NOT_FOUND
        val profile = dao.profile(session.profileId) ?: return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (!profile.hasSupportedSettings()) return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (profile.protection() != ProfileProtectionLevel.NORMAL) return@withTransaction ProfileCloseResult.PROTECTED
        if (!dao.isStandaloneNormalManual(id)) return@withTransaction ProfileCloseResult.UNAVAILABLE
        val checkpoint = database.sessionTimerDao().load(timer.timerId)?.decode()
            ?: return@withTransaction ProfileCloseResult.NOT_FOUND
        val state = (checkpoint as? TimerRecord.Valid)?.state?.takeIf(ManualProfileTimerBinding::isNormalCheckpoint)
            ?: return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (state.identity != timer) return@withTransaction ProfileCloseResult.NOT_FOUND
        if (state.phase != TimerPhase.EXPIRED || state.expiryReported) return@withTransaction ProfileCloseResult.UNAVAILABLE
        endWithCheckpoint(session, state)
    }

    private suspend fun readableNormalTimer(timerId: String): TimerState? =
        (database.sessionTimerDao().load(timerId)?.decode() as? TimerRecord.Valid)
            ?.state?.takeIf(ManualProfileTimerBinding::isNormalCheckpoint)

    /** Both deletes belong to the caller's Room transaction. Unreadable state is left as-is. */
    private suspend fun endWithCheckpoint(session: ProfileSessionRow, checkpoint: TimerState?): ProfileCloseResult {
        if (dao.endSession(session.id) != 1) {
            check(checkpoint == null) { "Profile session was not deleted; keep expiry unacknowledged" }
            return ProfileCloseResult.NOT_FOUND
        }
        if (checkpoint != null) {
            check(database.sessionTimerDao().deleteGeneration(
                checkpoint.identity.timerId, checkpoint.identity.generation.toString(),
            ) == 1) { "Profile timer changed before its session ended" }
        }
        return ProfileCloseResult.ENDED
    }

    /**
     * Consumes a single trusted Q4 launch, independent of recovery. The marker, preference read,
     * active-set check and new rows commit together. Existing raw causes win, even unreadable ones.
     */
    internal suspend fun applyBootStartup(bootCount: Int) {
        applyBootStartupDecision(bootCount)
    }

    internal suspend fun applyBootStartupDecision(bootCount: Int): Boolean {
        if (bootCount < 0) return false
        return database.withTransaction {
            val previous = dao.claimedBootCount()
            if (previous != null && (previous < 0 || bootCount < previous)) return@withTransaction false
            if (previous == bootCount) return@withTransaction true
            dao.setBootClaim(ProfileBootClaimRow(bootCount = bootCount))

            if (!dao.startupIsEnabledInMode(StartupProfileMode.EXPLICIT.wire)) return@withTransaction true
            val selected = dao.explicitIds()
            if (selected.isEmpty()) return@withTransaction true
            val active = dao.activeProfileIds().toSet()
            val eligible = dao.profiles().filter {
                it.id !in active && it.hasSupportedSettings() && it.protection() == ProfileProtectionLevel.NORMAL
            }.mapTo(hashSetOf(), ProfileRow::id)
            val time = now()
            selected.filter { it in eligible }.forEach { id ->
                val row = ProfileSessionRow(UUID.randomUUID().toString(), id, ProfileSessionSource.AUTO_START.wire, time)
                check(dao.startSession(row) != -1L) { "Session identity already exists" }
            }
            true
        }
    }

    /** Persists preferences, never starts a session. LastUsed profile IDs are not persisted. */
    suspend fun setStartup(preferences: AndroidStartupSelection): Boolean = database.withTransaction {
        val ids = preferences.explicitProfileIds.toList()
        val readable = dao.profiles().filter { it.hasSupportedSettings() }.mapTo(hashSetOf(), ProfileRow::id)
        if (ids.distinct().size != ids.size || !readable.containsAll(ids) || readStartupSelection(readable) == null) {
            return@withTransaction false
        }
        dao.setStartup(ProfileStartupRow(enabled = preferences.enabled, mode = preferences.mode.wire))
        dao.clearExplicit()
        if (ids.isNotEmpty()) dao.setExplicit(ids.mapIndexed { index, id -> ExplicitStartupProfileRow(id, index) })
        true
    }

    private suspend fun mutate(
        id: String,
        mutation: ProfileMutation = ProfileMutation.WRITE,
        apply: suspend (ProfileRow) -> ProfileWrite,
    ): ProfileWrite = database.withTransaction {
        val row = dao.profile(id) ?: return@withTransaction ProfileWrite.NotFound
        if (!row.hasSupportedSettings()) return@withTransaction ProfileWrite.Invalid
        if (!ActiveProfileEditGuard.canMutate(id, dao.activeProfileIds(), mutation, row.protection())) {
            return@withTransaction ProfileWrite.RejectedActive
        }
        apply(row)
    }

    private suspend fun changed(row: ProfileRow): ProfileWrite {
        dao.update(row.touch())
        return ProfileWrite.Applied(row.id)
    }

    private fun ProfileRow.touch() = copy(updatedAtEpochMs = maxOf(now(), updatedAtEpochMs), revision = revision + 1)

    private companion object {
        const val SUPPORTED_PROFILE_SCHEMA = 1
        fun packageInput(input: String): String? =
            input.trim().takeIf { it.isNotEmpty() && it.none(Char::isWhitespace) }

        fun ProfileSettings.normalized(): ProfileSettings? {
            val trimmed = name.trim()
            return if (trimmed.isNotBlank() && trimmed.codePointCount(0, trimmed.length) <= 120 && sortOrder >= 0) {
                copy(name = trimmed)
            } else {
                null
            }
        }

        fun ProfileMode.wire(): String = name.lowercase()
        fun ProfileProtectionLevel.wire(): String = name.lowercase()
        fun ProfileRow.hasSupportedSettings(): Boolean =
            schemaVersion == SUPPORTED_PROFILE_SCHEMA &&
                ProfileMode.entries.any { it.wire() == mode } &&
                ProfileProtectionLevel.entries.any { it.wire() == protectionLevel }

        fun ProfileRow.protection(): ProfileProtectionLevel = ProfileProtectionLevel.entries.single { it.wire() == protectionLevel }

        fun ProfileRow.withSettings(settings: ProfileSettings) = copy(
            name = settings.name,
            mode = settings.mode.wire(),
            sortOrder = settings.sortOrder,
            protectionLevel = settings.protectionLevel.wire(),
        )

        fun ProfileRow.model(apps: List<String>, sites: List<String>) = StoredProfile(
            id,
            ProfileSettings(name, ProfileMode.entries.single { it.wire() == mode }, sortOrder, protection()),
            apps, sites, schemaVersion, createdAtEpochMs, updatedAtEpochMs, revision,
        )

        fun ProfileSessionRow.model() = ActiveProfileSession(
            id, profileId, ProfileSessionSource.entries.single { it.wire == source }, startedAtEpochMs,
        )
    }
}
