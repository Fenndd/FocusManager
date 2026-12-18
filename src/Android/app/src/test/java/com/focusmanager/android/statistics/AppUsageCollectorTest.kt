package com.focusmanager.android.statistics

import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import java.util.UUID
import org.junit.Assert.*
import org.junit.Test

class AppUsageCollectorTest {
    @Test
    fun measuresAllDayOutsideSessionsAndExcludesIdleLockedMinimizedAndBackgroundIntervals() {
        val candidate = usageObservation(
            until = 24 * 60 * 60 * 1000L,
            state = UsageDeviceState.Visible(demoApp, ProvenAppSurface.FOREGROUND, 0),
            events = listOf(
                change(360_000, UsageDeviceState.NoEligibleApp), // Locked, stops any visible usage.
                change(600_000, UsageDeviceState.Visible(demoApp, ProvenAppSurface.PICTURE_IN_PICTURE, null, true)),
                change(1_200_000, UsageDeviceState.NoEligibleApp), // Playback no longer visible.
                change(3_600_000, UsageDeviceState.Visible(otherApp, ProvenAppSurface.FOREGROUND, 3_600_000)),
                change(3_630_000, UsageDeviceState.NoEligibleApp),
            ),
        )
        val result = AppUsageCollector.measure(candidate) as AppUsageMeasurement.Measured
        assertEquals(mapOf(demoApp to 900_000L, otherApp to 30_000L), result.increments.associate { it.app to it.elapsedMs })
        assertEquals(setOf(LocalDate.parse("2026-12-14")), result.increments.map { it.date }.toSet())
    }

    @Test
    fun distinguishesProvenEmptyFromUnknownLayoutAccessAndZeroWidth() {
        val base = usageObservation(state = UsageDeviceState.NoEligibleApp)
        assertEquals(AppUsageMeasurement.Measured(emptyList()), AppUsageCollector.measure(base))
        assertEquals(
            AppUsageMeasurement.Unavailable(UsageUnavailableReason.ACCESS_UNKNOWN),
            AppUsageCollector.measure(base.copy(accessAtEnd = UsageAccess.UNKNOWN)),
        )
        assertEquals(
            AppUsageMeasurement.Unavailable(UsageUnavailableReason.ACCESS_DENIED),
            AppUsageCollector.measure(base.copy(accessAtStart = UsageAccess.DENIED, accessAtEnd = UsageAccess.DENIED)),
        )
        for (invalid in listOf(
            base.copy(completeCoverageProven = false),
            base.copy(initialState = UsageDeviceState.Unproven),
            base.copy(initialState = UsageDeviceState.Visible(demoApp, ProvenAppSurface.FOREGROUND, null)),
            base.copy(end = base.start),
        )) {
            assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.INCOMPLETE_COVERAGE),
                AppUsageCollector.measure(invalid))
        }
    }

    @Test
    fun rejectsRevokedOrRegrantedObservationsAndNeverReturnsEarlierPartialUsage() {
        val visible = UsageDeviceState.Visible(demoApp, ProvenAppSurface.FOREGROUND, 0)
        val base = usageObservation(until = 60_000, state = visible)
        for (revoked in listOf(
            base.copy(accessAtEnd = UsageAccess.DENIED),
            base.copy(events = listOf(
                UsageObservationEvent.AccessLost(UsageMoment(7, 20_000)),
                change(25_000, visible), // Final grant restored but continuous evidence violated.
            )),
        )) {
            assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.ACCESS_REVOKED),
                AppUsageCollector.measure(revoked))
        }
        assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.ACCESS_UNKNOWN),
            AppUsageCollector.measure(base.copy(continuousAccessProven = false)))
        assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.INCOMPLETE_COVERAGE),
            AppUsageCollector.measure(base.copy(events = listOf(change(30_000, UsageDeviceState.Unproven)))))
    }

    @Test
    fun splitsMonotonicElapsedAtTheCapturedZoneMidnightWithoutInventingWallTime() {
        val candidate = usageObservation(
            until = 1_250, anchor = "2026-12-14T22:59:59.750Z", zone = ZoneId.of("Europe/Bratislava"),
        )
        val result = AppUsageCollector.measure(candidate) as AppUsageMeasurement.Measured
        assertEquals(listOf(
            MeasuredAppUsage(LocalDate.parse("2026-12-14"), demoApp, RecordingZone("Europe/Bratislava", 60), 250),
            MeasuredAppUsage(LocalDate.parse("2026-12-15"), demoApp, RecordingZone("Europe/Bratislava", 60), 1000),
        ), result.increments)
        val changedAnchor = candidate.copy(startedAtUtc = candidate.startedAtUtc.plusSeconds(86_400))
        val after = AppUsageCollector.measure(changedAnchor) as AppUsageMeasurement.Measured
        assertEquals(1250L, after.increments.sumOf { it.elapsedMs })
        assertEquals(result.increments.map { it.date.plusDays(1) }, after.increments.map { it.date })
    }

    @Test
    fun rejectsUnorderedOutOfWindowAndCrossEpochObservationsWithoutWritingAnything() {
        val base = usageObservation(until = 60_000)
        for (invalid in listOf(
            base.copy(end = UsageMoment(8, 60_000)),
            base.copy(end = UsageMoment(7, -1)),
            base.copy(events = listOf(change(30_000, UsageDeviceState.NoEligibleApp), change(20_000, base.initialState))),
            base.copy(events = listOf(change(65_000, UsageDeviceState.NoEligibleApp))),
            base.copy(events = listOf(UsageObservationEvent.State(UsageMoment(8, 10_000), base.initialState))),
            base.copy(initialState = UsageDeviceState.Visible(demoApp, ProvenAppSurface.FOREGROUND, 1)),
            base.copy(captureId = UUID(0L, 0L)),
        )) {
            assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.INCOMPLETE_COVERAGE),
                AppUsageCollector.measure(invalid))
        }
    }

    @Test
    fun ordinaryFoldIsMeasuredOnTheSameDate() {
        val ordinary = usageObservation(until = 120_000, anchor = "2020-11-01T04:59:00Z",
            zone = ZoneId.of("America/Havana"))
        val measured = AppUsageCollector.measure(ordinary) as AppUsageMeasurement.Measured
        assertEquals(120_000L, measured.increments.single().elapsedMs)
    }

    @Test
    fun fullyCoveredCaptureCanRevisitBothCivilDates() {
        val media = UsageDeviceState.Visible(demoApp, ProvenAppSurface.PICTURE_IN_PICTURE, null, true)
        val capture = usageObservation(until = 3_660_000, anchor = "2009-11-01T02:29:30Z",
            zone = ZoneId.of("America/St_Johns"), state = media)

        val result = AppUsageCollector.measure(capture)
        assertTrue("Expected measured usage but got $result", result is AppUsageMeasurement.Measured)
        val measured = result as AppUsageMeasurement.Measured
        assertEquals(mapOf(
            LocalDate.parse("2009-10-31") to 3_570_000L,
            LocalDate.parse("2009-11-01") to 90_000L,
        ), measured.increments.associate { it.date to it.elapsedMs })
        assertEquals(3_660_000L, measured.increments.sumOf { it.elapsedMs })
    }

    @Test
    fun stateChangeExactlyAtTheRollbackStartsOnTheReturnedDate() {
        val capture = usageObservation(until = 120_000, anchor = "2009-11-01T02:30:00Z",
            zone = ZoneId.of("America/St_Johns")).copy(events = listOf(
                change(60_000, UsageDeviceState.Visible(otherApp, ProvenAppSurface.FOREGROUND, 60_000)),
            ))
        val result = AppUsageCollector.measure(capture)
        assertTrue("Expected measured usage but got $result", result is AppUsageMeasurement.Measured)
        val measured = result as AppUsageMeasurement.Measured
        assertEquals(mapOf(
            (LocalDate.parse("2009-11-01") to demoApp) to 60_000L,
            (LocalDate.parse("2009-10-31") to otherApp) to 60_000L,
        ), measured.increments.associate { (it.date to it.app) to it.elapsedMs })

        val lostAccess = capture.copy(events = listOf(UsageObservationEvent.AccessLost(UsageMoment(7, 60_000))))
        assertEquals(AppUsageMeasurement.Unavailable(UsageUnavailableReason.ACCESS_REVOKED),
            AppUsageCollector.measure(lostAccess))
    }

    @Test
    fun aWholeSkippedDateNeverReceivesInventedUsage() {
        val capture = usageObservation(until = 1_250, anchor = "2011-12-30T09:59:59.750Z",
            zone = ZoneId.of("Pacific/Apia"))
        val measured = AppUsageCollector.measure(capture) as AppUsageMeasurement.Measured
        assertEquals(mapOf(
            LocalDate.parse("2011-12-29") to 250L,
            LocalDate.parse("2011-12-31") to 1_000L,
        ), measured.increments.associate { it.date to it.elapsedMs })
    }

    @Test
    fun packageIdentityRejectsUrlsPathsQueriesAndUnclassifiedPayloads() {
        for (input in listOf("https://sanitized.example/path", "org.example.app?private", "C:\\private",
            "org.example.app/name", "opaque text", "x".repeat(256),
        )) {
            assertThrows(IllegalArgumentException::class.java) { StatisticsAppId(input) }
        }
        assertEquals("android", StatisticsAppId("android").packageName)
        assertEquals("org.example.app", demoApp.packageName)
    }

    private fun change(elapsed: Long, state: UsageDeviceState) =
        UsageObservationEvent.State(UsageMoment(7, elapsed), state)
}

internal val demoApp = StatisticsAppId("org.example.app")
internal val otherApp = StatisticsAppId("org.example.second")
internal fun fixtureId(number: Long): UUID = UUID(0, number)

internal fun usageObservation(
    captureId: UUID = fixtureId(1),
    until: Long = 1_000,
    anchor: String = "2026-12-14T00:00:00Z",
    zone: ZoneId = ZoneOffset.UTC,
    state: UsageDeviceState = UsageDeviceState.Visible(demoApp, ProvenAppSurface.FOREGROUND, 0),
    events: List<UsageObservationEvent> = emptyList(),
) = CapturedAppUsage(
    captureId, UsageMoment(7, 0), UsageMoment(7, until), Instant.parse(anchor), zone,
    UsageAccess.GRANTED, UsageAccess.GRANTED, continuousAccessProven = true, completeCoverageProven = true,
    initialState = state, events = events,
)
