package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading

/** Everything here refers to an existing, exactly validated schedule-only Room lease. */
internal data class ScheduleExpiryPlan(
    val expired: Set<ScheduleOnlySessionKey>,
    val elapsedDeadline: Long?,
    val incomplete: Boolean,
)

internal fun planScheduleExpiry(
    clocks: Map<ScheduleOnlySessionKey, FiniteScheduleLeaseClock>,
    missingOwners: Boolean,
    at: ProtectedTimeReading,
): ScheduleExpiryPlan {
    val expired = linkedSetOf<ScheduleOnlySessionKey>()
    var earliest: Long? = null
    var incomplete = missingOwners
    for ((key, clock) in clocks) {
        when (val state = clock.project(at)) {
            ScheduleLeaseProgress.Expired -> expired += key
            ScheduleLeaseProgress.Unavailable -> incomplete = true
            is ScheduleLeaseProgress.Holding -> {
                if (state.remainingMillis > Long.MAX_VALUE - state.observedElapsedMillis) {
                    incomplete = true
                } else {
                    val deadline = state.observedElapsedMillis + state.remainingMillis
                    earliest = minOf(earliest ?: deadline, deadline)
                }
            }
        }
    }
    return ScheduleExpiryPlan(expired, earliest, incomplete)
}
