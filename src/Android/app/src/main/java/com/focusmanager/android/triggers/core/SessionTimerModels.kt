package com.focusmanager.android.triggers.core

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import java.util.UUID

enum class TimerPhase { RUNNING, PAUSED, EXPIRED }

/**
 * A timer generation is fixed through process restarts but changes if its ID is reused after
 * removal. Expiry consumers use this identity for idempotence and must not end a replacement.
 */
data class TimerIdentity(val timerId: String, val generation: UUID) {
    init {
        require(timerId.isNotEmpty())
    }
}

/** Device-local store model. This is not a sync document or a planned wall-clock end. */
data class TimerState(
    val identity: TimerIdentity,
    val protection: ProfileProtectionLevel,
    val phase: TimerPhase,
    val durationMillis: Long,
    val consumedMillis: Long,
    val checkpoint: ProtectedTimeReading,
    val elapsedUnverified: Boolean = false,
    val expiryReported: Boolean = false,
) {
    init {
        require(durationMillis in SessionTimerEngine.MINIMUM_MILLIS..SessionTimerEngine.MAXIMUM_MILLIS)
        require(consumedMillis in 0..durationMillis)
        require((phase == TimerPhase.EXPIRED) == (consumedMillis == durationMillis))
        require(!expiryReported || phase == TimerPhase.EXPIRED)
    }

    val remainingMillis: Long get() = durationMillis - consumedMillis
}

sealed interface TimerRecord {
    data class Valid(val state: TimerState) : TimerRecord
    data object Corrupt : TimerRecord
    data object UnsupportedVersion : TimerRecord
}

/** One engine owns the device-local store; concrete persistence and process ownership are deferred. */
interface SessionTimerStore {
    suspend fun loadAll(): List<TimerRecord>
    suspend fun load(timerId: String): TimerRecord?
    suspend fun save(state: TimerState)
    suspend fun delete(timerId: String): Boolean
}

/** Expected commit race: an already-loaded timer's authoritative binding disappeared or changed. */
internal class TimerCheckpointDetached : IllegalStateException("Profile timer no longer has the same owner")

/** The consumer refused this still-unreported expiry, for example when another cause joined. */
internal class TimerExpiryDeferred : IllegalStateException("Profile session cannot consume this expiry yet")

/** The listener must be idempotent per generation. The timer engine does not end sessions itself. */
fun interface TimerExpiryListener {
    suspend fun onExpired(identity: TimerIdentity)
}

enum class TimerStatusKind { RUNNING, PAUSED, EXPIRED, UNAVAILABLE, NOT_FOUND }

data class TimerStatus(
    val kind: TimerStatusKind,
    val remainingMillis: Long? = null,
    val elapsedUnverified: Boolean = false,
    val expiryReported: Boolean = false,
)

enum class TimerResult {
    STARTED, EXTENDED, PAUSED, RESUMED, SHORTENED, REMOVED,
    INVALID_DURATION, CONFIRMATION_REQUIRED, EARLY_EXIT_CHECK_REQUIRED, NOT_ALLOWED_AT_STRICT,
    ALREADY_EXISTS, NOT_FOUND, NOT_RUNNING, NOT_PAUSED, EXPIRED, UNAVAILABLE,
}
