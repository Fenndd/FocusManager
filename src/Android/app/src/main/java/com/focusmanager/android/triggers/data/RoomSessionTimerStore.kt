package com.focusmanager.android.triggers.data

import androidx.room.withTransaction
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerStore
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant
import java.time.format.DateTimeParseException
import java.util.UUID

/** Device-local checkpoints, with one engine owner and no clock or session side effects. */
internal class RoomSessionTimerStore(private val db: FocusManagerDatabase) : SessionTimerStore {
    private val dao = db.sessionTimerDao()

    override suspend fun loadAll(): List<TimerRecord> = dao.loadAll().map { it.decode() }

    override suspend fun load(timerId: String): TimerRecord? = dao.load(timerId)?.decode()

    override suspend fun save(state: TimerState) {
        db.withTransaction {
            val existing = dao.load(state.identity.timerId)?.decode()
            check(existing == null || existing is TimerRecord.Valid && existing.state.identity == state.identity) {
                "Cannot overwrite an unreadable or different timer checkpoint"
            }
            dao.save(state.encode())
        }
    }

    // Only the owning engine should call this, after the owning session ends.
    override suspend fun delete(timerId: String): Boolean = dao.delete(timerId) != 0
}

private const val STATE_VERSION = 1L

private fun TimerState.encode() = SessionTimerRow(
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

private fun StoredSessionTimer.decode(): TimerRecord {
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
