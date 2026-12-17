package com.focusmanager.android.triggers.core.limits

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID

data class UsageInterval(
    val target: LimitTarget,
    val start: ProtectedTimeReading,
    val end: ProtectedTimeReading,
    val captureZone: ZoneId,
)

fun interface UsageEventPort { suspend fun drain(): List<UsageInterval> }

data class TimeBudgetLimit(
    val id: String,
    val profileId: String,
    val kind: LimitTargetKind,
    val members: List<LimitTarget>,
    val allowanceMillis: Long,
)

enum class TimeBudgetState { RUNNING, EXHAUSTED, UNSUPPORTED, UNAVAILABLE }

data class TimeBudgetStatus(
    val limitId: String,
    val profileId: String,
    val state: TimeBudgetState,
    val date: LocalDate?,
    val consumedMillis: Long,
    val allowanceMillis: Long,
    val targets: List<LimitTarget>,
) {
    val remainingMillis: Long get() = (allowanceMillis - consumedMillis).coerceAtLeast(0)
}

enum class LaunchEventKind { DELIBERATE_OPEN, HELPER_PROCESS, TECHNICAL_RESTART }

/** Each distinct deliberate event gets a new ID; redelivery keeps the original capture date and ID. */
data class LaunchEvent(
    val targetId: String,
    val kind: LaunchEventKind,
    val at: ProtectedTimeReading,
    val eventId: UUID,
    val date: LocalDate?,
    val targetAlreadyBlocked: Boolean = false,
) {
    val target: LimitTarget get() = LimitTarget(LimitTargetKind.APP, targetId)
}

fun interface LaunchEventPort { suspend fun drain(): List<LaunchEvent> }

data class LaunchLimit(val id: String, val profileId: String, val targetId: String, val maxLaunchesPerDay: Int) {
    val target: LimitTarget get() = LimitTarget(LimitTargetKind.APP, targetId)
}

enum class LaunchOutcome { IGNORED, COUNTED, DENIED, UNAVAILABLE }

data class LaunchEventResult(
    val event: LaunchEvent,
    val limitId: String?,
    val outcome: LaunchOutcome,
    val redelivery: Boolean = false,
)

enum class LaunchLimitState { OPEN, REACHED, UNAVAILABLE }

data class LaunchLimitStatus(
    val limitId: String,
    val profileId: String,
    val state: LaunchLimitState,
    val date: LocalDate?,
    val launches: Int,
    val denied: Int,
    val maxLaunchesPerDay: Int,
    val target: LimitTarget,
)

data class LaunchTickResult(val results: List<LaunchEventResult>, val statuses: List<LaunchLimitStatus>)
