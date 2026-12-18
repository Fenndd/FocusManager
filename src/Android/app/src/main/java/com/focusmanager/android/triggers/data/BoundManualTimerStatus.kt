package com.focusmanager.android.triggers.data

import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.core.TimerStatus
import com.focusmanager.android.triggers.core.TimerStatusKind
import java.util.UUID
import kotlinx.coroutines.CancellationException

internal enum class BoundManualTimerPhase { RUNNING, PAUSED, DUE_AWAITING_END }

/** An observation only. A due timer is not confirmation that its session ended. */
internal sealed interface BoundManualTimerStatus {
    data object InvalidRequest : BoundManualTimerStatus
    data object NoSession : BoundManualTimerStatus
    data object Untimed : BoundManualTimerStatus
    data object IneligibleOwner : BoundManualTimerStatus
    data object Unavailable : BoundManualTimerStatus
    data object Changed : BoundManualTimerStatus
    data class Sampled(
        val phase: BoundManualTimerPhase,
        val remainingMillis: Long,
        val elapsedUnverified: Boolean,
    ) : BoundManualTimerStatus
}

internal sealed interface BoundTimerObservation {
    data object NoSession : BoundTimerObservation
    data object Untimed : BoundTimerObservation
    data object IneligibleOwner : BoundTimerObservation
    data object Unavailable : BoundTimerObservation
    data class Owned(
        val profileId: String,
        val sessionStartedAt: Long,
        val profileRevision: Long,
        val state: TimerState,
    ) : BoundTimerObservation
}

/** Two distinct observations surround the sample; never hold a Room transaction over a clock read. */
internal suspend fun sampleBoundManualTimerStatus(
    sessionId: String,
    expectedGeneration: UUID,
    observe: suspend (TimerIdentity) -> BoundTimerObservation,
    sample: suspend (TimerState) -> TimerStatus,
): BoundManualTimerStatus {
    val timerId = ManualProfileTimerBinding.timerId(sessionId)
        ?: return BoundManualTimerStatus.InvalidRequest
    if (expectedGeneration.version() != 4 || expectedGeneration.variant() != 2) {
        return BoundManualTimerStatus.InvalidRequest
    }
    val expected = TimerIdentity(timerId, expectedGeneration)
    return try {
        val first = when (val observation = observe(expected)) {
            BoundTimerObservation.NoSession -> return BoundManualTimerStatus.NoSession
            BoundTimerObservation.Untimed -> return BoundManualTimerStatus.Untimed
            BoundTimerObservation.IneligibleOwner -> return BoundManualTimerStatus.IneligibleOwner
            BoundTimerObservation.Unavailable -> return BoundManualTimerStatus.Unavailable
            is BoundTimerObservation.Owned -> observation
        }
        if (!ManualProfileTimerBinding.isNormalCheckpoint(first.state)) return BoundManualTimerStatus.Unavailable
        if (first.state.identity != expected) return BoundManualTimerStatus.Changed
        val projected = sample(first.state)
        val second = observe(expected)
        if (second == BoundTimerObservation.Unavailable) return BoundManualTimerStatus.Unavailable
        if (first != second) return BoundManualTimerStatus.Changed
        val phase = when (projected.kind) {
            TimerStatusKind.RUNNING -> BoundManualTimerPhase.RUNNING
            TimerStatusKind.PAUSED -> BoundManualTimerPhase.PAUSED
            TimerStatusKind.EXPIRED -> BoundManualTimerPhase.DUE_AWAITING_END
            else -> return BoundManualTimerStatus.Unavailable
        }
        BoundManualTimerStatus.Sampled(phase, projected.remainingMillis ?: return BoundManualTimerStatus.Unavailable,
            projected.elapsedUnverified)
    } catch (cancelled: CancellationException) {
        throw cancelled
    } catch (_: RuntimeException) {
        BoundManualTimerStatus.Unavailable
    }
}
