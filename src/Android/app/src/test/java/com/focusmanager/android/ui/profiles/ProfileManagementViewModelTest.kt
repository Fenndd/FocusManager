package com.focusmanager.android.ui.profiles

import android.app.Application
import android.content.Context
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.ViewModelStore
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.AndroidStartupSelection
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.StartupProfileMode
import com.focusmanager.android.profiles.data.useDatabase
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.setMain
import kotlinx.coroutines.withTimeout
import org.junit.After
import org.junit.Assert.*
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@OptIn(ExperimentalCoroutinesApi::class)
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProfileManagementViewModelTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val installed = object : InstalledAppSource {
        override suspend fun listLaunchable() = listOf(InstalledApp("org.editor", "Editor", null))
        override suspend fun isLaunchable(packageName: String) = packageName == "org.editor"
        override suspend fun labelFor(packageName: String) = if (isLaunchable(packageName)) "Editor" else null
    }

    @Before
    fun mainDispatcher() = Dispatchers.setMain(Dispatchers.Unconfined)

    @After
    fun resetDispatcher() = Dispatchers.resetMain()

    @Test
    fun emptyCreationRenameModeListRemovalAndDeletionUseOneProfileStore() = runBlocking {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            Harness(db).use { h ->
                val vm = h.vm
                assertTrue(h.await { it.snapshot != null }.snapshot!!.profiles.isEmpty())
                vm.create("  ")
                assertEquals(ProfileMessage.INVALID, h.feedback(ProfileMessage.INVALID).message)

                vm.create("Study")
                val profile = h.await { !it.busy && it.snapshot?.profiles?.size == 1 }.snapshot!!.profiles.single()
                assertEquals(ProfileCategories(0, 0), ProfileCategories.of(profile))
                assertEquals(ProfileMode.ALLOWLIST, profile.settings.mode)
                vm.addApp(profile.id, "org.editor")
                h.categories(ProfileCategories(1, 0))
                vm.removeApp(profile.id, "org.editor")
                h.categories(ProfileCategories(0, 0))

                vm.saveSettings(profile.id, "Project", ProfileMode.BLOCKLIST)
                val renamed = h.await {
                    !it.busy && it.snapshot?.profiles?.singleOrNull()?.settings?.name == "Project"
                }.snapshot!!.profiles.single()
                assertEquals(ProfileMode.BLOCKLIST, renamed.settings.mode)
                assertEquals(ProfileCategories(0, 0), ProfileCategories.of(renamed))

                vm.refreshInstalledApps()
                assertEquals("org.editor", h.await { it.installedApps != null }.installedApps!!.single().packageName)
                vm.addApp(profile.id, "org.missing")
                h.feedback(ProfileMessage.NOT_INSTALLED)
                vm.addApp(profile.id, "org.editor")
                h.categories(ProfileCategories(1, 0))
                vm.addSite(profile.id, "https://Example.COM/path")
                val populated = h.categories(ProfileCategories(1, 1))
                assertEquals(listOf("example.com"), populated.snapshot!!.profiles.single().websites)
                vm.addSite(profile.id, "Example.COM")
                h.feedback(ProfileMessage.DUPLICATE)
                vm.removeApp(profile.id, "org.editor")
                h.categories(ProfileCategories(0, 1))
                vm.removeSite(profile.id, "example.com")
                h.categories(ProfileCategories(0, 0))

                vm.delete(profile.id)
                assertTrue(h.await { !it.busy && it.snapshot?.profiles?.isEmpty() == true }.snapshot!!.sessions.isEmpty())
            }
        }
    }

    @Test
    fun mixedManualStartReportsAlreadyActiveWithoutNewReasonAndEndsJustOne() = runBlocking {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            Harness(db).use { h ->
                val auto = h.make("Automatic")
                val study = h.make("Study")
                val work = h.make("Work")
                h.repository.startProfiles(listOf(auto), ProfileSessionSource.AUTO_START)
                h.await { auto in it.snapshot?.activeProfileIds.orEmpty() }
                h.vm.startManual(listOf(auto, study, work))
                val started = h.feedback(ProfileMessage.STARTED)
                assertEquals(2, started.startedCount)
                assertEquals(1, started.alreadyActiveCount)
                val active = h.await { it.snapshot?.sessions?.size == 3 }
                val activeSnapshot = checkNotNull(active.snapshot)
                assertEquals(setOf(study, work), activeSnapshot.lastUsedProfileIds.toSet())
                assertFalse(active.canEdit(auto))
                assertFalse(active.canEdit(study))

                h.vm.startManual(listOf(auto))
                assertEquals(1, h.feedback(ProfileMessage.ALREADY_ACTIVE).alreadyActiveCount)
                val studySession = activeSnapshot.sessions.single { it.profileId == study }
                h.vm.endSession(studySession.id)
                h.feedback(ProfileMessage.ENDED)
                val remaining = h.await { it.snapshot?.sessions?.size == 2 }
                val remainingSnapshot = checkNotNull(remaining.snapshot)
                assertEquals(setOf(auto, work), remainingSnapshot.activeProfileIds)
                assertEquals(listOf(work), remainingSnapshot.lastUsedProfileIds)
                assertTrue(remaining.canEdit(study))
                assertEquals(listOf(studySession.id), h.endCalls)
            }
        }
    }

    @Test
    fun activeProfileRejectsEveryEditorMutationAndProtectedEndNeverReachesAdapter() = runBlocking {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            Harness(db).use { h ->
                for (level in ProfileProtectionLevel.entries) {
                    val id = h.make(level.name, level)
                    val initial = h.repository.snapshot().profiles.single { it.id == id }
                    h.repository.startProfiles(listOf(id))
                    val active = h.await { id in it.snapshot?.activeProfileIds.orEmpty() }
                    val session = active.snapshot!!.sessions.single { it.profileId == id }
                    assertFalse(active.canEdit(id))

                    val operations = listOf<() -> Unit>(
                        { h.vm.saveSettings(id, "Change", ProfileMode.BLOCKLIST) },
                        { h.vm.addApp(id, "org.editor") },
                        { h.vm.removeApp(id, "org.editor") },
                        { h.vm.addSite(id, "example.com") },
                        { h.vm.removeSite(id, "example.com") },
                        { h.vm.delete(id) },
                    )
                    for (operation in operations) {
                        h.vm.clearFeedback()
                        operation()
                        h.feedback(ProfileMessage.ACTIVE_READ_ONLY)
                    }
                    assertEquals(initial, h.repository.snapshot().profiles.single { it.id == id })
                    if (level != ProfileProtectionLevel.NORMAL) {
                        h.vm.endSession(session.id)
                        h.feedback(ProfileMessage.PROTECTED)
                        assertTrue(h.endCalls.isEmpty())
                        assertTrue(id in h.repository.snapshot().activeProfileIds)
                    }
                }
            }
        }
    }

    @Test
    fun unsupportedProtectedStartNeverReportsSuccessOrStartsAnyOfTheBatch() = runBlocking {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            Harness(db).use { h ->
                val normal = h.make("Normal")
                val locked = h.make("Protected", ProfileProtectionLevel.STRICT)
                h.await { it.snapshot?.profiles?.size == 2 }
                h.vm.startManual(listOf(normal, locked))
                val result = h.feedback(ProfileMessage.PROTECTED_START)
                assertEquals(0, result.startedCount)
                assertEquals(0, h.startCalls)
                assertTrue(h.repository.snapshot().sessions.isEmpty())
            }
        }
    }

    @Test
    fun startupPersistsAcrossReopen() = runBlocking {
        // Robolectric creates a separate app directory per test. Bootstrap its disk
        // directory explicitly, and keep the path short for its Windows SQLite driver.
        val databaseName = "t141.db"
        context.deleteDatabase(databaseName)
        val parent = checkNotNull(context.getDatabasePath(databaseName).parentFile)
        assertTrue("Temporary Room directory must exist", parent.isDirectory || parent.mkdirs())
        var explicit = AndroidStartupSelection()
        try {
            FocusManagerDatabase.create(context, databaseName).useDatabase { db ->
                Harness(db).use { h ->
                    assertEquals(AndroidStartupSelection(), h.await { it.snapshot != null }.snapshot!!.startup)
                    val byId = h.make("Explicit")
                    h.await { it.snapshot?.profiles?.any { p -> p.id == byId } == true }
                    explicit = AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(byId))
                    h.vm.saveStartup(explicit)
                    h.feedback(ProfileMessage.STARTUP_SAVED)
                    assertTrue(h.await { it.snapshot?.startup == explicit }.snapshot!!.sessions.isEmpty())
                    assertEquals(0, h.startCalls)
                }
            }
            val lastUsedDisabled = explicit.copy(enabled = false, mode = StartupProfileMode.LAST_USED)
            FocusManagerDatabase.create(context, databaseName).useDatabase { db ->
                Harness(db).use { h ->
                    assertEquals(explicit, h.await { it.snapshot != null }.snapshot!!.startup)
                    h.vm.saveStartup(lastUsedDisabled)
                    h.feedback(ProfileMessage.STARTUP_SAVED)
                    assertTrue(h.await { it.snapshot?.startup == lastUsedDisabled }.snapshot!!.lastUsedProfileIds.isEmpty())
                    assertEquals(0, h.startCalls)
                }
            }
            FocusManagerDatabase.create(context, databaseName).useDatabase { db ->
                Harness(db).use { h ->
                    val reopened = h.await { it.snapshot != null }.snapshot!!
                    assertEquals(lastUsedDisabled, reopened.startup)
                    assertTrue(reopened.sessions.isEmpty())
                    assertTrue(reopened.explicitLaunchProfileIds.isEmpty())
                }
            }
        } finally {
            context.deleteDatabase(databaseName)
        }
    }

    private inner class Harness(db: FocusManagerDatabase) : AutoCloseable {
        val repository = ProfileRepository(db, installed)
        val endCalls = mutableListOf<String>()
        var startCalls = 0
            private set
        private val commands = object : ProfileSessionCommands {
            override suspend fun startManual(profileIds: List<String>) =
                repository.startProfiles(profileIds).also { startCalls++ }

            override suspend fun end(sessionId: String): ProfileSessionEnd {
                endCalls += sessionId
                return when (repository.endNormalSession(sessionId)) {
                    ProfileCloseResult.ENDED -> ProfileSessionEnd.ENDED
                    ProfileCloseResult.NOT_FOUND -> ProfileSessionEnd.NOT_FOUND
                    ProfileCloseResult.PROTECTED -> ProfileSessionEnd.PROTECTED
                    ProfileCloseResult.UNAVAILABLE -> ProfileSessionEnd.UNAVAILABLE
                }
            }
        }
        private val store = ViewModelStore()
        val vm = ViewModelProvider(store, ProfileManagementViewModel.Factory(repository, installed, commands))
            .get(ProfileManagementViewModel::class.java)

        suspend fun await(predicate: (ProfileManagementUiState) -> Boolean): ProfileManagementUiState =
            withTimeout(10_000) { vm.uiState.first { it.loadFailed || predicate(it) } }.also {
                assertFalse("ViewModel could not open the synthetic database", it.loadFailed)
            }

        suspend fun feedback(message: ProfileMessage): ProfileFeedback =
            await { !it.busy && it.feedback?.message == message }.feedback!!

        suspend fun categories(categories: ProfileCategories): ProfileManagementUiState =
            await { state -> !state.busy && state.snapshot?.profiles?.singleOrNull()?.let { ProfileCategories.of(it) } == categories }

        suspend fun make(name: String, level: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL) =
            (repository.create(ProfileSettings(name, protectionLevel = level)) as ProfileWrite.Applied).profileId

        override fun close() = store.clear()
    }
}
