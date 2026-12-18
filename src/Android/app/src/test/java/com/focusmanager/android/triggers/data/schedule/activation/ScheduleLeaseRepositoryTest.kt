package com.focusmanager.android.triggers.data.schedule.activation

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.FakeInstalledApps
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneOffset

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ScheduleLeaseRepositoryTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val windows = listOf(ScheduleWindow(
        "window", setOf(DayOfWeek.MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0),
    ))
    private val start = Instant.parse("2026-12-14T09:00:00Z")

    @Test
    fun finiteParticipationPreservesOrdinaryIdentityAndEarlyEndSuppressesTheSameOccurrence() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val profile = prepare(repo)
            assertEquals(ScheduleLeaseResult.NoEligibleSession, repo.reconcileNormalScheduleParticipation(
                profile, "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa", 2L, 2L,
            ) { error("no row must not sample") })

            val auto = (repo.startProfiles(listOf(profile), ProfileSessionSource.AUTO_START) as ProfileSessionStart.Applied)
                .started.single()
            assertEquals(ScheduleLeaseResult.StaleDefinition, repo.reconcileNormalScheduleParticipation(
                profile, auto.id, 2L, 1L,
            ) { error("stale definition must not sample") })
            assertEquals(ScheduleLeaseResult.Holding(start, 1_800_000L), repo.reconcileNormalScheduleParticipation(
                profile, auto.id, 2L, 2L,
            ) { tick(start.plusSeconds(1800), 100L) })
            assertEquals(listOf(auto), repo.activeSet().sessions)
            assertEquals(ScheduleLeaseResult.Detached, repo.reconcileNormalScheduleParticipation(profile, auto.id, 2L, 2L) {
                tick(start.minusSeconds(100), 1_800_100L)
            })
            assertEquals(listOf(auto), repo.activeSet().sessions)
            assertEquals(ScheduleLeaseResult.Terminal, repo.reconcileNormalScheduleParticipation(profile, auto.id, 2L, 2L) {
                tick(start.plusSeconds(1800), 2_000_000L)
            })

            val next = start.plusSeconds(7 * 24L * 3600)
            assertTrue(repo.reconcileNormalScheduleParticipation(profile, auto.id, 2L, 2L) {
                tick(next, 2_000_100L)
            } is ScheduleLeaseResult.Holding)
            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(auto.id))
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(db.scheduleLedgerDao().hasTerminal(profile, next.toString()))

            val manual = (repo.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            assertEquals(ScheduleLeaseResult.Terminal, repo.reconcileNormalScheduleParticipation(
                profile, manual.id, 2L, 2L,
            ) { tick(next.plusSeconds(1), 2_000_200L) })
            assertEquals(listOf(manual), repo.activeSet().sessions)
        }
    }

    @Test
    fun unreadableReservedTimerRefusesAttachmentAndUnreadableLeaseDoesNotTrapOrdinaryEnd() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val profile = prepare(repo)
            val manual = (repo.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            val sqlite = db.openHelper.writableDatabase
            sqlite.execSQL(
                """
                INSERT INTO session_timers VALUES (?, 'bad', 'unknown', 'NORMAL', 'RUNNING',
                    100, 0, NULL, NULL, NULL, NULL, 0, 0)
                """.trimIndent(),
                arrayOf("profile-manual/v99/${manual.id}".toByteArray()),
            )
            assertEquals(ScheduleLeaseResult.NoEligibleSession, repo.reconcileNormalScheduleParticipation(
                profile, manual.id, 2L, 2L,
            ) { error("a raw reserved timer must not allow sampling") })
            sqlite.execSQL("DELETE FROM session_timers")
            assertTrue(repo.reconcileNormalScheduleParticipation(profile, manual.id, 2L, 2L) {
                tick(start, 100L)
            } is ScheduleLeaseResult.Holding)

            sqlite.execSQL("UPDATE profile_schedule_leases SET codec_version=99, boot_id=X'000102'")
            assertFalse(db.profileDao().isStandaloneNormalManual(manual.id))
            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(manual.id))
            sqlite.query("SELECT live_session_id, codec_version, hex(boot_id) FROM profile_schedule_leases").use {
                assertTrue(it.moveToFirst())
                assertNull(it.getString(0))
                assertEquals(99, it.getInt(1))
                assertEquals("000102", it.getString(2))
            }
            val replacement = (repo.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            assertTrue(db.profileDao().isStandaloneNormalManual(replacement.id))
            assertEquals(ScheduleLeaseResult.Unavailable, repo.reconcileNormalScheduleParticipation(
                profile, replacement.id, 2L, 2L,
            ) { error("a retained claim must not authorize another schedule") })
        }
    }

    @Test
    fun mountedWorkKeepsOneOrdinaryUuidAndNeverConvertsAnEndedOrStaleAnchor() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val profile = prepare(repo)
            val first = (repo.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            val now = tick(start.plusSeconds(1800), 100L)
            val planned = repo.openScheduleCandidates(now)
            assertTrue(planned.standalone.isEmpty())
            val key = planned.participation.single()
            assertEquals(first.id, key.sessionId)
            assertEquals(ScheduleLeaseResult.Inactive, repo.maintainExactOrdinaryScheduleParticipation(key) {
                error("maintenance cannot open a missing lease")
            })
            assertEquals(ScheduleLeaseResult.Inactive, repo.admitExactOrdinaryScheduleParticipation(
                key.copy(occurrenceStartUtc = start.minusSeconds(1L)),
            ) { now })
            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(first.id))
            val replacement = (repo.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            assertEquals(ScheduleLeaseResult.NoEligibleSession, repo.admitExactOrdinaryScheduleParticipation(key) {
                error("old finished owner cannot sample")
            })
            val current = repo.openScheduleCandidates(now).participation.single()
            assertEquals(replacement.id, current.sessionId)
            assertEquals(ScheduleLeaseResult.Holding(start, 1_800_000L), repo.admitExactOrdinaryScheduleParticipation(current) { now })
            assertEquals(ScheduleLeaseResult.Unavailable, repo.maintainExactOrdinaryScheduleParticipation(current) {
                ScheduleLeaseTick(now.time.copy(bootId = "different"), deviceZone = null)
            })
            assertEquals(ScheduleLeaseResult.Detached, repo.maintainExactOrdinaryScheduleParticipation(current) {
                tick(start.minusSeconds(60L), 1_800_100L)
            })
            assertEquals(listOf(replacement), repo.activeSet().sessions)
            assertTrue(repo.activeSet().verifiedSchedules.isEmpty())
            assertTrue(db.scheduleLedgerDao().hasTerminal(profile, start.toString()))
        }
    }

    private suspend fun prepare(repo: ProfileRepository): String {
        val profile = (repo.create(ProfileSettings("Normal")) as ProfileWrite.Applied).profileId
        assertEquals(ProfileWrite.Applied(profile), repo.replaceNormalSchedule(profile, 1L, windows))
        return profile
    }

    private fun tick(wall: Instant, elapsed: Long) =
        ScheduleLeaseTick(ProtectedTimeReading(elapsed, "boot-1", WallClockReading(wall)), ZoneOffset.UTC)
}
