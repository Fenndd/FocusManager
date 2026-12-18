package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ElapsedWakeState
import com.focusmanager.android.triggers.core.ProtectedTimeReading

/** Everything here refers to an existing, exactly validated schedule-only Room lease. */
internal data class ScheduleExpiryPlan(
    val expired: Set<ScheduleOnlySessionKey>,
    val wake: ScheduleExpiryWakeOffer?,
    val incomplete: Boolean,
) {
    fun submittedWake(state: ElapsedWakeState?): ScheduleExpiryWakeOffer? =
        wake.takeIf { state == ElapsedWakeState.SUBMITTED_BEST_EFFORT }
}

/** A single coalesced wake can cover all exact owners tied at the earliest deadline. */
internal data class ScheduleExpiryWakeOffer(
    val elapsedDeadline: Long,
    val owners: Set<ScheduleOnlySessionKey>,
)

internal enum class ScheduleExpiryWakeStatus { BEST_EFFORT, NOT_CONFIRMED }

internal fun scheduleExpiryWakeStatus(
    key: ScheduleOnlySessionKey,
    verified: Boolean,
    elapsedDeadline: Long?,
    submitted: ScheduleExpiryWakeOffer?,
): ScheduleExpiryWakeStatus? {
    if (!verified) return null // Lost continuity is a separate, stronger session warning.
    return if (submitted != null && elapsedDeadline == submitted.elapsedDeadline && key in submitted.owners) {
        ScheduleExpiryWakeStatus.BEST_EFFORT
    } else ScheduleExpiryWakeStatus.NOT_CONFIRMED
}

internal fun ScheduleLeaseProgress.Holding.elapsedDeadlineOrNull(): Long? =
    if (remainingMillis <= Long.MAX_VALUE - observedElapsedMillis) observedElapsedMillis + remainingMillis else null

internal fun planScheduleExpiry(
    clocks: Map<ScheduleOnlySessionKey, FiniteScheduleLeaseClock>,
    missingOwners: Boolean,
    at: ProtectedTimeReading,
): ScheduleExpiryPlan {
    val expired = linkedSetOf<ScheduleOnlySessionKey>()
    var earliest: Long? = null
    val earliestOwners = linkedSetOf<ScheduleOnlySessionKey>()
    var incomplete = missingOwners
    for ((key, clock) in clocks) {
        when (val state = clock.project(at)) {
            ScheduleLeaseProgress.Expired -> expired += key
            ScheduleLeaseProgress.Unavailable -> incomplete = true
            is ScheduleLeaseProgress.Holding -> {
                val deadline = state.elapsedDeadlineOrNull()
                when {
                    deadline == null -> incomplete = true
                    earliest == null || deadline < earliest -> {
                        earliest = deadline
                        earliestOwners.clear()
                        earliestOwners += key
                    }
                    deadline == earliest -> earliestOwners += key
                    else -> Unit
                }
            }
        }
    }
    return ScheduleExpiryPlan(expired, earliest?.let { ScheduleExpiryWakeOffer(it, earliestOwners) }, incomplete)
}
