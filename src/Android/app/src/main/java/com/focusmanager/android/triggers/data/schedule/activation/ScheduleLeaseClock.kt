package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.schedule.ScheduleOccurrence
import com.focusmanager.android.triggers.core.schedule.ScheduleSnapshot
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

internal class FiniteScheduleLeaseClock private constructor(
    val startsAt: Instant,
    val endsAt: Instant,
    val openedAt: Instant,
    val deviceZone: ZoneId,
    val bootId: String,
    val openingElapsedMillis: Long,
    val lastCheckedElapsedMillis: Long,
    val totalMillis: Long,
    val format: ScheduleLeaseFormat,
) {

    fun project(now: ProtectedTimeReading): ScheduleLeaseProgress {
        val elapsed = now.monotonicMillis ?: return ScheduleLeaseProgress.Unavailable
        if (now.bootId != bootId || elapsed < lastCheckedElapsedMillis) return ScheduleLeaseProgress.Unavailable
        val spent = elapsed - openingElapsedMillis
        return if (spent >= totalMillis) ScheduleLeaseProgress.Expired
        else ScheduleLeaseProgress.Holding(elapsed, totalMillis - spent)
    }

    companion object {
        /** Ordinary participation and existing leases keep the original V1 range. */
        fun open(occurrence: ScheduleOccurrence, tick: ScheduleLeaseTick): FiniteScheduleLeaseClock? =
            open(occurrence, tick, ScheduleLeaseFormat.V1)

        fun openForScheduleOnly(snapshot: ScheduleSnapshot, tick: ScheduleLeaseTick): FiniteScheduleLeaseClock? {
            val current = snapshot.current ?: return null
            return open(current, tick) ?: if (snapshot.hasWitnessedCurrentBounds) {
                open(current, tick, ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2)
            } else null
        }

        private fun open(
            occurrence: ScheduleOccurrence,
            tick: ScheduleLeaseTick,
            format: ScheduleLeaseFormat,
        ): FiniteScheduleLeaseClock? {
            val end = occurrence.endUtc ?: return null
            if (occurrence.key != occurrence.startUtc.toString()) return null
            val opened = tick.time.wallClock?.utc ?: return null
            val zone = tick.deviceZone ?: return null
            val boot = tick.time.bootId ?: return null
            val elapsed = tick.time.monotonicMillis ?: return null
            return validated(occurrence.startUtc, end, opened, zone, boot, elapsed, elapsed, format)
        }

        fun fromStored(
            startsAt: String,
            endsAt: String,
            openedAt: String,
            zone: String,
            bootId: String,
            openingElapsedMillis: Long,
            lastCheckedElapsedMillis: Long,
            format: ScheduleLeaseFormat = ScheduleLeaseFormat.V1,
        ): FiniteScheduleLeaseClock? = try {
            val start = Instant.parse(startsAt)
            val end = Instant.parse(endsAt)
            val open = Instant.parse(openedAt)
            val deviceZone = ZoneId.of(zone)
            if (start.toString() != startsAt || end.toString() != endsAt ||
                open.toString() != openedAt || deviceZone.id != zone
            ) null else validated(start, end, open, deviceZone, bootId, openingElapsedMillis, lastCheckedElapsedMillis, format)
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
            format: ScheduleLeaseFormat,
        ): FiniteScheduleLeaseClock? {
            if (end <= start) return null
            val wholeWindow = Duration.between(start, end)
            if (start.nano != 0 || end.nano != 0 || !format.accepts(wholeWindow) ||
                opened < start || boot.isBlank() || openingElapsedMillis < 0 ||
                lastCheckedElapsedMillis < openingElapsedMillis
            ) return null
            if (opened >= end) return null
            val tail = Duration.between(opened, end) // Positive and bounded by wholeWindow.
            val openingTail = tail.toMillis() + if (tail.nano % 1_000_000 == 0) 0L else 1L
            if (lastCheckedElapsedMillis - openingElapsedMillis >= openingTail ||
                format == ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2 && openingTail > Long.MAX_VALUE - openingElapsedMillis
            ) return null
            return FiniteScheduleLeaseClock(
                start, end, opened, zone, boot, openingElapsedMillis, lastCheckedElapsedMillis, openingTail, format,
            )
        }
    }
}

internal sealed interface ScheduleLeaseProgress {
    data class Holding(val observedElapsedMillis: Long, val remainingMillis: Long) : ScheduleLeaseProgress
    data object Expired : ScheduleLeaseProgress
    data object Unavailable : ScheduleLeaseProgress
}

internal enum class ScheduleLeaseFormat(val codecVersion: Long) {
    V1(1L),
    EXTENDED_SCHEDULE_ONLY_V2(2L);

    fun accepts(window: Duration): Boolean = when (this) {
        V1 -> !window.isZero && !window.isNegative && window < LEGACY_LIMIT
        // Implementation ceiling for one skipped weekly gap (<14 local days + at most 36h
        // offset difference). Never choose an end from this bound or use a clipped occurrence.
        EXTENDED_SCHEDULE_ONLY_V2 -> window >= LEGACY_LIMIT && window < EXTENDED_LIMIT
    }

    private companion object {
        val LEGACY_LIMIT: Duration = Duration.ofDays(8)
        val EXTENDED_LIMIT: Duration = Duration.ofDays(16)
    }
}
