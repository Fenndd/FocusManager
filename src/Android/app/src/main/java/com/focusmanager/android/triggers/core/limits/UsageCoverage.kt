package com.focusmanager.android.triggers.core.limits

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.time.DateTimeException
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId

internal fun ProtectedTimeReading.deviceDate(zone: ZoneId): LocalDate? {
    val instant = wallClock?.utc ?: return null
    return try {
        instant.atZone(zone).toLocalDate()
    } catch (_: DateTimeException) {
        null
    }
}

internal object UsageCoverage {
    private val maximumWallSpan = Duration.ofDays(366)

    fun attribute(interval: UsageInterval): List<UsageSpan> {
        val from = interval.start.monotonicMillis ?: return emptyList()
        val to = interval.end.monotonicMillis ?: return emptyList()
        val boot = interval.start.bootId ?: return emptyList()
        val start = interval.start.wallClock?.utc ?: return emptyList()
        val end = interval.end.wallClock?.utc ?: return emptyList()
        if (!interval.target.valid || !validBootId(boot) || boot != interval.end.bootId || from < 0 || to <= from) {
            return emptyList()
        }
        return try {
            var cursor = from
            split(start, end, to - from, interval.captureZone).map { (date, millis) ->
                UsageSpan(date, boot, cursor, cursor + millis).also { cursor = it.endMillis }
            }
        } catch (_: DateTimeException) {
            emptyList()
        }
    }

    private fun split(start: Instant, end: Instant, measured: Long, zone: ZoneId): List<Pair<LocalDate, Long>> {
        val endDate = end.atZone(zone).toLocalDate()
        if (end < start || Duration.between(start, end) > maximumWallSpan) return listOf(endDate to measured)

        val parts = mutableListOf<Pair<LocalDate, Long>>()
        var cursor = start
        var elapsed = 0L
        // In any fixed-offset stretch the next UTC cut is the following midnight, or the
        // earlier offset transition. Re-evaluate the date after either cut, including a skip/fold.
        while (cursor < end && elapsed < measured) {
            val local = cursor.atZone(zone)
            val midnight = local.toLocalDate().plusDays(1).atStartOfDay().toInstant(local.offset)
            val transition = zone.rules.nextTransition(cursor)?.instant
            val boundary = if (transition != null && transition < midnight) transition else midnight
            if (boundary > end) break
            check(boundary > cursor)
            val cut = minOf(measured, Duration.between(start, boundary).toMillis())
            if (cut > elapsed) {
                parts += local.toLocalDate() to cut - elapsed
                elapsed = cut
            }
            cursor = boundary
        }
        if (measured > elapsed) parts += endDate to measured - elapsed
        return parts
    }

    /** Add only uncovered geometry. An older record's date wins even across a wall/zone replay. */
    fun add(observed: UsageSpan, existing: List<UsageSpan>): List<UsageSpan> {
        var cursor = observed.startMillis
        val additions = mutableListOf<UsageSpan>()
        for (old in existing.sortedBy(UsageSpan::startMillis)) {
            if (old.endMillis <= cursor) continue
            if (old.startMillis >= observed.endMillis) break
            if (old.startMillis > cursor) additions += observed.copy(startMillis = cursor, endMillis = old.startMillis)
            cursor = old.endMillis
        }
        if (cursor < observed.endMillis) additions += observed.copy(startMillis = cursor)
        return if (additions.isEmpty()) existing else unite(existing + additions)
    }

    fun total(spans: List<UsageSpan>): Long = unite(spans).fold(0L) { sum, span ->
        saturatingAdd(sum, span.endMillis - span.startMillis)
    }

    private fun unite(spans: List<UsageSpan>): List<UsageSpan> = buildList {
        for (group in spans.groupBy { it.date to it.bootId }.values) {
            var pending: UsageSpan? = null
            for (span in group.sortedWith(compareBy(UsageSpan::startMillis, UsageSpan::endMillis))) {
                val last = pending
                if (last == null) {
                    pending = span
                } else if (last.endMillis >= span.startMillis) {
                    pending = last.copy(endMillis = maxOf(last.endMillis, span.endMillis))
                } else {
                    add(last)
                    pending = span
                }
            }
            pending?.let(::add)
        }
    }
}
