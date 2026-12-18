package com.focusmanager.android.triggers.data

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.FakeInstalledApps
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionRow
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.TimedManualStart
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.TimerCheckpointDetached
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState
import java.util.UUID
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ManualProfileTimerRuntimeTest {
    @Test
    fun normalExtensionCasRejectsInPlaceChangesAndAnEndedOwner() = runTest {
        val context = ApplicationProvider.getApplicationContext<Context>()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = ProfileRepository(db, FakeInstalledApps(emptySet())) { 17L }
            val profile = (repository.create(ProfileSettings("Eligible")) as ProfileWrite.Applied).profileId
            val clock = ProtectedClock { ProtectedTimeReading(0, "valid-fixture-boot") }
            val started = repository.startNormalTimedProfile(profile, 60_000, clock) as TimedManualStart.Applied
            val store = RoomSessionTimerStore.forBoundManualSessions(db)
            val snapshot = checkNotNull(store.inspectExtension(started.timer))
            val extension = snapshot.state.copy(durationMillis = 65_000)
            assertTrue(store.compareAndSaveExtension(snapshot, extension))
            assertEquals(extension, (store.load(started.timer.timerId) as TimerRecord.Valid).state)
            assertFalse(store.compareAndSaveExtension(snapshot, extension))

            val beforeRevision = checkNotNull(store.inspectExtension(started.timer))
            db.openHelper.writableDatabase.execSQL("UPDATE profiles SET revision = revision + 1 WHERE profile_id = ?",
                arrayOf(profile))
            assertFalse(store.compareAndSaveExtension(beforeRevision, extension.copy(durationMillis = 70_000)))
            val beforeEnd = checkNotNull(store.inspectExtension(started.timer))
            assertEquals(1, db.profileDao().endSession(started.session.id))
            assertFalse(store.compareAndSaveExtension(beforeEnd, extension.copy(durationMillis = 70_000)))
            assertEquals(extension, (db.sessionTimerDao().load(started.timer.timerId)?.decode() as TimerRecord.Valid).state)
        }
    }

    @Test
    fun storedScopeAndExpiryBothDeferMixedOrUnsupportedOwnersAndIgnoreIndependentTimers() = runTest {
        val context = ApplicationProvider.getApplicationContext<Context>()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repository = ProfileRepository(db, FakeInstalledApps(emptySet())) { 17L }
            val boot = ProtectedTimeReading(0, "valid-fixture-boot")
            suspend fun create(name: String) = (repository.create(ProfileSettings(name)) as ProfileWrite.Applied).profileId
            suspend fun timed(name: String) =
                repository.startNormalTimedProfile(create(name), 60_000, ProtectedClock { boot }) as TimedManualStart.Applied

            val live = timed("Eligible")
            val mixed = timed("Also has a raw future reason")
            val orphan = timed("Already ended by older reader")
            val unsupported = timed("Settings no longer readable")
            val untimedId = create("Manual without a checkpoint")
            val untimed = (repository.startNormalProfiles(listOf(untimedId)) as ProfileSessionStart.Applied).started.single()
            val generic = RoomSessionTimerStore(db)
            val bound = RoomSessionTimerStore.forBoundManualSessions(db)
            val independent = TimerState(TimerIdentity("independent", UUID.randomUUID()), ProfileProtectionLevel.NORMAL,
                TimerPhase.RUNNING, 60_000, 0, boot)
            generic.save(independent)

            val mixedSnapshot = (bound.load(mixed.timer.timerId) as TimerRecord.Valid).state
            generic.save(mixedSnapshot.copy(phase = TimerPhase.EXPIRED, consumedMillis = 60_000))
            val future = ProfileSessionRow(UUID.randomUUID().toString(), mixed.session.profileId, "future", 18)
            assertNotEquals(-1L, db.profileDao().startSession(future))
            assertEquals(1, db.profileDao().endSession(orphan.session.id))
            db.openHelper.writableDatabase.execSQL("UPDATE profiles SET schema_version = 999 WHERE profile_id = ?",
                arrayOf(unsupported.session.profileId))

            assertEquals(listOf(live.timer), bound.loadAll().map { (it as TimerRecord.Valid).state.identity })
            assertNull(bound.load(independent.identity.timerId))
            assertNull(bound.load(mixed.timer.timerId))
            assertTrue(runCatching { bound.save(mixedSnapshot) }.exceptionOrNull() is TimerCheckpointDetached)
            assertEquals(ProfileCloseResult.UNAVAILABLE, repository.expireNormalTimedProfile(mixed.timer))

            val runtime = ManualProfileTimerRuntime(db, repository, ProtectedClock { boot.copy(monotonicMillis = 60_000) })
            runtime.reconcileStoredSessions()
            assertNull(db.profileDao().session(live.session.id))
            assertNotNull(db.profileDao().session(mixed.session.id))
            assertNotNull(db.profileDao().session(unsupported.session.id))
            assertNotNull(db.profileDao().session(untimed.id))
            assertEquals(independent, (generic.load(independent.identity.timerId) as TimerRecord.Valid).state)
            assertNotNull(db.sessionTimerDao().load(orphan.timer.timerId))
            assertFalse((db.sessionTimerDao().load(mixed.timer.timerId)?.decode() as TimerRecord.Valid).state.expiryReported)

            // Becoming eligible later permits retry of the original mixed expiry only after
            // the authoritative other cause actually disappears.
            assertEquals(1, db.profileDao().endSession(future.id))
            runtime.reconcileStoredSessions()
            assertNull(db.profileDao().session(mixed.session.id))
        }
    }
}
