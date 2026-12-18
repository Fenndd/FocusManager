package com.focusmanager.android.triggers.core

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow

/** An elapsed check opportunity from a saved checkpoint, never an expiry decision. */
internal data class ManualTimerAlarmCandidate(val state: TimerState, val elapsedDeadlineMillis: Long)

internal fun TimerState.alarmCandidate(): ManualTimerAlarmCandidate? {
    val now = checkpoint.monotonicMillis ?: return null
    if (phase != TimerPhase.RUNNING || checkpoint.bootId == null ||
        now < 0 || remainingMillis > Long.MAX_VALUE - now
    ) return null
    return ManualTimerAlarmCandidate(this, now + remainingMillis)
}

internal interface ElapsedWakePort {
    fun submitBestEffort(elapsedDeadlineMillis: Long)
    fun cancel()
}

internal enum class ElapsedWakeState {
    UNKNOWN, NO_ELIGIBLE_DEADLINE, SUBMITTED_BEST_EFFORT, UNAVAILABLE,
}

/** Called only under the runtime's reconciliation lock. A submission does not prove delivery. */
internal class CoalescedElapsedWake(private val port: ElapsedWakePort) {
    private var submittedAt: Long? = null
    private val current = MutableStateFlow(ElapsedWakeState.UNKNOWN)
    val state = current.asStateFlow()

    fun unavailable() {
        // Keep any previously requested wake on a read fault. The receiver re-checks authority.
        current.value = ElapsedWakeState.UNAVAILABLE
    }

    fun delivered() {
        submittedAt = null
        current.value = ElapsedWakeState.UNKNOWN
    }

    fun update(deadline: Long?, incomplete: Boolean = false) {
        // Do not cancel or postpone an already requested earlier check because part of the
        // persisted evidence is temporarily unreadable. A delivery always resets the receipt.
        if (incomplete && (deadline == null || submittedAt?.let { it < deadline } == true)) {
            unavailable()
            return
        }
        if (deadline == submittedAt &&
            (current.value == ElapsedWakeState.NO_ELIGIBLE_DEADLINE ||
                current.value == ElapsedWakeState.SUBMITTED_BEST_EFFORT)
        ) return

        try {
            if (deadline == null) port.cancel() else port.submitBestEffort(deadline)
            submittedAt = deadline
            current.value = if (deadline == null) ElapsedWakeState.NO_ELIGIBLE_DEADLINE
                else ElapsedWakeState.SUBMITTED_BEST_EFFORT
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            unavailable()
        }
    }
}
