package com.focusmanager.android.ui.statistics

import android.app.Application
import com.focusmanager.android.statistics.AttemptCategory
import com.focusmanager.android.statistics.BlockedAttemptRecord
import com.focusmanager.android.statistics.ProfileRestSchedule
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.SessionRecord
import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.UsageCategory
import com.focusmanager.android.statistics.UsageRecord
import com.focusmanager.android.statistics.UsageUnavailableReason
import java.io.File
import java.time.DayOfWeek
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import kotlin.coroutines.CoroutineContext
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.advanceUntilIdle
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@OptIn(ExperimentalCoroutinesApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class StatisticsViewModelTest {
    private val zone = ZoneId.of("Europe/Bratislava")
    private val monday = LocalDate.parse("2026-12-14")

    @Test
    fun fakeReaderPresentsTheCheckedMondayWeekAndPreviousPeriod() = withMain {
        val vector = vector("week-monday-bucketing-and-previous-week")
        val expected = vector.expected.getJSONArray("weekComparisons").getJSONObject(0)
        val query = StatisticsQuery(
            selectedDate = date(expected.getString("anyDay")),
            progressAsOf = monday.plusDays(3),
            zone = vector.zone,
            span = StatisticsSpan.WEEK,
            usageCoverage = covered(monday.minusDays(7), monday.plusDays(6)),
            profileDisplayNames = mapOf("study" to "Study fixture"),
        )
        val model = testViewModel { vector.data }
        model.refresh(query)
        advanceUntilIdle()
        val panels = model.ready()
        val current = panels.usage.current
        val previous = panels.usage.previous
        assertEquals(monday, current.startDate)
        assertEquals(monday.plusDays(6), current.endDate)
        assertEquals(monday.minusDays(7), previous.startDate)
        assertEquals(monday.minusDays(1), previous.endDate)
        assertEquals(UsageValue.Measured(expected.getJSONObject("current").getLong("usageSeconds")), current.total)
        assertEquals(UsageValue.Measured(expected.getJSONObject("previous").getLong("usageSeconds")), previous.total)
        assertEquals(listOf(600L, 0L, 0L, 0L, 0L, 0L, 60L), current.days.map { (it.value as UsageValue.Measured).seconds })
        assertEquals("Study fixture", panels.sessions.single().profileName)
        assertEquals(1_200, panels.sessions.single().actualSeconds)
        assertTrue("Android does not present assumed website observation", panels.attempts.isEmpty())
    }

    @Test
    fun dayComparisonDoesNotExposeWebsiteRowsFromTheCrossPlatformFixture() = withMain {
        val vector = vector("previous-day-comparison")
        val expected = vector.expected.getJSONArray("dayComparisons").getJSONObject(0)
        val selected = date(expected.getString("date"))
        val model = testViewModel { vector.data }
        model.refresh(dayQuery(selected, vector.zone).copy(usageCoverage = covered(selected.minusDays(1), selected)))
        advanceUntilIdle()
        val panes = model.ready()
        val unmeasuredWebsite = vector.data.usage
            .filter { it.date == selected && it.category == UsageCategory.WEBSITE }
            .sumOf { it.elapsed.seconds }
        assertEquals(
            UsageValue.Measured(expected.getJSONObject("current").getLong("usageSeconds") - unmeasuredWebsite),
            panes.usage.current.total,
        )
        assertEquals(
            UsageValue.Measured(expected.getJSONObject("previous").getLong("usageSeconds")),
            panes.usage.previous.total,
        )
        assertTrue(panes.usage.current.days.single().appRows.all { it.category == UsageCategory.APP })
        assertTrue(panes.attempts.isEmpty())
    }

    @Test
    fun sessionHistoryKeepsEveryOutcomeAndTheActualAndNullablePlannedDurations() = withMain {
        val vector = vector("session-outcomes-by-day")
        val expected = vector.expected.getJSONArray("progress").getJSONObject(0)
        val model = testViewModel { vector.data }
        model.refresh(dayQuery(date(expected.getString("asOf")), vector.zone))
        advanceUntilIdle()
        val panels = model.ready()
        val ordered = vector.data.sessions.sortedBy { it.startedAtUtc }
        assertEquals(ordered.map { it.outcome }, panels.sessions.map { it.outcome })
        assertEquals(SessionOutcome.entries.toSet(), panels.sessions.map { it.outcome }.toSet())
        assertEquals(ordered.map { it.plannedDurationSeconds }, panels.sessions.map { it.plannedSeconds })
        assertEquals(ordered.map { it.actualDurationSeconds }, panels.sessions.map { it.actualSeconds })
        assertTrue("Opaque profile IDs are not substituted for names", panels.sessions.all { it.profileName == null })
        assertEquals(expected.getLong("totalFocusedSeconds"), panels.progress?.totalFocusedSeconds)
        assertEquals(expected.getInt("currentStreakDays"), panels.progress?.currentStreakDays)
        assertEquals(expected.getInt("bestStreakDays"), panels.progress?.bestStreakDays)
        assertEquals(StatisticsLabel.INTERRUPTED, SessionOutcome.INTERRUPTED.statisticsLabel())
        assertEquals(StatisticsLabel.EMERGENCY_EXIT, SessionOutcome.EMERGENCY_EXIT.statisticsLabel())
    }

    @Test
    fun oldHistoryRemainsReachableAndMovingTheFilterDoesNotRewriteProgress() = withMain {
        val vector = vector("ninety-one-day-old-session-remains-visible")
        val expected = vector.expected.getJSONArray("progress").getJSONObject(0)
        val older = date(vector.expected.getJSONArray("days").getJSONObject(0).getString("date"))
        val asOf = date(expected.getString("asOf"))
        val query = dayQuery(asOf, vector.zone).copy(progressAsOf = asOf)
        val model = testViewModel { vector.data }
        model.refresh(query)
        advanceUntilIdle()
        val recent = model.ready()
        assertTrue(recent.sessions.isEmpty())
        model.refresh(query.copy(selectedDate = older))
        advanceUntilIdle()
        val historical = model.ready()
        assertEquals(older, historical.sessions.single().completionDate)
        assertEquals(3_600, historical.sessions.single().actualSeconds)
        assertEquals(recent.progress, historical.progress)
        assertEquals(expected.getLong("totalFocusedSeconds"), historical.progress?.totalFocusedSeconds)
        assertEquals(expected.getInt("bestStreakDays"), historical.progress?.bestStreakDays)
        assertEquals(1, vector.data.sessions.size)
    }

    @Test
    fun attemptsKeepEachGenuineAppEventButNotDeliveryRetriesOrUnsupportedCategories() = withMain {
        val vector = vector("blocked-attempts-every-real-attempt-and-retried-delivery")
        val day = vector.expected.getJSONArray("days").getJSONObject(0)
        val target = day.getJSONArray("blockedAttempts").getJSONObject(0).getString("target")
        val genuine = (0 until 10).map { seconds ->
            BlockedAttemptRecord("fixture-$seconds", AttemptCategory.APP, "org.fixture", Instant.parse("2026-12-14T09:00:00Z").plusSeconds(seconds.toLong()))
        }
        val replay = genuine.first().copy(attemptedAtUtc = genuine.first().attemptedAtUtc.plusSeconds(5))
        val data = vector.data.copy(attempts = vector.data.attempts + genuine + replay)
        val model = testViewModel { data }
        val date = date(day.getString("date"))
        model.refresh(dayQuery(date, vector.zone))
        advanceUntilIdle()
        val attempts = model.ready().attempts
        assertTrue(attempts.all { it.date == date && it.attempt.category == AttemptCategory.APP })
        assertEquals(day.getJSONArray("blockedAttempts").getJSONObject(0).getInt("count"), attempts.single { it.attempt.target == target }.attempt.count)
        assertEquals(10, attempts.single { it.attempt.target == "org.fixture" }.attempt.count)
    }

    @Test
    fun restDayFixturePreservesCurrentAndBestStreakWithoutGivingAnExtraDay() = withMain {
        val vector = vector("rest-day-preserves-streak-without-credit")
        val expected = vector.expected.getJSONArray("progress").getJSONObject(0)
        val asOf = date(expected.getString("asOf"))
        // This read-only fixture supplies the per-profile snapshot, not inferred or written rest days.
        val supplied = vector.data.copy(
            restHistory = listOf(ProfileRestSchedule("study", monday, setOf(DayOfWeek.TUESDAY))),
        )
        val model = testViewModel { supplied }
        model.refresh(dayQuery(asOf, vector.zone))
        advanceUntilIdle()
        val progress = checkNotNull(model.ready().progress)
        assertEquals(expected.getInt("currentStreakDays"), progress.currentStreakDays)
        assertEquals(expected.getInt("bestStreakDays"), progress.bestStreakDays)
    }

    @Test
    fun overlapFixtureDoesNotSumOverlappingHistoryRowsIntoFocusTotal() = withMain {
        val vector = vector("overlapping-profiles-count-focus-once")
        val expected = vector.expected.getJSONArray("progress").getJSONObject(0)
        val model = testViewModel { vector.data }
        model.refresh(dayQuery(date(expected.getString("asOf")), vector.zone))
        advanceUntilIdle()
        val panels = model.ready()
        assertEquals(14_400, panels.sessions.sumOf(SessionHistoryRow::actualSeconds))
        assertEquals(expected.getLong("totalFocusedSeconds"), panels.progress?.totalFocusedSeconds)
    }

    @Test
    fun usageAccessLossIsNotZeroAndDoesNotMaskOtherViews() = withMain {
        val vector = vector("day-device-date-and-usage")
        val model = testViewModel { vector.data }
        for (reason in UsageUnavailableReason.entries) {
            model.refresh(
                dayQuery(monday, vector.zone).copy(
                    usageCoverage = mapOf(monday to StatisticsCoverage.Unavailable(reason)),
                ),
            )
            advanceUntilIdle()
            val panels = model.ready()
            assertEquals(UsageValue.Unavailable(setOf(reason)), panels.usage.current.total)
            assertTrue(panels.usage.current.days.single().appRows.isEmpty())
            assertEquals(1, panels.sessions.size)
            assertEquals(3_600L, panels.progress?.totalFocusedSeconds)
        }
        assertEquals(StatisticsLabel.USAGE_ACCESS_DENIED, UsageUnavailableReason.ACCESS_DENIED.statisticsLabel())
        assertEquals(StatisticsLabel.USAGE_ACCESS_REVOKED, UsageUnavailableReason.ACCESS_REVOKED.statisticsLabel())
    }

    @Test
    fun emptyMeasurementIsDistinctFromMissingProofAndReaderFailure() = withMain {
        var fail = false
        var reads = 0
        val model = testViewModel {
            reads++
            if (fail) error("synthetic private failure")
            StatisticsData()
        }
        assertEquals(StatisticsViewState.Idle, model.state.value)
        assertEquals(0, reads)
        model.refresh(dayQuery(monday))
        advanceUntilIdle()
        assertEquals(
            UsageValue.Unavailable(setOf(UsageUnavailableReason.INCOMPLETE_COVERAGE)),
            model.ready().usage.current.total,
        )
        model.refresh(dayQuery(monday).copy(usageCoverage = covered(monday.minusDays(1), monday)))
        advanceUntilIdle()
        val empty = model.ready()
        assertEquals(UsageValue.Measured(0), empty.usage.current.total)
        assertEquals(UsageValue.Measured(0), empty.usage.previous.total)
        assertTrue(empty.sessions.isEmpty())
        assertTrue(empty.attempts.isEmpty())
        assertNull(empty.progress)
        fail = true
        model.refresh(dayQuery(monday))
        advanceUntilIdle()
        assertEquals(StatisticsViewState.ReadUnavailable, model.state.value)
    }

    @Test
    fun incompleteWeekKeepsProvenDaysButDoesNotOfferAPartialTotalAsAComparison() = withMain {
        val missing = monday.plusDays(1)
        val known = covered(monday.minusDays(7), monday.plusDays(6)) - missing
        val model = testViewModel { StatisticsData(usage = listOf(UsageRecord(monday, UsageCategory.APP, "org.fixture", Duration.ofSeconds(30)))) }
        model.refresh(dayQuery(monday).copy(span = StatisticsSpan.WEEK, usageCoverage = known))
        advanceUntilIdle()
        val comparison = model.ready().usage
        assertEquals(UsageValue.Measured(30), comparison.current.days.first().value)
        assertEquals(
            UsageValue.Unavailable(setOf(UsageUnavailableReason.INCOMPLETE_COVERAGE)),
            comparison.current.total,
        )
        assertEquals(UsageValue.Measured(0), comparison.previous.total)
    }

    @Test
    fun periodPrecisionIsRoundedOnceByTheCalculatorNotByAddingChartBars() = withMain {
        val micros = Duration.ofMillis(600)
        val model = testViewModel {
            StatisticsData(usage = listOf(
                UsageRecord(monday, UsageCategory.APP, "org.one", micros),
                UsageRecord(monday.plusDays(1), UsageCategory.APP, "org.two", micros),
            ))
        }
        model.refresh(dayQuery(monday).copy(
            span = StatisticsSpan.WEEK,
            usageCoverage = covered(monday.minusDays(7), monday.plusDays(6)),
        ))
        advanceUntilIdle()
        val current = model.ready().usage.current
        assertTrue(current.days.all { it.value == UsageValue.Measured(0) })
        assertEquals(UsageValue.Measured(1), current.total)
    }

    @Test
    fun aSupersededReadDoesNotReplaceTheLatestFilteredView() = withMain {
        val oldRead = CompletableDeferred<StatisticsData>()
        var first = true
        val model = testViewModel {
            if (first) {
                first = false
                oldRead.await()
            } else {
                StatisticsData()
            }
        }
        model.refresh(dayQuery(monday))
        runCurrent()
        model.refresh(dayQuery(monday.plusDays(1)))
        advanceUntilIdle()
        oldRead.complete(StatisticsData())
        advanceUntilIdle()
        assertEquals(monday.plusDays(1), model.ready().usage.current.startDate)
    }

    @Test
    fun delayedReadProjectsOffTheUiDispatcherWithFrozenQueryEvidence() = withMain {
        val deferred = CompletableDeferred<StatisticsData>()
        val projection = QueuedProjection()
        var readStarted = false
        val model = StatisticsViewModel(
            reader = {
                readStarted = true
                deferred.await()
            },
            projectionDispatcher = projection,
        )
        val coverage = mutableMapOf<LocalDate, StatisticsCoverage>(monday to StatisticsCoverage.Complete)
        val names = mutableMapOf("study" to "Original profile")

        model.refresh(dayQuery(monday).copy(usageCoverage = coverage, profileDisplayNames = names))
        runCurrent()
        assertTrue(readStarted)
        assertTrue(projection.work.isEmpty())

        coverage[monday] = StatisticsCoverage.Unavailable(UsageUnavailableReason.ACCESS_REVOKED)
        names["study"] = "Changed profile"
        deferred.complete(vector("day-device-date-and-usage").data)
        runCurrent()
        assertEquals(StatisticsViewState.Loading, model.state.value)
        assertEquals(1, projection.work.size)

        projection.work.removeFirst().run()
        runCurrent()
        val panels = model.ready()
        assertEquals(UsageValue.Measured(5_400), panels.usage.current.total)
        assertEquals("Original profile", panels.sessions.single().profileName)
    }

    @Test
    fun aSupersededQueuedProjectionDoesNotReplaceTheLatestFilteredView() = withMain {
        val projection = QueuedProjection()
        val model = StatisticsViewModel(reader = { StatisticsData() }, projectionDispatcher = projection)
        val next = monday.plusDays(1)

        model.refresh(dayQuery(monday))
        runCurrent()
        assertEquals(1, projection.work.size)
        model.refresh(dayQuery(next))
        runCurrent()
        assertEquals(2, projection.work.size)

        projection.work.removeFirst().run()
        runCurrent()
        assertEquals(StatisticsViewState.Loading, model.state.value)
        projection.work.removeFirst().run()
        runCurrent()
        assertEquals(next, model.ready().usage.current.startDate)
    }

    @Test
    fun aRunningSupersededProjectionStopsScanningWithoutPublishingAnError() = withMain {
        val projection = QueuedProjection()
        val next = monday.plusDays(1)
        var visited = 0
        var first = true
        lateinit var model: StatisticsViewModel
        val staleRows = object : AbstractList<UsageRecord>() {
            override val size = 4_096
            override fun get(index: Int): UsageRecord {
                visited++
                if (visited == 123) model.refresh(dayQuery(next))
                return UsageRecord(monday, UsageCategory.APP, "org.fixture", Duration.ofSeconds(1))
            }
        }
        model = StatisticsViewModel(
            reader = {
                if (first) {
                    first = false
                    StatisticsData(usage = staleRows)
                } else {
                    StatisticsData()
                }
            },
            projectionDispatcher = projection,
        )
        model.refresh(dayQuery(monday))
        runCurrent()
        projection.work.removeFirst().run()
        runCurrent()
        assertTrue("The canceled worker walked $visited rows", visited in 123..(123 + 256))
        assertEquals(StatisticsViewState.Loading, model.state.value)
        projection.work.removeFirst().run()
        runCurrent()
        assertEquals(next, model.ready().usage.current.startDate)
    }

    private class QueuedProjection : CoroutineDispatcher() {
        val work = ArrayDeque<Runnable>()

        override fun dispatch(context: CoroutineContext, block: Runnable) {
            work.addLast(block)
        }
    }

    private fun TestScope.testViewModel(reader: StatisticsReader): StatisticsViewModel =
        StatisticsViewModel(reader, StandardTestDispatcher(testScheduler))

    private fun dayQuery(date: LocalDate, queryZone: ZoneId = zone) =
        StatisticsQuery(date, date, queryZone, StatisticsSpan.DAY)

    private fun covered(from: LocalDate, to: LocalDate): Map<LocalDate, StatisticsCoverage> =
        generateSequence(from) { if (it == to) null else it.plusDays(1) }.associateWith { StatisticsCoverage.Complete }

    private fun date(value: String): LocalDate = LocalDate.parse(value)

    private fun StatisticsViewModel.ready(): StatisticsPanels =
        (state.value as StatisticsViewState.Ready).panels

    private fun withMain(block: suspend TestScope.() -> Unit) = runTest {
        Dispatchers.setMain(StandardTestDispatcher(testScheduler))
        try {
            block()
        } finally {
            Dispatchers.resetMain()
        }
    }

    private data class Vector(val zone: ZoneId, val data: StatisticsData, val expected: JSONObject)

    private fun vector(id: String): Vector {
        val dir = checkNotNull(System.getProperty("focusmanager.testVectorsDir"))
        val cases = JSONObject(File(dir, "statistics-aggregation.json").readText()).getJSONArray("cases")
        val found = (0 until cases.length()).map(cases::getJSONObject).single { it.getString("id") == id }
        val input = found.getJSONObject("input")
        val data = StatisticsData(
            sessions = input.rows("sessions").map { row ->
                SessionRecord(
                    row.getString("sessionId"), row.getString("profileId"),
                    Instant.parse(row.getString("startedAtUtc")), Instant.parse(row.getString("endedAtUtc")),
                    row.getInt("actualDurationSeconds"),
                    if (row.isNull("plannedDurationSeconds")) null else row.getInt("plannedDurationSeconds"),
                    when (val outcome = row.getString("outcome")) {
                        "completed" -> SessionOutcome.COMPLETED
                        "endedEarly" -> SessionOutcome.ENDED_EARLY
                        "emergencyExit" -> SessionOutcome.EMERGENCY_EXIT
                        "interrupted" -> SessionOutcome.INTERRUPTED
                        else -> error("Unknown vector outcome $outcome")
                    },
                )
            },
            usage = input.rows("usage").map { row ->
                UsageRecord(
                    date(row.getString("date")), UsageCategory.valueOf(row.getString("category").uppercase()),
                    row.getString("target"), Duration.ofSeconds(row.getLong("durationSeconds")),
                )
            },
            attempts = input.rows("attempts").map { row ->
                BlockedAttemptRecord(
                    row.getString("eventId"), AttemptCategory.valueOf(row.getString("category").uppercase()),
                    row.getString("target"), Instant.parse(row.getString("attemptedAtUtc")),
                )
            },
        )
        return Vector(ZoneId.of(found.getString("zone")), data, found.getJSONObject("expect"))
    }

    private fun JSONObject.rows(key: String): List<JSONObject> = optJSONArray(key)?.let { arr ->
        (0 until arr.length()).map(arr::getJSONObject)
    }.orEmpty()
}
