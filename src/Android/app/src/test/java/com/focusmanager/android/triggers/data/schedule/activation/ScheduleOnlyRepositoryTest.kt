package com.focusmanager.android.triggers.data.schedule.activation

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.FakeInstalledApps
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionRow
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.DayOfWeek.MONDAY
import java.time.DayOfWeek.SUNDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneId
import java.time.ZoneOffset
import java.util.UUID
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ScheduleOnlyRepositoryTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val window = ScheduleWindow("morning", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0))
    private val firstStart = Instant.parse("2026-03-16T09:00:00Z")
    private val nextStart = Instant.parse("2026-03-23T09:00:00Z")
    private fun tick(opened: Instant, elapsed: Long, boot: String = "boot") =
        ScheduleLeaseTick(ProtectedTimeReading(elapsed, boot, WallClockReading(opened)), ZoneOffset.UTC)

    private suspend fun configured(repo: ProfileRepository): String {
        val id = (repo.create(ProfileSettings("Scheduled synthetic")) as ProfileWrite.Applied).profileId
        assertEquals(ProfileWrite.Applied(id), repo.replaceNormalSchedule(id, 1L, listOf(window)))
        return id
    }

    @Test
    fun exactLeaseStartsOnceStaysHiddenFromLegacyAndExplicitEndSuppressesOnlyThisWindow() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = configured(repo)
            val key = ScheduleOnlySessionKey(id, UUID.randomUUID().toString(), firstStart)
            val request = ScheduleOnlyStartRequest(key, 2, 2)
            val now = tick(firstStart.plusSeconds(45 * 60L), 1_000L)
            val active = repo.startNormalScheduleOnly(request) { now } as ScheduleOnlySessionResult.Holding
            assertEquals(key, active.session.key)
            assertEquals(900_000L, active.session.remainingMillis)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.activeSet().hasUnsupportedSessions)
            assertTrue(repo.snapshot().sessions.isEmpty())
            assertEquals(setOf(id), repo.snapshot().activeProfileIds)
            assertEquals(ProfileCloseResult.UNAVAILABLE, repo.endNormalSession(key.sessionId))
            assertEquals(ScheduleOnlySessionResult.NoEligibleSession, repo.startNormalScheduleOnly(request) { error("must not sample") })
            assertEquals(ScheduleOnlySessionResult.Unavailable, repo.reconcileNormalScheduleOnly(key) {
                tick(firstStart.plusSeconds(55 * 60L), 5L, "new-boot")
            })
            assertEquals(ScheduleOnlySessionResult.Unavailable, repo.endNormalScheduleOnly(key.copy(occurrenceStartUtc = nextStart)))
            assertEquals(ScheduleOnlySessionResult.Closed, repo.endNormalScheduleOnly(key))
            assertNull(db.profileDao().session(key.sessionId))
            assertEquals(ScheduleOnlySessionResult.Terminal, repo.startNormalScheduleOnly(request.copy(
                key = key.copy(sessionId = UUID.randomUUID().toString()),
            )) { error("suppression must prevent sampling") })
            val nextKey = key.copy(sessionId = UUID.randomUUID().toString(), occurrenceStartUtc = nextStart)
            assertTrue(repo.startNormalScheduleOnly(request.copy(key = nextKey)) {
                tick(nextStart.plusSeconds(20), 11L, "new-boot")
            } is ScheduleOnlySessionResult.Holding)
        }
    }

    @Test
    fun extendedOnlyFormatRetainsUnknownBootOwnerForExactEndAndNeverReopensIt() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("DST merged window")) as ProfileWrite.Applied).profileId
            val days = DayOfWeek.values().toSet()
            val m = LocalTime.MIDNIGHT
            val windows = listOf(
                ScheduleWindow("workweek", days - SUNDAY, m, m, allDay = true),
                ScheduleWindow("before-gap", setOf(SUNDAY), m, LocalTime.of(2, 0)),
                ScheduleWindow("after-gap", setOf(SUNDAY), LocalTime.of(3, 0), m),
            )
            assertEquals(ProfileWrite.Applied(id), repo.replaceNormalSchedule(id, 1L, windows))
            val start = Instant.parse("2027-03-21T02:00:00Z")
            val key = ScheduleOnlySessionKey(id, UUID.randomUUID().toString(), start)
            val request = ScheduleOnlyStartRequest(key, 2, 2)
            val opening = tick(start.plusSeconds(600), 1_000L).copy(deviceZone = ZoneId.of("Europe/Bratislava"))
            assertTrue(repo.startNormalScheduleOnly(request) { opening } is ScheduleOnlySessionResult.Holding)
            val row = db.scheduleLedgerDao().leases(id, key.sessionId).single()
            assertEquals(ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2.codecVersion, row.codecVersion)
            assertNull(row.boundClock(id, key.sessionId)) // Ordinary session decoder stays V1 only.
            assertNull(row.copy(codecVersion = SCHEDULE_LEASE_CODEC_VERSION).boundScheduleOnlyClock(id, key.sessionId))
            assertEquals(ScheduleOnlySessionResult.Unavailable, repo.reconcileNormalScheduleOnly(key) {
                opening.copy(time = ProtectedTimeReading(9_000_000_000L, "different-boot"))
            })
            assertEquals(listOf(key), repo.ownedScheduleKeys())
            assertEquals(ScheduleOnlySessionResult.Closed, repo.endNormalScheduleOnly(key))
            assertTrue(db.scheduleLedgerDao().hasTerminal(id, start.toString()))
            val repeat = request.copy(key = key.copy(sessionId = UUID.randomUUID().toString()))
            assertEquals(ScheduleOnlySessionResult.Terminal, repo.startNormalScheduleOnly(repeat) {
                error("Original occurrence is suppressed")
            })
        }
    }

    @Test
    fun onlyVerifiedOwnExpiryClosesAndOtherOrdinarySessionsAreNotChanged() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = configured(repo)
            val other = (repo.create(ProfileSettings("Ordinary synthetic")) as ProfileWrite.Applied).profileId
            val manual = (repo.startNormalProfiles(listOf(other)) as ProfileSessionStart.Applied).started.single()
            val key = ScheduleOnlySessionKey(id, UUID.randomUUID().toString(), firstStart)
            val request = ScheduleOnlyStartRequest(key, 2, 2)
            assertEquals(ScheduleOnlySessionResult.StaleDefinition, repo.startNormalScheduleOnly(request.copy(profileRevision = 1)) {
                error("stale epoch must not sample")
            })
            assertEquals(ScheduleOnlySessionResult.Inactive, repo.startNormalScheduleOnly(request) { tick(nextStart, 1L) })

            // A raw scheduled row, even with a canonical UUID, cannot be projected or ended as a lease.
            assertTrue(db.profileDao().startSession(ProfileSessionRow(key.sessionId, id, SCHEDULE_ONLY_SESSION_SOURCE, 1L)) != -1L)
            assertEquals(ScheduleOnlySessionResult.Unavailable, repo.reconcileNormalScheduleOnly(key) { error("no lease") })
            assertEquals(ScheduleOnlySessionResult.Unavailable, repo.endNormalScheduleOnly(key))
            assertEquals(1, db.profileDao().endSession(key.sessionId))

            assertTrue(repo.startNormalScheduleOnly(request) { tick(firstStart, 1_000L) } is ScheduleOnlySessionResult.Holding)
            assertEquals(listOf(manual), repo.activeSet().sessions)
            assertEquals(ScheduleOnlySessionResult.Closed, repo.reconcileNormalScheduleOnly(key) {
                tick(firstStart.minusSeconds(10), 3_601_000L) // elapsed expiry does not depend on rolled-back wall time
            })
            assertEquals(listOf(manual), repo.activeSet().sessions)
            assertTrue(db.scheduleLedgerDao().hasTerminal(id, firstStart.toString()))
            assertFalse(db.scheduleLedgerDao().hasTerminal(id, nextStart.toString()))
        }
    }
}
