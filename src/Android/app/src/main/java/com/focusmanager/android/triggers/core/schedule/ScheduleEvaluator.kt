package com.focusmanager.android.triggers.core.schedule

import java.time.DayOfWeek
import java.time.Duration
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
    private val continuousThreshold = Duration.ofDays(8)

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

        // As in T089, a chain eight days long within the lookaround covers the week.
        val continuous = Duration.between(open.start, open.end) >= continuousThreshold
        val current = ScheduleOccurrence(
            if (continuous) "continuous" else open.start.truncatedTo(ChronoUnit.SECONDS).toString(),
            open.start,
            if (continuous) null else open.end,
            open.ids.toList(),
        )
        val next = current.endUtc?.let { end -> chains.firstOrNull { it.start >= end }?.start }
        return ScheduleSnapshot(current, next, current.endUtc)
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
