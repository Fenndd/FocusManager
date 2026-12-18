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

internal interface ManualTimerAlarmPort {
    fun submitBestEffort(elapsedDeadlineMillis: Long)
    fun cancel()
}

internal enum class ManualTimerAlarmState {
    UNKNOWN, NO_ELIGIBLE_DEADLINE, SUBMITTED_BEST_EFFORT, UNAVAILABLE,
}

/** Called only under the runtime's reconciliation lock. A submission does not prove delivery. */
internal class ManualTimerAlarm(private val port: ManualTimerAlarmPort) {
    private var submittedAt: Long? = null
    private val current = MutableStateFlow(ManualTimerAlarmState.UNKNOWN)
    val state = current.asStateFlow()

    fun unavailable() {
        // Keep any previously requested wake on a read fault. The receiver re-checks authority.
        current.value = ManualTimerAlarmState.UNAVAILABLE
    }

    fun delivered() {
        submittedAt = null
        current.value = ManualTimerAlarmState.UNKNOWN
    }

    fun update(deadline: Long?) {
        if (deadline == submittedAt &&
            (current.value == ManualTimerAlarmState.NO_ELIGIBLE_DEADLINE ||
                current.value == ManualTimerAlarmState.SUBMITTED_BEST_EFFORT)
        ) return

        try {
            if (deadline == null) port.cancel() else port.submitBestEffort(deadline)
            submittedAt = deadline
            current.value = if (deadline == null) ManualTimerAlarmState.NO_ELIGIBLE_DEADLINE
                else ManualTimerAlarmState.SUBMITTED_BEST_EFFORT
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            unavailable()
        }
    }
}
