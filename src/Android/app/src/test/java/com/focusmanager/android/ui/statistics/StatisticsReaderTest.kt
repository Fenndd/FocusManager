package com.focusmanager.android.ui.statistics

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.statistics.RecordingZone
import com.focusmanager.android.statistics.SessionHistoryWrite
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.StatisticsAppId
import com.focusmanager.android.statistics.StatisticsAppUsageRow
import com.focusmanager.android.statistics.StatisticsSessionRow
import com.focusmanager.android.statistics.StatisticsStore
import com.focusmanager.android.statistics.UsageUnavailableReason
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@OptIn(ExperimentalCoroutinesApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class StatisticsReaderTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val day = LocalDate.parse("2026-09-15")
    private val capturedZone = ZoneId.of("Europe/Bratislava")
    private val viewZone = ZoneId.of("America/Los_Angeles")
    private val started = Instant.parse("2026-09-14T22:05:00Z")
    private val app = "org.fixture.reader"
    private val profile = UUID(0L, 15L)

    @Test
    fun t107SnapshotFeedsTheModelWithoutRewritingRecordedHistoryAcrossTimeZones() = withSyntheticMain {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            val actualSeconds = 900
            val recordedEnd = started.minusSeconds(30) // Wall-clock end is not elapsed evidence.
            assertEquals(
                SessionHistoryWrite.APPLIED,
                store.recordSession(UUID(0L, 1L), profile, started, recordedEnd,
                    actualSeconds, null, SessionOutcome.COMPLETED, capturedZone),
            )
            assertTrue(store.recordAppAttempt(UUID(0L, 2L), StatisticsAppId(app), started.plusSeconds(5), capturedZone))
            val seed = store.snapshot()
            val reader = store.asStatisticsReader()
            assertEquals(seed, reader.snapshot())
            assertEquals(RecordingZone("Europe/Bratislava", 120), reader.snapshot().sessions.single().zone)
            assertEquals(recordedEnd, reader.snapshot().sessions.single().endedAtUtc)

            val model = StatisticsViewModel(reader, StandardTestDispatcher(testScheduler))
            val query = query().copy(
                progressAsOf = day.plusDays(91),
                profileDisplayNames = mapOf(profile.toString() to "Synthetic profile"),
            )
            val panes = model.readyAfter(query)
            val session = panes.sessions.single()
            assertEquals(day, session.completionDate)
            assertEquals("Synthetic profile", session.profileName)
            assertNull(session.plannedSeconds)
            assertEquals(actualSeconds, session.actualSeconds)
            assertEquals(SessionOutcome.COMPLETED, session.outcome)
            assertEquals(day, panes.attempts.single().date)
            assertEquals(app, panes.attempts.single().attempt.target)
            assertEquals(1, panes.attempts.single().attempt.count)
            assertEquals(actualSeconds.toLong(), panes.progress?.totalFocusedSeconds)
            assertEquals(0, panes.progress?.currentStreakDays)
            assertEquals(1, panes.progress?.bestStreakDays)
            assertTrue(model.readyAfter(query.copy(selectedDate = day.plusDays(91))).sessions.isEmpty())
            assertEquals(seed, store.snapshot())
        }
    }

    @Test
    fun storedAppRowsAndEmptyDatesRequireIndependentCoverageForBothPeriods() = withSyntheticMain {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            db.statisticsDao().putUsage(StatisticsAppUsageRow(day.toString(), app, capturedZone.id, 120, 61_250L))
            val store = StatisticsStore(db)
            val reader = store.asStatisticsReader()
            val model = StatisticsViewModel(reader, StandardTestDispatcher(testScheduler))
            val seed = reader.snapshot()
            assertEquals(1, seed.usage.size)
            val noEvidence = model.readyAfter(query()).usage
            assertEquals(UsageValue.Unavailable(setOf(UsageUnavailableReason.INCOMPLETE_COVERAGE)), noEvidence.current.total)
            assertEquals(noEvidence.current.total, noEvidence.previous.total)
            assertTrue(noEvidence.current.days.single().appRows.isEmpty())

            val prior = day.minusDays(1)
            for (reason in UsageUnavailableReason.entries) {
                val coverage = mapOf(prior to StatisticsCoverage.Complete, day to StatisticsCoverage.Unavailable(reason))
                val mixed = model.readyAfter(query().copy(usageCoverage = coverage)).usage
                assertEquals(UsageValue.Unavailable(setOf(reason)), mixed.current.total)
                assertTrue(mixed.current.days.single().appRows.isEmpty())
                assertEquals(UsageValue.Measured(0), mixed.previous.total)
            }

            val covered = mapOf(day to StatisticsCoverage.Complete)
            val measured = model.readyAfter(query().copy(usageCoverage = covered)).usage
            assertEquals(UsageValue.Measured(61), measured.current.total)
            assertEquals(app, measured.current.days.single().appRows.single().target)
            assertEquals(noEvidence.previous.total, measured.previous.total)
            assertEquals(seed, store.snapshot())
        }
    }

    @Test
    fun malformedStoredSnapshotBecomesGenericUnavailableAndIsNotRepairedOrTreatedAsEmpty() = withSyntheticMain {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val malformed = StatisticsSessionRow(
                UUID(0L, 9L).toString(), profile.toString(), started.toString(), started.plusSeconds(5).toString(),
                5, null, "INVALID_SYNTHETIC_OUTCOME", capturedZone.id, 120,
            )
            db.statisticsDao().insertSession(malformed)
            val reader = StatisticsStore(db).asStatisticsReader()
            val model = StatisticsViewModel(reader, StandardTestDispatcher(testScheduler))
            val suppliedCoverage = mapOf(day to StatisticsCoverage.Complete)
            model.refresh(query().copy(usageCoverage = suppliedCoverage))
            assertEquals(StatisticsViewState.ReadUnavailable, model.awaitRead())
            assertEquals(malformed, db.statisticsDao().sessions().single())
        }
    }

    private fun query() = StatisticsQuery(day, day, viewZone, StatisticsSpan.DAY)

    private suspend fun StatisticsViewModel.awaitRead() = state.first { it != StatisticsViewState.Loading }

    private suspend fun StatisticsViewModel.readyAfter(query: StatisticsQuery): StatisticsPanels {
        refresh(query)
        return (awaitRead() as StatisticsViewState.Ready).panels
    }

    private fun withSyntheticMain(block: suspend TestScope.() -> Unit) = runTest {
        Dispatchers.setMain(StandardTestDispatcher(testScheduler))
        try {
            block()
        } finally {
            Dispatchers.resetMain()
        }
    }
}
