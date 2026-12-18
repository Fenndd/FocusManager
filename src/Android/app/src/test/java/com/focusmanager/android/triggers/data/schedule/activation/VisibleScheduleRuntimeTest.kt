package com.focusmanager.android.triggers.data.schedule.activation

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.FakeInstalledApps
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.CoalescedElapsedWake
import com.focusmanager.android.triggers.core.ElapsedWakePort
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek.MONDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneOffset
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class VisibleScheduleRuntimeTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val start = Instant.parse("2026-03-16T09:00:00Z")
    private val window = ScheduleWindow("morning", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0))
    private fun time(boot: String, elapsed: Long) =
        ProtectedTimeReading(elapsed, boot, WallClockReading(start.plusSeconds(60)))

    @Test
    fun onlyAuthorizedVisibleEntryGrantsScheduleAndOldBootIsManageableButNotEnforced() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val ordinaryId = (repo.create(ProfileSettings("Ordinary")) as ProfileWrite.Applied).profileId
            val scheduledId = (repo.create(ProfileSettings("Schedule")) as ProfileWrite.Applied).profileId
            assertEquals(ProfileWrite.Applied(scheduledId), repo.replaceNormalSchedule(scheduledId, 1, listOf(window)))
            val ordinary = (repo.startNormalProfiles(listOf(ordinaryId)) as ProfileSessionStart.Applied).started.single()
            val runtime = VisibleScheduleRuntime(repo, { time("boot", 5_000) }, { ZoneOffset.UTC })
            assertTrue(runtime.current().owned.isEmpty())
            runtime.refreshFromVisibleEntry(1) { false }
            assertTrue(runtime.current().owned.isEmpty())

            runtime.refreshFromVisibleEntry(1) { true }
            val mixed = runtime.current()
            assertEquals(setOf(ordinaryId, scheduledId), mixed.activeSet.enforcementProfileIds())
            assertEquals(listOf(ordinary), mixed.activeSet.sessions)
            val item = mixed.owned.single()
            assertTrue(item.verifiedInProcess)
            assertEquals(scheduledId, item.key.profileId)
            assertEquals(listOf(ordinary), repo.activeSet().sessions)

            val afterProcessRestart = VisibleScheduleRuntime(repo, { time("boot", 6_000) }, { ZoneOffset.UTC })
            assertFalse(afterProcessRestart.current().owned.single().verifiedInProcess)
            afterProcessRestart.refreshFromVisibleEntry(1) { true }
            assertEquals(item.key, afterProcessRestart.current().owned.single().key)
            assertTrue(afterProcessRestart.current().owned.single().verifiedInProcess)

            val afterBoot = VisibleScheduleRuntime(repo, { time("new-boot", 50) }, { ZoneOffset.UTC })
            afterBoot.refreshFromVisibleEntry(2) { true }
            val degraded = afterBoot.current()
            assertEquals(setOf(ordinaryId), degraded.activeSet.enforcementProfileIds())
            assertEquals(item.key, degraded.owned.single().key)
            assertFalse(degraded.owned.single().verifiedInProcess)
            assertEquals(ScheduleOnlySessionResult.Closed, afterBoot.end(item.key))
            assertTrue(afterBoot.current().owned.isEmpty())
            assertEquals(listOf(ordinary), repo.snapshot().sessions)
        }
    }

    @Test
    fun coldExpiryWakeCannotAdmitOrGrantAndClosesOnlyExactScheduleOnSameBoot() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("Timed by calendar")) as ProfileWrite.Applied).profileId
            val manual = (repo.create(ProfileSettings("Ordinary")) as ProfileWrite.Applied).profileId
            repo.replaceNormalSchedule(id, 1, listOf(window))
            val ordinary = (repo.startNormalProfiles(listOf(manual)) as ProfileSessionStart.Applied).started.single()
            // The test clock maps a verified boot number exactly as the production adapter does.
            var boot: Int? = 1
            var elapsed = 5_000L
            fun process() = VisibleScheduleRuntime(repo, { time("boot:$it", elapsed) }, { ZoneOffset.UTC },
                readCurrentBoot = { boot })
            val cold = process()
            cold.beginExpiryWake().await()
            assertTrue(cold.current().owned.isEmpty()) // Open calendar is not an existing session.
            val visible = process()
            visible.refreshFromVisibleEntry(1) { true }
            val key = visible.current().owned.single().key

            cold.beginExpiryWake().await()
            assertFalse(cold.current().owned.single().verifiedInProcess)
            boot = 2
            elapsed = 3_545_000
            cold.beginExpiryWake().await()
            assertEquals(key, cold.current().owned.single().key)
            boot = null
            cold.beginExpiryWake().await()
            assertEquals(key, cold.current().owned.single().key)
            boot = 1
            cold.beginExpiryWake().await()
            cold.beginExpiryWake().await()
            assertTrue(cold.current().owned.isEmpty())
            assertEquals(listOf(ordinary), repo.activeSet().sessions)
            visible.refreshFromVisibleEntry(1) { true }
            assertTrue(visible.current().owned.isEmpty()) // Completed terminal prevents replay.
        }
    }

    @Test
    fun finalStopRecheckDoesNotTrustAnEarlierEmptyEmissionOrAnUnconfirmedGrant() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("Short window")) as ProfileWrite.Applied).profileId
            repo.replaceNormalSchedule(id, 1, listOf(window))
            var reading = time("boot", 5_000)
            val runtime = VisibleScheduleRuntime(repo, { reading }, { ZoneOffset.UTC }, readCurrentBoot = { 1 })
            assertFalse(runtime.observe().first().activeSet.hasEnforcementOwners) // Queued before the new admission.
            runtime.refreshFromVisibleEntry(1) { true }
            val key = runtime.current().owned.single().key
            assertFalse(runtime.mayStopAfterScheduleSettlement())

            reading = reading.copy(monotonicMillis = null)
            assertFalse(runtime.currentActiveSet().hasEnforcementOwners) // Read-only, no stale enforcement.
            assertNull(runtime.observeForForeground().first())
            assertTrue(runCatching { runtime.mayStopAfterScheduleSettlement() }.exceptionOrNull() is IllegalStateException)
            assertEquals(listOf(key), repo.ownedScheduleKeys())

            reading = time("boot", 3_545_000) // New lease expired before the final reread.
            assertFalse(runtime.currentActiveSet().hasEnforcementOwners)
            assertEquals(listOf(key), repo.ownedScheduleKeys()) // The notice/read API must remain read-only.
            assertTrue(runtime.mayStopAfterScheduleSettlement())
            assertFalse(checkNotNull(runtime.observeForForeground().first()).hasEnforcementOwners)
            assertTrue(repo.ownedScheduleKeys().isEmpty())
            runtime.refreshFromVisibleEntry(1) { true }
            assertTrue(runtime.current().owned.isEmpty())
        }
    }

    @Test
    fun profileStatusReflectsThisSchedulesWakeSubmissionWithoutChangingEnforcement() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("Schedule")) as ProfileWrite.Applied).profileId
            repo.replaceNormalSchedule(id, 1, listOf(window))
            var allowSubmission = true
            val port = object : ElapsedWakePort {
                override fun submitBestEffort(elapsedDeadlineMillis: Long) {
                    check(allowSubmission)
                    assertEquals(3_545_000L, elapsedDeadlineMillis)
                }
                override fun cancel() = Unit
            }
            val runtime = VisibleScheduleRuntime(repo, { time("boot", 5_000) }, { ZoneOffset.UTC },
                expiryWake = CoalescedElapsedWake(port), readCurrentBoot = { 1 })
            runtime.refreshFromVisibleEntry(1) { true }
            val pending = runtime.observeForProfileStatus().first().owned.single()
            assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED, pending.expiryWakeStatus)
            runtime.beginExpiryWake().await()
            val submitted = runtime.observeForProfileStatus().first().owned.single()
            assertEquals(pending.key, submitted.key)
            assertEquals(ScheduleExpiryWakeStatus.BEST_EFFORT, submitted.expiryWakeStatus)

            allowSubmission = false // A wake attempt fails, even though the same Room owner still holds.
            runtime.beginExpiryWake().await()
            val degraded = runtime.observeForProfileStatus().first()
            assertEquals(pending.key, degraded.owned.single().key)
            assertEquals(ScheduleExpiryWakeStatus.NOT_CONFIRMED, degraded.owned.single().expiryWakeStatus)
            assertTrue(degraded.activeSet.hasEnforcementOwners)
        }
    }

    @Test
    fun scheduleOnlyProjectionStopsAtVerifiedDeadlineAndNeverAdmitsDisabledDefinitions() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val profile = (repo.create(ProfileSettings("Schedule")) as ProfileWrite.Applied).profileId
            val disabled = (repo.create(ProfileSettings("Disabled")) as ProfileWrite.Applied).profileId
            assertEquals(ProfileWrite.Applied(profile), repo.replaceNormalSchedule(profile, 1, listOf(window)))
            assertEquals(ProfileWrite.Applied(disabled), repo.replaceNormalSchedule(disabled, 1, listOf(window.copy(enabled = false))))
            var reading = time("boot", 5_000)
            val runtime = VisibleScheduleRuntime(repo, { reading }, { ZoneOffset.UTC })
            runtime.refreshFromVisibleEntry(1) { true }

            val active = runtime.current()
            val item = active.owned.single()
            assertEquals(profile, item.key.profileId)
            assertTrue(active.activeSet.hasEnforcementOwners)
            assertTrue(active.activeSet.sessions.isEmpty())
            reading = time("boot", 3_545_000) // original 59-minute remaining window, now elapsed
            val expired = runtime.current()
            assertFalse(expired.activeSet.hasEnforcementOwners)
            assertEquals(setOf(item.key), expired.expired)
            // first() immediately cancels the last collector; closure must precede that publication.
            assertTrue(runtime.observe().first().owned.isEmpty())
            assertTrue(repo.ownedScheduleKeys().isEmpty())
            runtime.refreshFromVisibleEntry(1) { true }
            assertTrue(runtime.current().owned.isEmpty())
        }
    }
}
