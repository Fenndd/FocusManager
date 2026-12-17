package com.focusmanager.android.triggers.core.limits

import com.focusmanager.android.triggers.core.combination.ActivationEffect
import com.focusmanager.android.triggers.core.combination.ActivationReason
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.combination.TriggerKind
import java.time.LocalDate

/** A target decision, never a profile-session request. Deliberately not an ActivationReport. */
data class TargetLimitReport(
    val sourceId: String,
    val profileId: String,
    val kind: TriggerKind,
    val state: ActivationState,
    val reason: ActivationReason = ActivationReason.UNSPECIFIED,
    val date: LocalDate? = null,
    val blockedTargets: List<LimitTarget> = emptyList(),
) {
    val effect: ActivationEffect get() = ActivationEffect.TARGET_BLOCK
}

fun TimeBudgetEngine.targetReport(limitId: String, profileId: String): TargetLimitReport {
    val status = status(limitId)?.takeIf { it.profileId == profileId }
    val base = TargetLimitReport("time-limit:$limitId", profileId, TriggerKind.TIME_LIMIT, ActivationState.UNAVAILABLE)
    return when (status?.state) {
        TimeBudgetState.EXHAUSTED -> base.copy(
            state = ActivationState.ACTIVE, reason = ActivationReason.TIME_LIMIT_EXHAUSTED,
            date = status.date, blockedTargets = status.targets,
        )
        TimeBudgetState.RUNNING -> base.copy(state = ActivationState.INACTIVE)
        else -> base
    }
}

fun LaunchLimitEngine.targetReport(limitId: String, profileId: String): TargetLimitReport {
    val status = status(limitId)?.takeIf { it.profileId == profileId }
    val base = TargetLimitReport("launch-limit:$limitId", profileId, TriggerKind.LAUNCH_LIMIT, ActivationState.UNAVAILABLE)
    return when (status?.state) {
        LaunchLimitState.REACHED -> base.copy(
            state = ActivationState.ACTIVE, reason = ActivationReason.LAUNCH_LIMIT_REACHED,
            date = status.date, blockedTargets = listOf(status.target),
        )
        LaunchLimitState.OPEN -> base.copy(state = ActivationState.INACTIVE)
        else -> base
    }
}
