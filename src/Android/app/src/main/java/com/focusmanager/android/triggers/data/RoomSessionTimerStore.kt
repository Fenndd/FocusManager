package com.focusmanager.android.triggers.data

import androidx.room.withTransaction
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.ProfileSessionSource

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.SessionTimerStore
import com.focusmanager.android.triggers.core.TimerCheckpointDetached
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant
import java.time.format.DateTimeParseException
import java.util.UUID

/** Device-local checkpoints, with one engine owner and no clock or session side effects. */
internal class RoomSessionTimerStore private constructor(
    private val db: FocusManagerDatabase,
    private val onlyBoundManual: Boolean,
) : SessionTimerStore {
    constructor(db: FocusManagerDatabase) : this(db, onlyBoundManual = false)

    private val dao = db.sessionTimerDao()

    override suspend fun loadAll(): List<TimerRecord> = db.withTransaction {
        if (onlyBoundManual) {
            // Begin with actual eligible manual sessions, not timer rows. A standalone timer,
            // orphan, or unsupported/mixed owner must never become part of this engine's scan.
            db.profileDao().standaloneNormalManualIds().mapNotNull { id ->
                val key = ManualProfileTimerBinding.timerId(id) ?: return@mapNotNull null
                dao.load(key)?.decodeBound()
            }
        } else {
            dao.loadAll().mapNotNull { it.forEngine() }
        }
    }

    override suspend fun load(timerId: String): TimerRecord? = when {
        ManualProfileTimerBinding.reserves(timerId) -> db.withTransaction {
            if (hasNormalManualOwner(timerId)) dao.load(timerId)?.decodeBound() else null
        }
        onlyBoundManual -> null
        else -> dao.load(timerId)?.decode()
    }

    override suspend fun save(state: TimerState) {
        db.withTransaction {
            val timerId = state.identity.timerId
            if (ManualProfileTimerBinding.reserves(timerId)) {
                check(ManualProfileTimerBinding.isNormalCheckpoint(state)) { "Invalid profile timer checkpoint" }
                // Validate ownership first, and compare the generation in the same write
                // transaction. A late write cannot re-create a checkpoint after manual End.
                if (!hasNormalManualOwner(timerId)) throw TimerCheckpointDetached()
                when (val existing = dao.load(timerId)?.decodeBound()) {
                    null -> throw TimerCheckpointDetached()
                    is TimerRecord.Valid -> if (existing.state.identity != state.identity) throw TimerCheckpointDetached()
                    TimerRecord.Corrupt, TimerRecord.UnsupportedVersion -> error("Cannot overwrite an unreadable profile timer")
                }
            } else {
                check(!onlyBoundManual) { "A bound timer runtime cannot create independent timers" }
                val existing = dao.load(timerId)?.decode()
                check(existing == null || existing is TimerRecord.Valid && existing.state.identity == state.identity) {
                    "Cannot overwrite an unreadable or different timer checkpoint"
                }
            }
            dao.save(state.encode())
        }
    }

    internal suspend fun inspectExtension(identity: TimerIdentity): BoundTimerObservation.Owned? =
        db.withTransaction {
            inspectBoundTimer(db, identity) as? BoundTimerObservation.Owned
        }

    internal suspend fun compareAndSaveExtension(
        before: BoundTimerObservation.Owned,
        extended: TimerState,
    ): Boolean = db.withTransaction {
        check(onlyBoundManual) { "A bound Normal owner is required to extend this timer" }
        val original = before.state
        val identity = original.identity
        if (!ManualProfileTimerBinding.isNormalCheckpoint(extended) || extended.identity != identity ||
            original.phase != TimerPhase.RUNNING || extended.phase != TimerPhase.RUNNING ||
            original.elapsedUnverified || extended.elapsedUnverified ||
            extended.durationMillis <= original.durationMillis ||
            extended.consumedMillis !in original.consumedMillis until original.durationMillis
        ) return@withTransaction false

        // Re-read the live session, profile revision and exact checkpoint inside the write transaction.
        // Another End, owner change, generation or in-place checkpoint change wins over this request.
        if (inspectBoundTimer(db, identity) != before) return@withTransaction false
        dao.save(extended.encode())
        true
    }

    override suspend fun delete(timerId: String): Boolean {
        check(!onlyBoundManual && !ManualProfileTimerBinding.reserves(timerId)) {
            "Profile timer deletion requires its session owner"
        }
        return dao.delete(timerId) != 0
    }

    private suspend fun StoredSessionTimer.forEngine(): TimerRecord? {
        val key = timerId ?: return decode()
        if (!ManualProfileTimerBinding.reserves(key)) return decode()
        // An older build can end a manual session without knowing about its v1 timer binding.
        // Leave that orphan untouched and invisible to the engine, never honor it as an expiry.
        return if (hasNormalManualOwner(key)) decodeBound() else null
    }

    private fun StoredSessionTimer.decodeBound(): TimerRecord {
        val record = decode()
        return if (record is TimerRecord.Valid && !ManualProfileTimerBinding.isNormalCheckpoint(record.state)) {
            TimerRecord.Corrupt
        } else {
            record
        }
    }

    private suspend fun hasNormalManualOwner(timerId: String): Boolean {
        val sessionId = ManualProfileTimerBinding.sessionId(timerId) ?: return false
        return db.profileDao().isStandaloneNormalManual(sessionId)
    }

    companion object {
        internal fun forBoundManualSessions(db: FocusManagerDatabase) =
            RoomSessionTimerStore(db, onlyBoundManual = true)
    }
}

/** Each invocation of observe below sees one consistent owner/checkpoint pair. */
internal suspend fun readBoundManualTimerStatus(
    db: FocusManagerDatabase,
    engine: SessionTimerEngine,
    sessionId: String,
    expectedGeneration: UUID,
): BoundManualTimerStatus = sampleBoundManualTimerStatus(sessionId, expectedGeneration, { identity ->
    db.withTransaction { inspectBoundTimer(db, identity) }
}, engine::sampleCheckpointStatus)

/** Caller owns the read or write transaction. Derive the session UUID from the reserved timer ID. */
private suspend fun inspectBoundTimer(db: FocusManagerDatabase, identity: TimerIdentity): BoundTimerObservation {
    val sessionId = ManualProfileTimerBinding.sessionId(identity.timerId)
        ?: return BoundTimerObservation.NoSession
    val profiles = db.profileDao()
    val session = profiles.session(sessionId) ?: return BoundTimerObservation.NoSession
    val profile = profiles.profile(session.profileId) ?: return BoundTimerObservation.Unavailable
    if (profile.schemaVersion != 1 || ProfileMode.entries.none { it.name.lowercase() == profile.mode } ||
        ProfileProtectionLevel.entries.none { it.name.lowercase() == profile.protectionLevel } ||
        ProfileSessionSource.entries.none { it.wire == session.source }
    ) return BoundTimerObservation.Unavailable
    if (!profiles.isStandaloneNormalManual(sessionId)) return BoundTimerObservation.IneligibleOwner
    val stored = db.sessionTimerDao().load(identity.timerId) ?: return BoundTimerObservation.Untimed
    val state = (stored.decode() as? TimerRecord.Valid)?.state
        ?.takeIf(ManualProfileTimerBinding::isNormalCheckpoint) ?: return BoundTimerObservation.Unavailable
    return BoundTimerObservation.Owned(session.profileId, session.startedAtEpochMs, profile.revision, state)
}

private const val STATE_VERSION = 1L

internal fun TimerState.encode() = SessionTimerRow(
    timerId = identity.timerId,
    stateVersion = STATE_VERSION,
    generation = identity.generation.toString(),
    protection = protection.name,
    phase = phase.name,
    durationMillis = durationMillis,
    consumedMillis = consumedMillis,
    monotonicMillis = checkpoint.monotonicMillis,
    bootId = checkpoint.bootId,
    wallUtc = checkpoint.wallClock?.utc?.toString(),
    wallTrusted = checkpoint.wallClock?.trusted?.flag(),
    elapsedUnverified = elapsedUnverified.flag(),
    expiryReported = expiryReported.flag(),
)

internal fun StoredSessionTimer.decode(): TimerRecord {
    if (stateVersion != null && stateVersion > STATE_VERSION) return TimerRecord.UnsupportedVersion
    if (stateVersion != STATE_VERSION || checkpointTypesValid != 1) return TimerRecord.Corrupt
    return try {
        val id = timerId ?: return TimerRecord.Corrupt
        val uuid = generation ?: return TimerRecord.Corrupt
        val parsed = UUID.fromString(uuid)
        if (parsed.toString() != uuid) return TimerRecord.Corrupt

        val level = ProfileProtectionLevel.valueOf(protection ?: return TimerRecord.Corrupt)
        val phase = TimerPhase.valueOf(phase ?: return TimerRecord.Corrupt)
        val duration = durationMillis ?: return TimerRecord.Corrupt
        val consumed = consumedMillis ?: return TimerRecord.Corrupt
        val unverified = elapsedUnverified.boolean() ?: return TimerRecord.Corrupt
        val reported = expiryReported.boolean() ?: return TimerRecord.Corrupt

        val wall = if (wallUtc == null) {
            if (wallTrusted != null) return TimerRecord.Corrupt
            null
        } else {
            val trust = wallTrusted.boolean() ?: return TimerRecord.Corrupt
            val utc = Instant.parse(wallUtc)
            if (utc.toString() != wallUtc) return TimerRecord.Corrupt
            WallClockReading(utc, trust)
        }

        TimerRecord.Valid(TimerState(
            identity = TimerIdentity(id, parsed),
            protection = level,
            phase = phase,
            durationMillis = duration,
            consumedMillis = consumed,
            checkpoint = ProtectedTimeReading(monotonicMillis, bootId, wall),
            elapsedUnverified = unverified,
            expiryReported = reported,
        ))
    } catch (_: IllegalArgumentException) {
        TimerRecord.Corrupt
    } catch (_: DateTimeParseException) {
        TimerRecord.Corrupt
    }
}

private fun Long?.boolean(): Boolean? = when (this) {
    0L -> false
    1L -> true
    else -> null
}

private fun Boolean.flag(): Long = if (this) 1L else 0L
