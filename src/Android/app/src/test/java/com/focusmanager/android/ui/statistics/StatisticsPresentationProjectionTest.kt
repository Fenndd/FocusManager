package com.focusmanager.android.ui.statistics

import com.focusmanager.android.statistics.AttemptCategory
import com.focusmanager.android.statistics.BlockedAttemptRecord
import com.focusmanager.android.statistics.RecordingZone
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.SessionRecord
import com.focusmanager.android.statistics.StatisticsCalculator
import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.UsageCategory
import com.focusmanager.android.statistics.UsageRecord
import com.focusmanager.android.statistics.UsageUnavailableReason
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import java.util.concurrent.CancellationException
import kotlin.random.Random
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Test

class StatisticsPresentationProjectionTest {
    @Test
    fun indexedPanelsPreserveZonesRoundingCoverageAndTheFirstAppAttempt() {
        val sunday = LocalDate.parse("2026-03-29")
        val monday = sunday.minusDays(6)
        val before = Instant.parse("2026-03-22T23:59:00Z")
        val after = Instant.parse("2026-03-23T00:01:00Z")
        val retainedEarlierDate = RecordingZone("Fixture/RetiredZone", -240)
        val input = StatisticsData(
            sessions = listOf(
                session("b", before, null),
                session("a", before, null),
                session("previous-day", before, retainedEarlierDate),
                session("recorded-day", after, retainedEarlierDate),
            ),
            attempts = listOf(
                BlockedAttemptRecord("replay", AttemptCategory.APP, "org.fixture.outside", before, retainedEarlierDate),
                BlockedAttemptRecord("replay", AttemptCategory.APP, "org.fixture.replay", after),
                BlockedAttemptRecord("shared", AttemptCategory.WEBSITE, "unsupported.example", after),
                BlockedAttemptRecord("shared", AttemptCategory.APP, "org.fixture.real", after),
                BlockedAttemptRecord("fresh", AttemptCategory.APP, "org.fixture.real", after.plusSeconds(2)),
            ),
            usage = listOf(
                UsageRecord(monday, UsageCategory.APP, "org.fixture.z", Duration.ofMillis(600)),
                UsageRecord(monday.plusDays(1), UsageCategory.APP, "org.fixture.x", Duration.ofMillis(600)),
                UsageRecord(monday, UsageCategory.WEBSITE, "unsupported.example", Duration.ofDays(1)),
            ),
            liveProgressFloor = sunday.plusDays(1),
        )
        val zone = ZoneId.of("Europe/Bratislava")
        val coverage = completeCoverage(sunday.minusDays(13), sunday)
        val query = StatisticsQuery(
            sunday, sunday, zone, StatisticsSpan.WEEK, coverage,
            profileDisplayNames = mapOf("a" to "Alpha", "b" to " ", "previous-day" to "Earlier fixture"),
        )

        val complete = StatisticsPresentation.panels(input, query)
        assertMatchesCalculator(input, query)
        assertEquals(UsageValue.Measured(1), complete.usage.current.total)
        assertEquals(listOf(UsageValue.Measured(0), UsageValue.Measured(0)), complete.usage.current.days.take(2).map { it.value })
        assertEquals(listOf("Alpha", null), complete.sessions.map { it.profileName })
        assertEquals("org.fixture.real", complete.attempts.single().attempt.target)
        assertEquals(2, complete.attempts.single().attempt.count)
        assertEquals(after.plusSeconds(2), complete.attempts.single().attempt.lastAttemptAtUtc)

        val partialCoverage = coverage - monday + (
            monday.plusDays(1) to StatisticsCoverage.Unavailable(UsageUnavailableReason.ACCESS_REVOKED)
        )
        assertMatchesCalculator(input, query.copy(usageCoverage = partialCoverage))
        assertMatchesCalculator(input, query.copy(selectedDate = monday, span = StatisticsSpan.DAY, usageCoverage = partialCoverage))
        assertMatchesCalculator(StatisticsData(), query)
    }

    @Test
    fun indexedPanelsMatchFullCalculatorOnLargeUnorderedRetainedHistory() {
        val (input, oldestWeek, latestWeek) = retainedProjectionFixture()
        assertMatchesCalculator(input, oldestWeek)
        assertMatchesCalculator(input, latestWeek)
        assertMatchesCalculator(input, latestWeek.copy(span = StatisticsSpan.DAY, zone = ZoneOffset.UTC))
    }

    @Test
    fun canceledProjectionStopsEachRetainedSourceBeforeWalkingTheWholeHistory() {
        val (retained, week, _) = retainedProjectionFixture()
        assertScanStopsOnCancellation("usage", retained.usage, week) { StatisticsData(usage = it) }
        assertScanStopsOnCancellation("sessions", retained.sessions, week) { StatisticsData(sessions = it) }
        assertScanStopsOnCancellation("attempts", retained.attempts, week) { StatisticsData(attempts = it) }
    }

    private fun <T> assertScanStopsOnCancellation(
        source: String,
        retained: List<T>,
        query: StatisticsQuery,
        data: (List<T>) -> StatisticsData,
    ) {
        var visited = 0
        val counted = object : AbstractList<T>() {
            override val size get() = retained.size
            override fun get(index: Int): T {
                visited++
                return retained[index]
            }
        }
        val canceled = CancellationException("Synthetic superseded projection")
        val failure = runCatching {
            StatisticsPresentation.panels(data(counted), query) {
                if (visited >= 123) throw canceled
            }
        }.exceptionOrNull()
        assertSame(source, canceled, failure)
        assertTrue("$source continued after cancellation: $visited", visited in 123..(123 + 256))
    }

    private fun assertMatchesCalculator(input: StatisticsData, query: StatisticsQuery) {
        val filtered = input.copy(
            usage = input.usage.filter { it.category == UsageCategory.APP },
            attempts = input.attempts.filter { it.category == AttemptCategory.APP },
        )
        val calc = StatisticsCalculator
        val comparison = when (query.span) {
            StatisticsSpan.DAY -> calc.dayComparison(filtered, query.selectedDate, query.zone)
            StatisticsSpan.WEEK -> calc.weekComparison(filtered, query.selectedDate, query.zone)
        }
        val panels = StatisticsPresentation.panels(input, query)
        for ((period, view) in listOf(comparison.current to panels.usage.current, comparison.previous to panels.usage.previous)) {
            assertEquals(period.startDate, view.startDate)
            assertEquals(period.endDate, view.endDate)
            val dates = generateSequence(period.startDate) { if (it < period.endDate) it.plusDays(1) else null }.toList()
            assertEquals(dates, view.days.map { it.date })
            val missing = linkedSetOf<UsageUnavailableReason>()
            for (bucket in view.days) {
                val coverage = query.usageCoverage[bucket.date]
                if (coverage == StatisticsCoverage.Complete) {
                    assertEquals(calc.day(filtered, bucket.date, query.zone).usage, bucket.appRows)
                    assertEquals(
                        UsageValue.Measured(calc.period(filtered, bucket.date, bucket.date, query.zone).usageSeconds),
                        bucket.value,
                    )
                } else {
                    val reason = (coverage as? StatisticsCoverage.Unavailable)?.reason
                        ?: UsageUnavailableReason.INCOMPLETE_COVERAGE
                    missing += reason
                    assertEquals(emptyList<Any>(), bucket.appRows)
                    assertEquals(UsageValue.Unavailable(setOf(reason)), bucket.value)
                }
            }
            assertEquals(
                if (missing.isEmpty()) UsageValue.Measured(period.usageSeconds) else UsageValue.Unavailable(missing),
                view.total,
            )
        }
        val current = panels.usage.current.days.map { calc.day(filtered, it.date, query.zone) }
        assertEquals(
            current.flatMap { day ->
                day.sessions.map {
                    SessionHistoryRow(
                        day.date,
                        query.profileDisplayNames[it.profileId]?.takeUnless(String::isBlank),
                        it.plannedDurationSeconds,
                        it.actualDurationSeconds,
                        it.outcome,
                    )
                }
            },
            panels.sessions,
        )
        assertEquals(
            current.flatMap { day -> day.blockedAttempts.map { AttemptHistoryRow(day.date, it) } },
            panels.attempts,
        )
        assertEquals(if (input.sessions.isEmpty()) null else calc.progress(filtered, query.progressAsOf, query.zone), panels.progress)
    }
}

private fun session(id: String, start: Instant, zone: RecordingZone?) =
    SessionRecord(id, id, start, start.plusSeconds(901), 901, 1200, SessionOutcome.COMPLETED, zone)

private fun completeCoverage(start: LocalDate, end: LocalDate): Map<LocalDate, StatisticsCoverage> =
    generateSequence(start) { if (it < end) it.plusDays(1) else null }.associateWith { StatisticsCoverage.Complete }

internal fun retainedProjectionFixture(): Triple<StatisticsData, StatisticsQuery, StatisticsQuery> {
    val first = LocalDate.parse("2025-11-01")
    val zone = ZoneId.of("Europe/Bratislava")
    val recorded = listOf(null, ZoneId.of("America/New_York"), ZoneId.of("Asia/Kathmandu"), ZoneId.of("Pacific/Apia"))
    val dates = List(400) { first.plusDays(it.toLong()) }
    val sessions = mutableListOf<SessionRecord>()
    val usage = mutableListOf<UsageRecord>()
    val attempts = mutableListOf<BlockedAttemptRecord>()
    for ((index, day) in dates.withIndex()) {
        val start = day.atStartOfDay(ZoneOffset.UTC).toInstant()
        repeat(5) { number ->
            val instant = start.plusSeconds((number * 349).toLong())
            val stamp = recorded[number % recorded.size]?.let { RecordingZone.at(it, instant) }
            val outcome = SessionOutcome.entries[(index + number) % SessionOutcome.entries.size]
            sessions += session("$index-$number", instant, stamp).copy(profileId = "fixture-$number", outcome = outcome)
        }
        repeat(30) { number ->
            val category = if (number % 10 == 0) UsageCategory.WEBSITE else UsageCategory.APP
            usage += UsageRecord(day, category, "org.fixture.app${number % 19}", Duration.ofMillis(541L * number))
        }
        repeat(32) { number ->
            val category = AttemptCategory.entries[if (number % 6 == 0) (index % 3) + 1 else 0]
            val stamp = recorded[(index + number) % recorded.size]?.let { RecordingZone.at(it, start) }
            attempts += BlockedAttemptRecord(
                "observation-${index / 2}-$number", category, "org.fixture.app${number % 13}", start.plusSeconds(number.toLong()), stamp,
            )
        }
    }
    val data = StatisticsData(
        sessions = sessions.shuffled(Random(100)),
        usage = usage.shuffled(Random(200)),
        attempts = attempts.shuffled(Random(300)),
    )
    val coverage = completeCoverage(first, dates.last())
    val older = StatisticsQuery(
        first.plusDays(30), dates.last(), zone, StatisticsSpan.WEEK, coverage, mapOf("fixture-1" to "Fixture"),
    )
    return Triple(data, older, older.copy(selectedDate = first.plusDays(393)))
}
