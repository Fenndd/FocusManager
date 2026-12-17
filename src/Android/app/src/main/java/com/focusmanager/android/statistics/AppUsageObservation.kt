package com.focusmanager.android.statistics

import java.time.DateTimeException
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID

/** Only package identities can reach the Android app-usage or blocked-attempt store. */
@JvmInline
internal value class StatisticsAppId(val packageName: String) {
    init {
        require(packageName.length <= 255 && (packageName == "android" || PACKAGE_PATTERN.matches(packageName))) {
            "An application package identity is required"
        }
    }

    private companion object {
        val PACKAGE_PATTERN = Regex("[A-Za-z][A-Za-z0-9_]*(?:\\.[A-Za-z][A-Za-z0-9_]*)+")
    }
}

internal enum class UsageAccess { GRANTED, DENIED, UNKNOWN }
internal enum class ProvenAppSurface { FOREGROUND, PICTURE_IN_PICTURE }

/** These are explicitly attested snapshots, not heuristics over raw Android UsageEvents. */
internal sealed interface UsageDeviceState {
    data object NoEligibleApp : UsageDeviceState // Includes locked, minimized and background.
    data object Unproven : UsageDeviceState
    data class Visible(
        val app: StatisticsAppId,
        val surface: ProvenAppSurface,
        val lastInteractionElapsedMs: Long?,
        val verifiedPlayingMedia: Boolean = false,
    ) : UsageDeviceState
}

internal data class UsageMoment(val epoch: Long, val elapsedMs: Long)

internal sealed interface UsageObservationEvent {
    val at: UsageMoment

    data class State(override val at: UsageMoment, val state: UsageDeviceState) : UsageObservationEvent
    data class AccessLost(override val at: UsageMoment) : UsageObservationEvent
}

/**
 * One immutable, fully covered observation interval. An eventual adapter must split on an observed
 * zone or epoch change, attest uninterrupted access/coverage and keep the capture ID on delivery
 * retries. Independent intervals must not overlap. None of the raw snapshots is stored.
 */
internal data class CapturedAppUsage(
    val captureId: UUID,
    val start: UsageMoment,
    val end: UsageMoment,
    val startedAtUtc: Instant,
    val zone: ZoneId,
    val accessAtStart: UsageAccess,
    val accessAtEnd: UsageAccess,
    val continuousAccessProven: Boolean,
    val completeCoverageProven: Boolean,
    val initialState: UsageDeviceState,
    val events: List<UsageObservationEvent> = emptyList(),
)

internal enum class UsageUnavailableReason { ACCESS_DENIED, ACCESS_UNKNOWN, ACCESS_REVOKED, INCOMPLETE_COVERAGE }

internal data class MeasuredAppUsage(
    val date: LocalDate,
    val app: StatisticsAppId,
    val zone: RecordingZone,
    val elapsedMs: Long,
)

internal sealed interface AppUsageMeasurement {
    data class Measured(val increments: List<MeasuredAppUsage>) : AppUsageMeasurement
    data class Unavailable(val reason: UsageUnavailableReason) : AppUsageMeasurement
}

internal object AppUsageCollector {
    private const val IDLE_MS = 5 * 60 * 1000L
    // Bound each synthetic batch, not history. A proved longer capture can be submitted in parts.
    private const val MAX_BATCH_MS = 48 * 60 * 60 * 1000L

    fun measure(observation: CapturedAppUsage): AppUsageMeasurement {
        val (captureId, start, end, anchor, zone, initialAccess, finalAccess) = observation
        val events = observation.events.toList()
        val unavailable = when {
            events.any { it is UsageObservationEvent.AccessLost } ||
                (initialAccess == UsageAccess.GRANTED && finalAccess == UsageAccess.DENIED) ->
                UsageUnavailableReason.ACCESS_REVOKED
            initialAccess == UsageAccess.DENIED || finalAccess == UsageAccess.DENIED ->
                UsageUnavailableReason.ACCESS_DENIED
            initialAccess != UsageAccess.GRANTED || finalAccess != UsageAccess.GRANTED ||
                !observation.continuousAccessProven -> UsageUnavailableReason.ACCESS_UNKNOWN
            !observation.completeCoverageProven || !validUuid(captureId) || anchor.nano % 1_000_000 != 0 ||
                start.epoch != end.epoch || start.epoch < 0 || start.elapsedMs < 0 ||
                end.elapsedMs <= start.elapsedMs || end.elapsedMs - start.elapsedMs > MAX_BATCH_MS ->
                UsageUnavailableReason.INCOMPLETE_COVERAGE
            else -> null
        }
        if (unavailable != null) return AppUsageMeasurement.Unavailable(unavailable)

        val totals = mutableMapOf<Pair<LocalDate, StatisticsAppId>, Long>()
        var cursor = start.elapsedMs
        var state = observation.initialState
        try {
            if (reentersPreviousDate(anchor, anchor.plusMillis(end.elapsedMs - start.elapsedMs), zone)) {
                return incomplete()
            }
            for (event in events) {
                val at = event.at
                if (at.epoch != start.epoch || at.elapsedMs < cursor || at.elapsedMs > end.elapsedMs ||
                    !measureSpan(state, cursor, at.elapsedMs, start.elapsedMs, anchor, zone, totals)
                ) return incomplete()
                cursor = at.elapsedMs
                state = (event as UsageObservationEvent.State).state // AccessLost already rejected above.
            }
            if (!measureSpan(state, cursor, end.elapsedMs, start.elapsedMs, anchor, zone, totals)) {
                return incomplete()
            }
            return AppUsageMeasurement.Measured(totals.map { (key, elapsed) ->
                MeasuredAppUsage(key.first, key.second, RecordingZone.onDate(zone, key.first), elapsed)
            })
        } catch (_: DateTimeException) {
            return incomplete()
        } catch (_: IllegalArgumentException) {
            return incomplete()
        }
    }

    private fun measureSpan(
        state: UsageDeviceState,
        start: Long,
        end: Long,
        origin: Long,
        anchor: Instant,
        zone: ZoneId,
        totals: MutableMap<Pair<LocalDate, StatisticsAppId>, Long>,
    ): Boolean {
        if (end == start || state == UsageDeviceState.NoEligibleApp) return true
        if (state !is UsageDeviceState.Visible) return false
        val lastInput = state.lastInteractionElapsedMs
        if (lastInput != null && lastInput !in 0..start) return false
        val chargeUntil = if (state.verifiedPlayingMedia) {
            end
        } else {
            if (lastInput == null) return false
            // Charge at most five minutes after the last attested interaction.
            start + minOf(end - start, (IDLE_MS - (start - lastInput)).coerceAtLeast(0))
        }
        if (chargeUntil == start) return true

        // Elapsed observations determine duration; the captured wall instant/zone only place it on a date.
        var instant = anchor.plusMillis(start - origin)
        val stop = anchor.plusMillis(chargeUntil - origin)
        while (instant < stop) {
            val date = instant.atZone(zone).toLocalDate()
            val next = date.plusDays(1).atStartOfDay(zone).toInstant()
            val bound = minOf(next, stop)
            if (bound <= instant) return false
            val key = date to state.app
            totals[key] = totals.getOrDefault(key, 0) + Duration.between(instant, bound).toMillis()
            instant = bound
        }
        return true
    }

    // The existing cross-platform day rule assumes contiguous civil dates. Refuse this rare
    // historical rollback before writing amounts to the wrong date. Ordinary DST folds still work.
    private fun reentersPreviousDate(start: Instant, end: Instant, zone: ZoneId): Boolean {
        var next = zone.rules.nextTransition(start)
        while (next != null && next.instant < end) {
            val transition = next.instant
            val before = transition.minusNanos(1).atZone(zone).toLocalDate()
            val after = transition.atZone(zone).toLocalDate()
            if (after < before) return true
            next = zone.rules.nextTransition(transition)
        }
        return false
    }

    private fun incomplete(): AppUsageMeasurement.Unavailable =
        AppUsageMeasurement.Unavailable(UsageUnavailableReason.INCOMPLETE_COVERAGE)
}

internal fun validUuid(id: UUID): Boolean = id.mostSignificantBits != 0L || id.leastSignificantBits != 0L
