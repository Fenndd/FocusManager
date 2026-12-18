package com.focusmanager.android.triggers.core.schedule

import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalDateTime
import java.time.LocalTime
import java.time.ZoneId
import java.time.temporal.ChronoUnit

data class ScheduleWindow(
    val id: String,
    val days: Set<DayOfWeek>,
    val start: LocalTime,
    val end: LocalTime,
    val enabled: Boolean = true,
    val allDay: Boolean = false,
) {
    val usable: Boolean get() = enabled && days.isNotEmpty() && (allDay || start != end)
}

data class ScheduleOccurrence(
    val key: String,
    val startUtc: Instant,
    val endUtc: Instant?,
    val windowIds: List<String>,
) {
    val continuous: Boolean get() = endUtc == null
}

data class ScheduleSnapshot(
    val current: ScheduleOccurrence?,
    val nextStartUtc: Instant?,
    val nextTransitionUtc: Instant?,
)

/** Weekly device-zone evaluation only. It does not select a zone from stored profile metadata. */
object ScheduleEvaluator {
    private const val DAYS_BEFORE = 14L
    private const val DAYS_AFTER = 21L
    private const val NANOS_PER_DAY = 86_400_000_000_000L
    private const val NANOS_PER_WEEK = 7 * NANOS_PER_DAY

    fun evaluate(windows: List<ScheduleWindow>, instantUtc: Instant, zone: ZoneId): ScheduleSnapshot {
        val usable = windows.filter(ScheduleWindow::usable)
        if (usable.isEmpty()) return ScheduleSnapshot(null, null, null)
        val today = instantUtc.atZone(zone).toLocalDate()
        val intervals = buildList {
            for (offset in -DAYS_BEFORE until DAYS_AFTER) {
                val date = today.plusDays(offset)
                for (window in usable) {
                    if (date.dayOfWeek !in window.days) continue
                    val start = earliestInstant(zone, date.atTime(if (window.allDay) LocalTime.MIDNIGHT else window.start))
                    val endDate = if (window.allDay || window.end <= window.start) date.plusDays(1) else date
                    val end = earliestInstant(zone, endDate.atTime(if (window.allDay) LocalTime.MIDNIGHT else window.end))
                    if (end > start) add(Interval(start, end, sortedSetOf(window.id)))
                }
            }
        }

        val chains = mutableListOf<Interval>()
        for (interval in intervals.sortedWith(compareBy(Interval::start, Interval::end))) {
            val last = chains.lastOrNull()
            if (last != null && interval.start <= last.end) {
                last.end = maxOf(last.end, interval.end)
                last.ids += interval.ids
            } else {
                chains += interval
            }
        }

        val open = chains.find { it.start <= instantUtc && instantUtc < it.end }
        if (open == null) {
            val start = chains.firstOrNull { it.start > instantUtc }?.start
            return ScheduleSnapshot(null, start, start)
        }

        // A DST gap can remove one weekly break and join two weeks without making the
        // schedule continuous. Decide continuity from its repeating wall-time coverage.
        val continuous = coversWeek(usable)
        val current = ScheduleOccurrence(
            if (continuous) "continuous" else open.start.truncatedTo(ChronoUnit.SECONDS).toString(),
            open.start,
            if (continuous) null else open.end,
            open.ids.toList(),
        )
        val next = current.endUtc?.let { end -> chains.firstOrNull { it.start >= end }?.start }
        return ScheduleSnapshot(current, next, current.endUtc)
    }

    private fun coversWeek(windows: List<ScheduleWindow>): Boolean {
        val spans = buildList {
            for (window in windows) {
                val startInDay = if (window.allDay) 0L else window.start.toNanoOfDay()
                val endInDay = if (window.allDay) NANOS_PER_DAY else window.end.toNanoOfDay()
                for (day in window.days) {
                    val dayStart = day.ordinal * NANOS_PER_DAY
                    val start = dayStart + startInDay
                    val end = dayStart + endInDay + if (endInDay <= startInDay) NANOS_PER_DAY else 0L
                    add(start to minOf(end, NANOS_PER_WEEK))
                    if (end > NANOS_PER_WEEK) add(0L to (end - NANOS_PER_WEEK))
                }
            }
        }

        var coveredUntil = 0L
        for ((start, end) in spans.sortedBy { it.first }) {
            if (start > coveredUntil) return false
            coveredUntil = maxOf(coveredUntil, end)
            if (coveredUntil == NANOS_PER_WEEK) return true
        }
        return false
    }

    /** Use first legal instant for a gap, and first occurrence for a fold (not atZone's gap shift). */
    internal fun earliestInstant(zone: ZoneId, local: LocalDateTime): Instant {
        val rules = zone.rules
        val offsets = rules.getValidOffsets(local)
        return if (offsets.isEmpty()) checkNotNull(rules.getTransition(local)).instant
        else offsets.minOf { local.toInstant(it) }
    }

    private data class Interval(val start: Instant, var end: Instant, val ids: MutableSet<String>)
}
