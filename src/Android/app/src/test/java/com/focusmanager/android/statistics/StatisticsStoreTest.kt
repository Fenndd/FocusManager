package com.focusmanager.android.statistics

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.useDatabase
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class StatisticsStoreTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val day = LocalDate.parse("2026-09-14")
    private val started = Instant.parse("2026-09-14T15:00:00Z")
    private val recordZone = ZoneId.of("Europe/Bratislava")
    private val readZone = ZoneId.of("America/New_York")

    @Test
    fun restartRetainsA91DayOldSessionUsageAndDistinctAttemptsWithRecordingProvenance() = runTest {
        val name = "statistics-synthetic-reopen-test.db"
        context.deleteDatabase(name)
        try {
            val before = FocusManagerDatabase.create(context, name).useDatabase { db ->
                val store = StatisticsStore(db)
                store.recordSession(fixtureId(11), fixtureId(15), started, started.minusSeconds(300),
                    900, null, SessionOutcome.COMPLETED, recordZone)
                store.recordSession(fixtureId(12), fixtureId(15), started.plusSeconds(1800), started.plusSeconds(1860),
                    60, 120, SessionOutcome.EMERGENCY_EXIT, recordZone)
                store.recordSession(fixtureId(13), fixtureId(15), started.plusSeconds(2400), started.plusSeconds(2460),
                    60, 120, SessionOutcome.ENDED_EARLY, recordZone)
                store.recordSession(fixtureId(14), fixtureId(15), started.plusSeconds(3000), started.plusSeconds(3060),
                    60, null, SessionOutcome.INTERRUPTED, recordZone)
                assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), usageObservation(
                    anchor = "2026-09-14T21:59:59Z", zone = recordZone, until = 1500,
                )))
                repeat(10) { withinSecond ->
                    assertTrue(store.recordAppAttempt(fixtureId(20L + withinSecond), demoApp,
                        started.plusMillis(withinSecond.toLong()), recordZone))
                }
                assertFalse(store.recordAppAttempt(fixtureId(20), otherApp, started.plusSeconds(3600), ZoneOffset.UTC))
                store.snapshot()
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val store = StatisticsStore(db)
                assertEquals(AppUsageWrite.AlreadyRecorded, store.recordUsage(store.beginUsageCapture(), usageObservation(
                    anchor = "2026-09-14T21:59:59Z", zone = recordZone, until = 1500,
                )))
                val after = store.snapshot()
                assertEquals(before, after)
                assertEquals(4, after.sessions.size)
                assertNull(after.sessions.single { it.outcome == SessionOutcome.COMPLETED }.plannedDurationSeconds)
                assertEquals(120, after.sessions.single { it.outcome == SessionOutcome.EMERGENCY_EXIT }.plannedDurationSeconds)
                assertEquals(RecordingZone("Europe/Bratislava", 120), after.sessions.first().zone)
                val stats = StatisticsCalculator.day(after, day, readZone)
                assertEquals(1080L, stats.focusedSeconds)
                assertEquals(1, stats.completedSessionCount)
                assertEquals(1, stats.endedEarlySessionCount)
                assertEquals(1, stats.emergencyExitSessionCount)
                assertEquals(1, stats.interruptedSessionCount)
                assertEquals(10, stats.blockedAttempts.single().count)
                assertEquals(demoApp.packageName, stats.blockedAttempts.single().target)
                assertEquals(1L, stats.usage.single().durationSeconds)
                val progress = StatisticsCalculator.progress(after, day.plusDays(91), readZone)
                assertEquals(1080L, progress.totalFocusedSeconds)
                assertEquals(0, progress.currentStreakDays)
                assertEquals(1, progress.bestStreakDays)
                val completion = after.sessions.single { it.outcome == SessionOutcome.COMPLETED }
                assertEquals(started.minusSeconds(300), completion.endedAtUtc)
                assertEquals(day, StatisticsCalculator.completionDate(completion, readZone))
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun sameSessionRecoveryUpdatesOutcomeButDoesNotRebucketAfterTravelOrProfileRemoval() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            val id = fixtureId(38)
            val profile = fixtureId(15)
            val start = Instant.parse("2026-09-14T22:05:00Z")
            db.openHelper.writableDatabase.execSQL(
                "INSERT INTO profiles VALUES (?,1,'Synthetic','allowlist',0,'normal',1,2,1)", arrayOf(profile.toString()),
            )
            store.recordSession(id, profile, start, start.plusSeconds(600), 600, null,
                SessionOutcome.INTERRUPTED, recordZone)
            store.recordSession(id, profile, start, start.plusSeconds(900), 900, null,
                SessionOutcome.COMPLETED, readZone)
            db.openHelper.writableDatabase.execSQL("DELETE FROM profiles WHERE profile_id = ?", arrayOf(profile.toString()))
            val data = store.snapshot()
            assertEquals(RecordingZone("Europe/Bratislava", 120), data.sessions.single().zone)
            assertEquals(SessionOutcome.COMPLETED, data.sessions.single().outcome)
            assertEquals(day.plusDays(1), StatisticsCalculator.completionDate(data.sessions.single(), readZone))
            assertEquals(900L, StatisticsCalculator.day(data, day.plusDays(1), readZone).focusedSeconds)
            assertEquals(0L, StatisticsCalculator.day(data, day, readZone).focusedSeconds)
        }
    }

    @Test
    fun conflictingSameIdCannotReplaceOriginalDstReferenceOrProfile() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            val id = fixtureId(38)
            val profile = fixtureId(15)
            val beforeGap = Instant.parse("2026-03-29T00:30:00Z")
            val afterGap = Instant.parse("2026-03-29T01:30:00Z")
            val completion = Instant.parse("2026-03-29T22:30:00Z")
            assertEquals(SessionHistoryWrite.APPLIED, store.recordSession(id, profile, beforeGap, completion, 79_200,
                null, SessionOutcome.COMPLETED, recordZone))
            val first = store.snapshot()
            // The proposed correction ends at the same instant, but would make the +01:00 stamp
            // disagree with the actual +02:00 zone offset and move the completion to the prior date.
            assertEquals(SessionHistoryWrite.IDENTITY_CONFLICT,
                store.recordSession(id, profile, afterGap, completion, 75_600, null, SessionOutcome.INTERRUPTED, readZone))
            assertEquals(SessionHistoryWrite.IDENTITY_CONFLICT,
                store.recordSession(id, fixtureId(99), beforeGap, completion, 79_200, null, SessionOutcome.COMPLETED, recordZone))
            val after = store.snapshot()
            assertEquals(first, after)
            assertEquals(RecordingZone("Europe/Bratislava", 60), after.sessions.single().zone)
            assertEquals(LocalDate.parse("2026-03-30"), StatisticsCalculator.completionDate(after.sessions.single(), readZone))
        }
    }

    @Test
    fun unknownEmptyAndRevokedBatchesDoNotCreateRowsOrReceipts() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            val observation = usageObservation()
            assertEquals(AppUsageWrite.Unavailable(UsageUnavailableReason.ACCESS_UNKNOWN),
                store.recordUsage(store.beginUsageCapture(), observation.copy(accessAtEnd = UsageAccess.UNKNOWN)))
            assertEquals(AppUsageWrite.Unavailable(UsageUnavailableReason.ACCESS_REVOKED),
                store.recordUsage(store.beginUsageCapture(), observation.copy(events = listOf(UsageObservationEvent.AccessLost(UsageMoment(7, 500))))))
            assertEquals(AppUsageWrite.CoveredEmpty,
                store.recordUsage(store.beginUsageCapture(), usageObservation(captureId = fixtureId(2), state = UsageDeviceState.NoEligibleApp)))
            assertEquals(StatisticsData(), store.snapshot())
            db.openHelper.readableDatabase.query("SELECT COUNT(*) FROM statistics_usage_receipts").use {
                assertTrue(it.moveToFirst())
                assertEquals(0, it.getInt(0))
            }
            assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), observation))
            assertEquals(AppUsageWrite.AlreadyRecorded, store.recordUsage(store.beginUsageCapture(), observation.copy(
                initialState = UsageDeviceState.NoEligibleApp,
            )))
            val mutatedPositive = observation.copy(initialState =
                UsageDeviceState.Visible(otherApp, ProvenAppSurface.FOREGROUND, 0))
            assertEquals(AppUsageWrite.AlreadyRecorded, store.recordUsage(store.beginUsageCapture(), mutatedPositive))
            assertEquals(demoApp.packageName, store.snapshot().usage.single().target)
        }
    }

    @Test
    fun subsecondUsageAcrossDistinctCapturesAndZoneStampsIsNotDiscarded() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), usageObservation(
                fixtureId(1), 700, "2026-12-14T00:00:00Z", ZoneOffset.UTC,
            )))
            assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), usageObservation(
                fixtureId(2), 600, "2026-12-14T00:01:00Z", ZoneId.of("Europe/Bratislava"),
            )))
            val data = store.snapshot()
            assertEquals(listOf(600L, 700L), data.usage.map { it.elapsed.toMillis() }.sorted())
            val date = LocalDate.parse("2026-12-14")
            assertEquals(1L, StatisticsCalculator.day(data, date, readZone).usage.single().durationSeconds)
            assertEquals(1L, StatisticsCalculator.period(data, date, date, readZone).usageSeconds)
            assertEquals(setOf("Z", "Europe/Bratislava"), data.usage.map { it.zone?.id }.toSet())
        }
    }

    @Test
    fun aFailedSecondIncrementRollsBackTheFirstAndTheBatchReceipt() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = StatisticsStore(db)
            val day = "2026-12-15"
            db.statisticsDao().putUsage(StatisticsAppUsageRow(day, demoApp.packageName, "Z", 0, Long.MAX_VALUE))
            val batch = usageObservation(until = 2000, anchor = "2026-12-14T23:59:59Z")
            try {
                store.recordUsage(store.beginUsageCapture(), batch)
                fail("Overflow must abort the transaction")
            } catch (_: ArithmeticException) {
                // Deliberately malformed synthetic aggregate; neither first day nor receipt may commit.
            }
            assertEquals(day, store.snapshot().usage.single().date.toString())
            db.statisticsDao().clearUsage()
            assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), batch))
            assertEquals(AppUsageWrite.AlreadyRecorded, store.recordUsage(store.beginUsageCapture(), batch))
            assertEquals(listOf(1000L, 1000L), store.snapshot().usage.map { it.elapsed.toMillis() })
        }
    }

    @Test
    fun aDifferentStoreClearsStoredUsageAndRejectsLateCapturesWithoutLeavingReceipts() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val recording = StatisticsStore(db)
            val clearing = StatisticsStore(db)
            val storedLease = recording.beginUsageCapture()
            val stored = usageObservation(captureId = fixtureId(21))
            assertEquals(AppUsageWrite.Applied, recording.recordUsage(storedLease, stored))
            assertEquals(AppUsageWrite.AlreadyRecorded, recording.recordUsage(storedLease, stored))

            val entered = CompletableDeferred<Unit>()
            val deliver = CompletableDeferred<Unit>()
            val delayed = async {
                val lease = recording.beginUsageCapture()
                val observed = usageObservation(captureId = fixtureId(22))
                entered.complete(Unit)
                deliver.await()
                recording.recordUsage(lease, observed)
            }
            entered.await()
            clearing.clearAllLocalStatistics()
            deliver.complete(Unit)

            assertEquals(AppUsageWrite.StaleCapture, delayed.await())
            assertEquals(AppUsageWrite.StaleCapture, recording.recordUsage(storedLease, stored))
            assertEquals(AppUsageWrite.StaleCapture, recording.recordUsage(storedLease, stored.copy(
                initialState = UsageDeviceState.NoEligibleApp,
            )))
            assertEquals(StatisticsData(), clearing.snapshot())
            assertFalse(db.statisticsDao().hasUsageReceipt(fixtureId(21).toString()))
            assertFalse(db.statisticsDao().hasUsageReceipt(fixtureId(22).toString()))

            val fresh = clearing.beginUsageCapture()
            assertEquals(AppUsageWrite.CoveredEmpty, recording.recordUsage(fresh, usageObservation(
                captureId = fixtureId(23), state = UsageDeviceState.NoEligibleApp,
            )))
            val newUsage = usageObservation(captureId = fixtureId(24), until = 2000)
            assertEquals(AppUsageWrite.Applied, recording.recordUsage(fresh, newUsage))
            assertEquals(AppUsageWrite.AlreadyRecorded, recording.recordUsage(fresh, newUsage))
            assertEquals(2000L, clearing.snapshot().usage.single().elapsed.toMillis())
        }
    }

    @Test
    fun aCaptureLeaseFromAnotherDatabaseCannotWriteToThisStore() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { origin ->
            val foreign = StatisticsStore(origin).beginUsageCapture()
            FocusManagerDatabase.createInMemory(context).useDatabase { target ->
                val store = StatisticsStore(target)
                val observation = usageObservation(captureId = fixtureId(27))
                assertEquals(AppUsageWrite.StaleCapture, store.recordUsage(foreign, observation))
                assertEquals(StatisticsData(), store.snapshot())
                assertFalse(target.statisticsDao().hasUsageReceipt(fixtureId(27).toString()))
                assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), observation))
            }
        }
    }

    @Test
    fun explicitAllStatisticsClearRemovesOnlyStatsAndReceipts() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            db.openHelper.writableDatabase.execSQL("INSERT INTO session_state VALUES (1, 1, 123)")
            db.openHelper.writableDatabase.execSQL("INSERT INTO profile_boot_claim VALUES (1, 41)")
            val store = StatisticsStore(db)
            store.recordSession(fixtureId(11), fixtureId(15), started, started.plusSeconds(600),
                600, 900, SessionOutcome.INTERRUPTED, recordZone)
            assertTrue(store.recordAppAttempt(fixtureId(2), demoApp, started, recordZone))
            assertEquals(AppUsageWrite.Applied, store.recordUsage(store.beginUsageCapture(), usageObservation()))
            store.clearAllLocalStatistics()
            assertEquals(StatisticsData(), store.snapshot())
            db.openHelper.readableDatabase.query("SELECT COUNT(*) FROM statistics_usage_receipts").use {
                assertTrue(it.moveToFirst())
                assertEquals(0, it.getInt(0))
            }
            assertEquals(123L, db.sessionStateDao().getSessionState()?.updatedAtEpochMs)
            assertEquals(41, db.profileDao().claimedBootCount())
        }
    }
}
