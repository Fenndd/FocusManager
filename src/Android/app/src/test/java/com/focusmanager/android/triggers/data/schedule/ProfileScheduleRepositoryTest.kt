package com.focusmanager.android.triggers.data.schedule

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek.MONDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneOffset
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProfileScheduleRepositoryTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val apps = object : InstalledAppSource {
        override suspend fun listLaunchable(): List<InstalledApp> = emptyList()
        override suspend fun isLaunchable(packageName: String): Boolean = false
        override suspend fun labelFor(packageName: String): String? = null
    }
    private val window = ScheduleWindow("day", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0))

    @Test
    fun guardedReplacementSuppliesARealCandidateWithoutAddingOrChangingASession() = runTest {
        val db = FocusManagerDatabase.createInMemory(context)
        try {
            val repo = ProfileRepository(db, apps)
            val profile = (repo.create(ProfileSettings("Normal")) as ProfileWrite.Applied).profileId
            val protected = (repo.create(ProfileSettings("Protected", protectionLevel = ProfileProtectionLevel.PASSWORD))
                as ProfileWrite.Applied).profileId
            assertEquals(NormalProfileScheduleRead.NotConfigured, repo.readNormalSchedule(profile))
            assertEquals(NormalProfileScheduleRead.Unavailable, repo.readNormalSchedule(protected))
            assertEquals(ProfileWrite.Invalid, repo.replaceNormalSchedule(protected, 1L, listOf(window)))
            assertEquals(ProfileWrite.Invalid, repo.replaceNormalSchedule(profile, 1L, listOf(window, window)))
            assertEquals(ProfileWrite.Applied(profile), repo.replaceNormalSchedule(profile, 1L, listOf(window)))
            assertEquals(ProfileWrite.Invalid, repo.replaceNormalSchedule(profile, 1L, emptyList()))

            val source = ProfileScheduleObservationSource(profile, repo::readNormalSchedule, ProtectedClock {
                ProtectedTimeReading(1_000L, "boot", WallClockReading(Instant.parse("2026-03-16T09:30:00Z")))
            }) { ZoneOffset.UTC }
            val candidate = source.observe() as ProfileScheduleObservation.Candidate
            assertEquals(ActivationState.ACTIVE, candidate.report.state)
            assertEquals(2L, candidate.definitionRevision)
            assertTrue(repo.snapshot().sessions.isEmpty())

            assertTrue(repo.startNormalProfiles(listOf(profile)) is ProfileSessionStart.Applied)
            val prior = repo.snapshot()
            assertEquals(ProfileWrite.RejectedActive, repo.replaceNormalSchedule(profile, 2L, emptyList()))
            assertEquals(prior, repo.snapshot())

            val sqlite = db.openHelper.writableDatabase
            sqlite.execSQL("UPDATE profile_schedule_windows SET weekday_mask = 'bad'")
            assertEquals(NormalProfileScheduleRead.Unavailable, repo.readNormalSchedule(profile))
            sqlite.execSQL("UPDATE profile_schedule_windows SET weekday_mask = 1, window_id = X'0102'")
            assertEquals(NormalProfileScheduleRead.Unavailable, repo.readNormalSchedule(profile))

            // Simulate an incomplete existing set, not a valid empty schedule.
            db.scheduleDefinitionDao().clearWindows(profile)
            assertEquals(NormalProfileScheduleRead.Unavailable, repo.readNormalSchedule(profile))
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            assertEquals(prior.sessions, repo.snapshot().sessions)
        } finally {
            db.close()
        }
    }
}
