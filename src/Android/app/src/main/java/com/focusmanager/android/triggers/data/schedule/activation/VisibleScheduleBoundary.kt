package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DateTimeException
import java.time.Duration
import java.time.Instant

private const val MIN_VISIBLE_REPLAN_MILLIS = 100L
private const val MAX_VISIBLE_REPLAN_MILLIS = 15 * 60 * 1_000L
private val WALL_SAMPLE_TOLERANCE = Duration.ofSeconds(2)

internal data class VisibleScheduleOpportunity(
    val profileId: String,
    val definitionRevision: Long,
    val startsAt: Instant,
)

internal fun dueVisibleScheduleOpportunities(
    forecast: Set<VisibleScheduleOpportunity>,
    tick: ScheduleLeaseTick,
): Set<VisibleScheduleOpportunity> {
    val now = tick.time.wallClock?.utc ?: return emptySet()
    if (tick.time.bootId == null || tick.time.monotonicMillis?.let { it < 0 } != false || tick.deviceZone == null) {
        return emptySet()
    }
    return forecast.filterTo(linkedSetOf()) { it.startsAt <= now }
}

internal const val VISIBLY_CROSSED_BOUNDARY_WAIT_MILLIS = MIN_VISIBLE_REPLAN_MILLIS

internal class VisibleForegroundReceipts {
    private val attempted = mutableSetOf<ScheduleOnlySessionKey>()

    fun unrequested(verified: Set<ScheduleOnlySessionKey>): Set<ScheduleOnlySessionKey> {
        attempted.retainAll(verified)
        return verified - attempted
    }

    fun recordAttempt(keys: Set<ScheduleOnlySessionKey>) { attempted.addAll(keys) }
}

internal data class VisibleCalendarPlan(
    val open: Set<VisibleScheduleOpportunity>,
    val upcoming: Set<VisibleScheduleOpportunity>,
) {
    fun newlyOpenedSince(previous: Set<VisibleScheduleOpportunity>): Set<VisibleScheduleOpportunity> = open - previous
}

internal data class ScheduleCalendarOpenings(val open: Instant?, val next: Instant?)

/** Calendar forecast only; never a session claim, wake, or grant. */
internal fun supportedScheduleOpenings(windows: List<ScheduleWindow>, tick: ScheduleLeaseTick): ScheduleCalendarOpenings {
    val empty = ScheduleCalendarOpenings(null, null)
    val wall = tick.time.wallClock ?: return empty
    val now = wall.utc
    val zone = tick.deviceZone ?: return empty
    if (tick.time.bootId == null || tick.time.monotonicMillis?.let { it < 0 } != false) return empty
    return try {
        val actual = ScheduleEvaluator.evaluateForScheduleOnly(windows, now, zone)
        val open = FiniteScheduleLeaseClock.openForScheduleOnly(actual, tick)?.startsAt
        var next = actual.nextStartUtc?.takeIf { it > now }
        repeat(4) {
            val candidate = next ?: return ScheduleCalendarOpenings(open, null)
            val future = ScheduleEvaluator.evaluateForScheduleOnly(windows, candidate, zone)
            val occurrence = future.current?.takeIf { it.startUtc == candidate }
                ?: return ScheduleCalendarOpenings(open, null)
            val end = occurrence.endUtc?.takeIf { it > candidate } ?: return ScheduleCalendarOpenings(open, null)
            // This is a forecast only. Admission will re-read actual wall and monotonic evidence.
            val sampledAtOpening = tick.copy(time = tick.time.copy(wallClock = wall.copy(utc = candidate)))
            if (FiniteScheduleLeaseClock.openForScheduleOnly(future, sampledAtOpening) != null) {
                return ScheduleCalendarOpenings(open, candidate)
            }
            // Unsupported but finite: examine only a bounded number of following chains.
            next = ScheduleEvaluator.evaluateForScheduleOnly(windows, end, zone).nextStartUtc?.takeIf { it >= end }
        }
        ScheduleCalendarOpenings(open, null)
    } catch (_: DateTimeException) {
        empty
    }
}

/** Evaluate from paired device-wall and elapsed samples; do not extend an existing lease. */
internal fun visibleScheduleWait(
    plannedAt: ScheduleLeaseTick,
    checkedAt: ScheduleLeaseTick,
    opening: Instant?,
): Long? {
    val target = opening ?: return null
    val oldWall = plannedAt.time.wallClock?.utc ?: return null
    val newWall = checkedAt.time.wallClock?.utc ?: return null
    val startElapsed = plannedAt.time.monotonicMillis ?: return null
    val endElapsed = checkedAt.time.monotonicMillis ?: return null
    val originalBoot = plannedAt.time.bootId ?: return null
    val originalZone = plannedAt.deviceZone ?: return null
    val latestZone = checkedAt.deviceZone ?: return null
    if (checkedAt.time.bootId != originalBoot || startElapsed < 0L || endElapsed < startElapsed || target <= oldWall) {
        return null
    }
    val spent = Duration.ofMillis(endElapsed - startElapsed)
    if (originalZone != latestZone || Duration.between(oldWall, newWall).minus(spent).abs() > WALL_SAMPLE_TOLERANCE) {
        return MIN_VISIBLE_REPLAN_MILLIS
    }
    val left = Duration.between(oldWall, target).minus(spent)
    if (left <= Duration.ofMillis(MIN_VISIBLE_REPLAN_MILLIS)) return MIN_VISIBLE_REPLAN_MILLIS
    if (left >= Duration.ofMillis(MAX_VISIBLE_REPLAN_MILLIS)) return MAX_VISIBLE_REPLAN_MILLIS
    return left.toMillis() + if (left.nano % 1_000_000 == 0) 0L else 1L
}
