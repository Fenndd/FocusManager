package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.schedule.ScheduleOccurrence
import java.time.DateTimeException
import java.time.Duration
import java.time.Instant
import java.time.ZoneId

internal data class ScheduleLeaseTick(val time: ProtectedTimeReading, val deviceZone: ZoneId?)

internal sealed interface ScheduleLeaseResult {
    data class Holding(val occurrenceStartUtc: Instant, val remainingMillis: Long) : ScheduleLeaseResult
    data object Inactive : ScheduleLeaseResult
    data object Terminal : ScheduleLeaseResult
    data object Detached : ScheduleLeaseResult
    data object NoEligibleSession : ScheduleLeaseResult
    data object StaleDefinition : ScheduleLeaseResult
    data object Unavailable : ScheduleLeaseResult
}

internal data class FiniteScheduleLeaseClock(
    val startsAt: Instant,
    val endsAt: Instant,
    val openedAt: Instant,
    val deviceZone: ZoneId,
    val bootId: String,
    val openingElapsedMillis: Long,
    val lastCheckedElapsedMillis: Long,
) {
    val totalMillis: Long get() = checkNotNull(finiteTailMillis(openedAt, endsAt))

    fun project(now: ProtectedTimeReading): ScheduleLeaseProgress {
        val elapsed = now.monotonicMillis ?: return ScheduleLeaseProgress.Unavailable
        if (now.bootId != bootId || elapsed < lastCheckedElapsedMillis) return ScheduleLeaseProgress.Unavailable
        val spent = elapsed - openingElapsedMillis
        return if (spent >= totalMillis) ScheduleLeaseProgress.Expired
        else ScheduleLeaseProgress.Holding(elapsed, totalMillis - spent)
    }

    companion object {
        /* Finite evaluator unions are shorter than eight days, unlike its continuous sentinel. */
        fun open(occurrence: ScheduleOccurrence, tick: ScheduleLeaseTick): FiniteScheduleLeaseClock? {
            val end = occurrence.endUtc ?: return null
            if (occurrence.key != occurrence.startUtc.toString()) return null
            val opened = tick.time.wallClock?.utc ?: return null
            val zone = tick.deviceZone ?: return null
            val boot = tick.time.bootId ?: return null
            val elapsed = tick.time.monotonicMillis ?: return null
            return validated(occurrence.startUtc, end, opened, zone, boot, elapsed, elapsed)
        }

        fun fromStored(
            startsAt: String,
            endsAt: String,
            openedAt: String,
            zone: String,
            bootId: String,
            openingElapsedMillis: Long,
            lastCheckedElapsedMillis: Long,
        ): FiniteScheduleLeaseClock? = try {
            val start = Instant.parse(startsAt)
            val end = Instant.parse(endsAt)
            val open = Instant.parse(openedAt)
            val deviceZone = ZoneId.of(zone)
            if (start.toString() != startsAt || end.toString() != endsAt ||
                open.toString() != openedAt || deviceZone.id != zone
            ) null else validated(start, end, open, deviceZone, bootId, openingElapsedMillis, lastCheckedElapsedMillis)
        } catch (_: DateTimeException) {
            null
        }

        private fun validated(
            start: Instant,
            end: Instant,
            opened: Instant,
            zone: ZoneId,
            boot: String,
            openingElapsedMillis: Long,
            lastCheckedElapsedMillis: Long,
        ): FiniteScheduleLeaseClock? {
            val wholeWindow = finiteTailMillis(start, end) ?: return null
            if (start.nano != 0 || end.nano != 0 || wholeWindow >= MAXIMUM_FINITE_WINDOW.toMillis() ||
                opened < start || boot.isBlank() || openingElapsedMillis < 0 ||
                lastCheckedElapsedMillis < openingElapsedMillis
            ) return null
            val openingTail = finiteTailMillis(opened, end) ?: return null
            if (lastCheckedElapsedMillis - openingElapsedMillis >= openingTail) return null
            return FiniteScheduleLeaseClock(start, end, opened, zone, boot, openingElapsedMillis, lastCheckedElapsedMillis)
        }
    }
}

internal sealed interface ScheduleLeaseProgress {
    data class Holding(val observedElapsedMillis: Long, val remainingMillis: Long) : ScheduleLeaseProgress
    data object Expired : ScheduleLeaseProgress
    data object Unavailable : ScheduleLeaseProgress
}

private val MAXIMUM_FINITE_WINDOW = Duration.ofDays(8)

private fun finiteTailMillis(start: Instant, end: Instant): Long? {
    if (end <= start) return null
    val tail = Duration.between(start, end)
    if (tail >= MAXIMUM_FINITE_WINDOW) return null
    return tail.toMillis() + if (tail.nano % 1_000_000 == 0) 0L else 1L
}
