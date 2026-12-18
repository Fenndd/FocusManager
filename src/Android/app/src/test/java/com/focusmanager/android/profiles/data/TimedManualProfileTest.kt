package com.focusmanager.android.profiles.data

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.data.ManualProfileTimerBinding
import com.focusmanager.android.triggers.data.RoomSessionTimerStore
import java.util.UUID
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class TimedManualProfileTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val reading = ProtectedTimeReading(monotonicMillis = 13, bootId = "fixture-boot")
    private val clock = ProtectedClock { reading }

    @Test
    fun invalidDurationClockProtectionAndExistingUntimedSessionDoNotReserveATimer() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = repository(db)
            val normal = repository.createProfile("Normal")
            val strict = repository.createProfile("Strict", ProfileProtectionLevel.STRICT)
            val mustNotSample = ProtectedClock { error("Refused input must not read clocks") }

            assertEquals(TimedManualStart.InvalidDuration, repository.startNormalTimedProfile(normal, 59_999, mustNotSample))
            assertEquals(TimedManualStart.InvalidDuration, repository.startNormalTimedProfile(normal, 604_800_001, mustNotSample))
            assertEquals(TimedManualStart.InvalidSelection, repository.startNormalTimedProfile(strict, 60_000, mustNotSample))
            for (incomplete in listOf(
                reading.copy(bootId = null), reading.copy(monotonicMillis = null), reading.copy(monotonicMillis = -1),
            )) {
                assertEquals(TimedManualStart.ClockUnavailable, repository.startNormalTimedProfile(normal, 60_000) { incomplete })
            }
            assertTrue(repository.snapshot().sessions.isEmpty())
            val untimed = (repository.startNormalProfiles(listOf(normal)) as ProfileSessionStart.Applied).started.single()
            assertEquals(TimedManualStart.AlreadyActive, repository.startNormalTimedProfile(normal, 60_000, mustNotSample))
            val fabricated = expiredState(TimerIdentity(checkNotNull(ManualProfileTimerBinding.timerId(untimed.id)), UUID.randomUUID()))
            assertTrue(runCatching { RoomSessionTimerStore(db).save(fabricated) }.exceptionOrNull() is IllegalStateException)
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(fabricated.identity))
            assertEquals(listOf(untimed), repository.snapshot().sessions)
            assertTrue(db.sessionTimerDao().loadAll().isEmpty())
        }
    }

    @Test
    fun elapsedExpiryPreservesOrdinaryManualProfiles() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = repository(db)
            val normal = repository.createProfile("Normal timed")
            val other = repository.createProfile("Ordinary untimed")
            val untimed = (repository.startNormalProfiles(listOf(other)) as ProfileSessionStart.Applied).started.single()
            val timed = repository.startNormalTimedProfile(normal, 60_000, clock) as TimedManualStart.Applied
            val store = RoomSessionTimerStore(db)
            val saved = (store.load(timed.timer.timerId) as TimerRecord.Valid).state
            assertEquals(timed.timer, saved.identity)
            assertEquals(timed.session.id, UUID.fromString(timed.session.id).toString())
            assertEquals(timed.session.id, ManualProfileTimerBinding.sessionId(saved.identity.timerId))
            assertEquals(ProfileSessionSource.MANUAL, timed.session.source)
            assertEquals(setOf(normal, other), repository.snapshot().lastUsedProfileIds.toSet())
            assertEquals(reading, saved.checkpoint)
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(timed.timer.copy(generation = UUID.randomUUID())))
            assertEquals(ProfileCloseResult.UNAVAILABLE, repository.expireNormalTimedProfile(timed.timer))

            var sample = reading.copy(bootId = "another-fixture-boot", monotonicMillis = 60_013)
            val deliveries = mutableListOf<ProfileCloseResult>()
            val engine = SessionTimerEngine(ProtectedClock { sample }, store, TimerExpiryListener {
                deliveries += repository.expireNormalTimedProfile(it)
            })
            engine.tick()  // A new boot without trusted evidence cannot consume this duration.
            assertTrue(deliveries.isEmpty())
            sample = sample.copy(monotonicMillis = 120_013)
            engine.tick()
            engine.tick()
            assertEquals(listOf(ProfileCloseResult.ENDED), deliveries)
            assertEquals(listOf(untimed), repository.snapshot().sessions)
            assertNull(db.sessionTimerDao().load(timed.timer.timerId))
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(timed.timer))
        }
    }

    @Test
    fun manualEndFencesStaleSavesAndKeepsUnreadableCheckpoints() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = repository(db)
            val profile = repository.createProfile("Timed")
            val store = RoomSessionTimerStore(db)
            val first = repository.startNormalTimedProfile(profile, 60_000, clock) as TimedManualStart.Applied
            val snapshot = (store.load(first.timer.timerId) as TimerRecord.Valid).state
            assertTrue(runCatching { store.delete(first.timer.timerId) }.exceptionOrNull() is IllegalStateException)
            assertEquals(ProfileCloseResult.ENDED, repository.endNormalSession(first.session.id))
            assertTrue(runCatching { store.save(snapshot) }.exceptionOrNull() is IllegalStateException)
            assertNull(db.sessionTimerDao().load(first.timer.timerId))

            val second = repository.startNormalTimedProfile(profile, 60_000, clock) as TimedManualStart.Applied
            assertNotEquals(first.session.id, second.session.id)
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(first.timer))
            db.openHelper.writableDatabase.execSQL(
                "UPDATE session_timers SET state_version = 2 WHERE timer_id = ?", arrayOf(second.timer.timerId),
            )
            assertEquals(TimerRecord.UnsupportedVersion, store.load(second.timer.timerId))
            assertEquals(ProfileCloseResult.UNAVAILABLE, repository.expireNormalTimedProfile(second.timer))
            assertEquals(ProfileCloseResult.ENDED, repository.endNormalSession(second.session.id))
            assertEquals(2L, db.sessionTimerDao().load(second.timer.timerId)?.stateVersion)
            assertNull(store.load(second.timer.timerId))
        }
    }

    @Test
    fun simulatedOlderManualEndLeavesNoUsableTimerOrAuthorityOverAReplacement() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = repository(db)
            val profile = repository.createProfile("Older End")
            val timed = repository.startNormalTimedProfile(profile, 60_000, clock) as TimedManualStart.Applied
            val store = RoomSessionTimerStore(db)
            store.save(expiredState(timed.timer))
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(timed.timer.copy(generation = UUID.randomUUID())))
            assertEquals(listOf(timed.session), repository.snapshot().sessions)
            assertEquals(1, db.profileDao().endSession(timed.session.id))
            assertNotNull(db.sessionTimerDao().load(timed.timer.timerId))
            assertNull(store.load(timed.timer.timerId))
            assertTrue(store.loadAll().isEmpty())

            val newer = (repository.startNormalProfiles(listOf(profile)) as ProfileSessionStart.Applied).started.single()
            assertEquals(ProfileCloseResult.NOT_FOUND, repository.expireNormalTimedProfile(timed.timer))
            assertEquals(listOf(newer), repository.snapshot().sessions)
        }
    }

    @Test
    fun failedSecondMutationRollsBackBothStartAndEnd() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = repository(db)
            val profile = repository.createProfile("Rollback")
            val sql = db.openHelper.writableDatabase
            sql.execSQL("""
                CREATE TRIGGER reject_profile_timer_insert BEFORE INSERT ON session_timers
                BEGIN SELECT RAISE(ABORT, 'fixture insert rejected'); END
            """.trimIndent())
            assertNotNull(runCatching { repository.startNormalTimedProfile(profile, 60_000, clock) }.exceptionOrNull())
            assertTrue(repository.snapshot().sessions.isEmpty())
            assertTrue(db.sessionTimerDao().loadAll().isEmpty())

            sql.execSQL("DROP TRIGGER reject_profile_timer_insert")
            val timed = repository.startNormalTimedProfile(profile, 60_000, clock) as TimedManualStart.Applied
            sql.execSQL("""
                CREATE TRIGGER reject_profile_timer_delete BEFORE DELETE ON session_timers
                BEGIN SELECT RAISE(IGNORE); END
            """.trimIndent())
            assertTrue(runCatching { repository.endNormalSession(timed.session.id) }.exceptionOrNull() is IllegalStateException)
            assertEquals(listOf(timed.session), repository.snapshot().sessions)
            assertNotNull(db.sessionTimerDao().load(timed.timer.timerId))

            sql.execSQL("DROP TRIGGER reject_profile_timer_delete")
            RoomSessionTimerStore(db).save(expiredState(timed.timer))
            sql.execSQL("""
                CREATE TRIGGER reject_profile_session_delete BEFORE DELETE ON active_profile_sessions
                BEGIN SELECT RAISE(IGNORE); END
            """.trimIndent())
            assertTrue(runCatching { repository.expireNormalTimedProfile(timed.timer) }.exceptionOrNull() is IllegalStateException)
            assertEquals(listOf(timed.session), repository.snapshot().sessions)
            assertFalse((RoomSessionTimerStore(db).load(timed.timer.timerId) as TimerRecord.Valid).state.expiryReported)
        }
    }

    private fun repository(db: FocusManagerDatabase) = ProfileRepository(db, FakeInstalledApps(emptySet())) { 17L }

    private suspend fun ProfileRepository.createProfile(
        name: String,
        protection: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL,
    ) = (create(ProfileSettings(name, protectionLevel = protection)) as ProfileWrite.Applied).profileId

    private fun expiredState(identity: TimerIdentity) = TimerState(
        identity, ProfileProtectionLevel.NORMAL, TimerPhase.EXPIRED, 60_000, 60_000, reading,
    )
}
