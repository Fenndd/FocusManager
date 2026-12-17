package com.focusmanager.android.enforcement

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.AndroidStartupSelection
import com.focusmanager.android.profiles.data.FakeInstalledApps
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.service.ProfileSessionCommandAdapter
import com.focusmanager.android.ui.profiles.ProfileSessionEnd
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProfileSessionCommandAdapterTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun serviceStartRejectionDoesNotFabricateOrRemoveSessionRows() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("Saved")) as ProfileWrite.Applied).profileId
            var launches = 0
            val adapter = ProfileSessionCommandAdapter(repo) {
                launches++
                throw IllegalStateException("synthetic start rejection")
            }
            val created = (adapter.startManual(listOf(id)) as ProfileSessionStart.Applied).started.single()
            assertEquals(listOf(created), repo.activeSet().sessions)
            assertEquals(ProfileSessionStart.AlreadyActive(listOf(created)), adapter.startManual(listOf(id)))
            assertEquals(1, launches)
            assertEquals(ProfileSessionEnd.ENDED, adapter.end(created.id))
            assertEquals(ProfileSessionEnd.NOT_FOUND, adapter.end(created.id))
            assertTrue(repo.activeSet().sessions.isEmpty())
        }
    }

    @Test
    fun bypassingViewModelStillCannotStartOrEndProtectedSession() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            val id = (repo.create(ProfileSettings("Protected", protectionLevel = ProfileProtectionLevel.STRICT)) as ProfileWrite.Applied).profileId
            var launched = false
            val adapter = ProfileSessionCommandAdapter(repo) { launched = true }
            assertEquals(ProfileSessionStart.InvalidSelection, adapter.startManual(listOf(id)))
            assertFalse(launched)
            assertFalse(repo.hasActiveSessions())
            // Synthetic store fixture stands in for a persisted session from a future authorized source.
            val fixture = (repo.startProfiles(listOf(id)) as ProfileSessionStart.Applied).started.single()
            assertEquals(ProfileSessionEnd.PROTECTED, adapter.end(fixture.id))
            assertEquals(ProfileSessionStart.AlreadyActive(listOf(fixture)), adapter.startManual(listOf(id)))
            assertFalse(launched)
            assertEquals(listOf(fixture), repo.snapshot().sessions)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.activeSet().hasUnsupportedSessions)
        }
    }

    @Test
    fun unreadablePeersAndStartupPreferencesCannotHideTheNormalEndControl() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = ProfileRepository(db, FakeInstalledApps())
            suspend fun create(name: String) = (repo.create(ProfileSettings(name)) as ProfileWrite.Applied).profileId
            val normal = create("Readable")
            val badSource = create("Unreadable source")
            val badMode = create("Unreadable mode")
            val badProtection = create("Unreadable protection")
            val adapter = ProfileSessionCommandAdapter(repo) { }
            val retained = (repo.startProfiles(listOf(badSource, badMode, badProtection)) as ProfileSessionStart.Applied).started
            val good = (adapter.startManual(listOf(normal)) as ProfileSessionStart.Applied).started.single()
            val sql = db.openHelper.writableDatabase
            sql.execSQL("UPDATE active_profile_sessions SET source = 'future' WHERE profile_id = ?", arrayOf(badSource))
            sql.execSQL("UPDATE profiles SET mode = 'future' WHERE profile_id = ?", arrayOf(badMode))
            sql.execSQL("UPDATE profiles SET protection_level = 'future' WHERE profile_id = ?", arrayOf(badProtection))
            sql.execSQL("INSERT INTO profile_startup (id, enabled, mode) VALUES (1, 1, 'future')")
            val fromEditor = repo.observeSnapshot().first()
            assertEquals(listOf(good), fromEditor.sessions)
            assertEquals(setOf(normal, badSource, badMode, badProtection), fromEditor.activeProfileIds)
            assertEquals(setOf(normal, badSource), fromEditor.profiles.map { it.id }.toSet())
            assertNull(fromEditor.startup)
            assertTrue(fromEditor.explicitLaunchProfileIds.isEmpty())
            assertFalse(repo.setStartup(AndroidStartupSelection()))
            assertEquals("future", db.profileDao().startup()?.mode)
            assertTrue(repo.activeSet().hasUnsupportedSessions)
            assertEquals(listOf(good), repo.activeSet().sessions)

            assertEquals(ProfileSessionEnd.ENDED, adapter.end(fromEditor.sessions.single().id))
            assertTrue(repo.observeSnapshot().first().sessions.isEmpty())
            assertEquals(retained.map { it.id }.toSet(), db.profileDao().sessions().map { it.id }.toSet())
            assertTrue(repo.activeSet().hasUnsupportedSessions)
        }
    }
}
