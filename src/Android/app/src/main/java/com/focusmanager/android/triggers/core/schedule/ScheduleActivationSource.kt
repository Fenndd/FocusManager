package com.focusmanager.android.triggers.core.schedule

import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.combination.ActivationReason
import com.focusmanager.android.triggers.core.combination.ActivationReport
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.combination.TriggerKind
import java.time.Duration
import java.time.ZoneId

data class ScheduleRunInfo(val key: String, val remainingMillis: Long?, val elapsedUnverified: Boolean)

/** C3/C4: wall clock finds an open occurrence; elapsed time alone can close an in-process run. */
class ScheduleActivationSource(
    private val sourceId: String,
    private val profileId: String,
    windows: List<ScheduleWindow>,
    private val clock: ProtectedClock,
    private val zone: () -> ZoneId,
) {
    private val windows = windows.map { it.copy(days = it.days.toSet()) }
    private val completed = ArrayDeque<String>()
    private var run: Run? = null

    init {
        require(sourceId.isNotEmpty() && profileId.isNotEmpty())
    }

    @Synchronized
    fun currentRun(): ScheduleRunInfo? = run?.let {
        ScheduleRunInfo(it.key, it.remaining, it.elapsedUnverified)
    }

    @Synchronized
    fun evaluate(): ActivationReport {
        val now = clock.read()
        run?.let {
            it.advance(now)
            if (it.remaining != 0L) return active(it)
            completed.addLast(it.key)
            if (completed.size > 32) completed.removeFirst()
            run = null
        }

        val wall = now.wallClock?.utc ?: return report(ActivationState.UNAVAILABLE, ActivationReason.UNSPECIFIED)
        val occurrence = ScheduleEvaluator.evaluate(windows, wall, zone()).current
            ?: return report(ActivationState.INACTIVE, ActivationReason.SCHEDULE_CLOSED)
        if (occurrence.key in completed) {
            return report(ActivationState.INACTIVE, ActivationReason.SCHEDULE_ALREADY_RAN, occurrence.key)
        }

        val remaining = occurrence.endUtc?.let {
            val duration = Duration.between(wall, it)
            // Round up on the millisecond port so a positive fractional tail never expires early.
            duration.toMillis() + if (duration.nano % 1_000_000 == 0) 0L else 1L
        }
        val opened = Run(occurrence.key, remaining, now)
        run = opened
        return active(opened)
    }

    private fun active(run: Run) =
        report(ActivationState.ACTIVE, ActivationReason.SCHEDULE_WINDOW_OPEN, run.key, run.remaining)

    private fun report(
        state: ActivationState,
        reason: ActivationReason,
        occurrence: String? = null,
        remaining: Long? = null,
    ) = ActivationReport(sourceId, TriggerKind.SCHEDULE, profileId, state, reason, occurrence, remaining)

    private class Run(val key: String, var remaining: Long?, private var checkpoint: ProtectedTimeReading) {
        var elapsedUnverified = false
            private set

        fun advance(now: ProtectedTimeReading) {
            val left = remaining ?: return
            val before = checkpoint.monotonicMillis
            val after = now.monotonicMillis
            if (before == null || after == null || checkpoint.bootId != now.bootId || after < before) {
                // Includes source loss, a new boot and malformed/falling readings; do not use trusted wall time.
                elapsedUnverified = true
            } else {
                val credit = if (before < 0 && after > Long.MAX_VALUE + before) Long.MAX_VALUE else after - before
                remaining = if (credit >= left) 0 else left - credit
            }
            checkpoint = now
        }
    }
}
