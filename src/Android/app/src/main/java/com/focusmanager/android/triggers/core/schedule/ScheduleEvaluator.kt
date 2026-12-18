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
    internal val hasWitnessedCurrentBounds: Boolean = false,
)

/** Weekly device-zone evaluation only. It does not select a zone from stored profile metadata. */
object ScheduleEvaluator {
    private const val DAYS_BEFORE = 14L
    private const val DAYS_AFTER = 21L
    private const val SCHEDULE_ONLY_DAYS_BEFORE = 21L
    private const val PROOF_EDGE_PADDING_DAYS = 3L
    private const val NANOS_PER_DAY = 86_400_000_000_000L
    private const val NANOS_PER_WEEK = 7 * NANOS_PER_DAY

    fun evaluate(windows: List<ScheduleWindow>, instantUtc: Instant, zone: ZoneId): ScheduleSnapshot =
        evaluate(windows, instantUtc, zone, proveBounds = false)

    /** Standalone extended leases need complete witnessed endpoints, not just an apparent finite chain. */
    internal fun evaluateForScheduleOnly(windows: List<ScheduleWindow>, instantUtc: Instant, zone: ZoneId): ScheduleSnapshot =
        evaluate(windows, instantUtc, zone, proveBounds = true)

    private fun evaluate(
        windows: List<ScheduleWindow>,
        instantUtc: Instant,
        zone: ZoneId,
        proveBounds: Boolean,
    ): ScheduleSnapshot {
        val usable = windows.filter(ScheduleWindow::usable)
        if (usable.isEmpty()) return ScheduleSnapshot(null, null, null)
        val today = instantUtc.atZone(zone).toLocalDate()
        val daysBefore = if (proveBounds) SCHEDULE_ONLY_DAYS_BEFORE else DAYS_BEFORE
        val intervals = buildList {
            for (offset in -daysBefore until DAYS_AFTER) {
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

        val openIndex = chains.indexOfFirst { it.start <= instantUtc && instantUtc < it.end }
        if (openIndex < 0) {
            val start = chains.firstOrNull { it.start > instantUtc }?.start
            return ScheduleSnapshot(null, start, start)
        }

        val open = chains[openIndex]
        // A DST gap can remove one weekly break and join two weeks without making the
        // schedule continuous. Decide continuity from its repeating wall-time coverage.
        val continuous = coversWeek(usable)
        // The extra proof horizon must not alter the legacy continuous sentinel's identity.
        if (proveBounds && continuous) return evaluate(windows, instantUtc, zone, proveBounds = false)
        val current = ScheduleOccurrence(
            if (continuous) "continuous" else open.start.truncatedTo(ChronoUnit.SECONDS).toString(),
            open.start,
            if (continuous) null else open.end,
            open.ids.toList(),
        )
        val next = current.endUtc?.let { end -> chains.firstOrNull { it.start >= end }?.start }
        val witnessed = proveBounds && !continuous && witnessedScheduleBounds(
            open.start, open.end,
            chains.getOrNull(openIndex - 1)?.end, chains.getOrNull(openIndex + 1)?.start,
            // An omitted window can run overnight, and legal Java offsets can differ by up to
            // 36h. Three dates of padding keep omitted intervals from connecting to this chain.
            earliestInstant(zone, today.minusDays(daysBefore - PROOF_EDGE_PADDING_DAYS).atStartOfDay()),
            earliestInstant(zone, today.plusDays(DAYS_AFTER - PROOF_EDGE_PADDING_DAYS).atStartOfDay()),
        )
        return ScheduleSnapshot(current, next, current.endUtc, witnessed)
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

/** The neighbours prove real gaps; the padded horizon excludes unobserved bridges at either edge. */
internal fun witnessedScheduleBounds(
    start: Instant,
    end: Instant,
    previousEnd: Instant?,
    nextStart: Instant?,
    safeFrom: Instant,
    safeUntil: Instant,
): Boolean =
    safeFrom < start && start < end && end < safeUntil &&
        previousEnd != null && previousEnd < start && nextStart != null && end < nextStart
