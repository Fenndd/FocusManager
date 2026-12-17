package com.focusmanager.android.enforcement

import android.content.Intent
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.apps.AppRuleMutationResult
import com.focusmanager.android.apps.DefaultFunction
import com.focusmanager.android.data.SessionStateRepository
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.profiles.data.AndroidStartupSelection
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.StartupProfileMode
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.service.SessionRecoveryReceiver
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = FocusManagerApplication::class)
class BootRecoveryTest {
    @Test
    fun recoveryIgnoresLegacyFlagAndExplicitStartupButRestoresTheExistingSet() = runTest {
        val app = ApplicationProvider.getApplicationContext<FocusManagerApplication>()
        val receiver = SessionRecoveryReceiver()
        val repo = app.profileRepository
        val system = shadowOf(app)
        system.clearStartedServices()
        try {
            // Old application data stays untouched; its active singleton never seeds new blocking.
            val legacy = SessionStateRepository(app.database.sessionStateDao())
            legacy.setSessionActive(true)
            val first = (repo.create(ProfileSettings("One", ProfileMode.ALLOWLIST)) as ProfileWrite.Applied).profileId
            val second = (repo.create(ProfileSettings("Two", ProfileMode.BLOCKLIST)) as ProfileWrite.Applied).profileId
            val createOnLaunch = AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(first))
            assertTrue(repo.setStartup(createOnLaunch))
            assertEquals(AppRuleMutationResult.Applied, app.appRuleRepository.setDefaultExceptionRemoved(DefaultFunction.CLOCK, true))
            repo.addSite(first, "one.example")
            repo.addSite(second, "two.example")
            receiver.recover(app)
            assertNull(system.nextStartedService)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertFalse(app.observeWebsiteRestrictions().first())

            val active = (repo.startProfiles(listOf(first, second)) as ProfileSessionStart.Applied).started
            receiver.onReceive(app, Intent(Intent.ACTION_TIME_CHANGED))
            assertNull(system.nextStartedService)
            receiver.recover(app)
            val intent = checkNotNull(system.nextStartedService)
            assertEquals(FocusSessionService::class.java.name, intent.component?.className)
            assertEquals(FocusSessionService.ACTION_START, intent.action)
            assertEquals(active.toSet(), repo.activeSet().sessions.toSet())
            assertEquals(AppRuleMutationResult.RejectedActive, app.appRuleRepository.setDefaultExceptionRemoved(DefaultFunction.CLOCK, false))
            assertTrue(app.observeWebsiteRestrictions().first())

            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(active[0].id))
            val remaining = repo.activeSet()
            assertEquals(listOf(active[1]), remaining.sessions)
            assertEquals(listOf(second), remaining.rules.map { it.profileId })
            assertTrue(ComposedProfileEnforcement(remaining, emptySet()).restrictsWebsites)
            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(active[1].id))
            receiver.recover(app)
            assertNull(system.nextStartedService)
            assertTrue(legacy.getState().isSessionActive)
            assertEquals(createOnLaunch, repo.snapshot().startup)
            assertTrue(app.database.appRuleDao().getDefaultExceptionStates().single().isRemoved)
        } finally {
            app.database.close()
        }
    }

    @Test
    fun recoveryPreservesUnsupportedRowsWithoutReenforcingThemOrDroppingNormalRules() = runTest {
        val app = ApplicationProvider.getApplicationContext<FocusManagerApplication>()
        val receiver = SessionRecoveryReceiver()
        val repo = app.profileRepository
        val system = shadowOf(app)
        system.clearStartedServices()
        try {
            val protected = (repo.create(
                ProfileSettings("Unsupported", ProfileMode.BLOCKLIST, protectionLevel = ProfileProtectionLevel.STRICT),
            ) as ProfileWrite.Applied).profileId
            val normal = (repo.create(ProfileSettings("Normal", ProfileMode.BLOCKLIST)) as ProfileWrite.Applied).profileId
            val unknown = (repo.create(ProfileSettings("Future", ProfileMode.BLOCKLIST)) as ProfileWrite.Applied).profileId
            repo.addSite(protected, "protected.example")
            repo.addSite(normal, "normal.example")
            repo.addSite(unknown, "future.example")
            val persisted = (repo.startProfiles(listOf(protected, unknown), ProfileSessionSource.AUTO_START) as ProfileSessionStart.Applied)
                .started
            app.database.openHelper.writableDatabase.execSQL(
                "UPDATE profiles SET schema_version = 99 WHERE profile_id = ?", arrayOf(unknown),
            )
            receiver.recover(app)
            assertNull(system.nextStartedService)
            assertTrue(repo.activeSet().hasUnsupportedSessions)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.hasActiveSessions())
            assertFalse(app.observeWebsiteRestrictions().first())

            val added = (repo.startNormalProfiles(listOf(normal)) as ProfileSessionStart.Applied).started.single()
            receiver.recover(app)
            assertNotNull(system.nextStartedService)
            val active = repo.activeSet()
            assertTrue(active.hasUnsupportedSessions)
            assertEquals(listOf(added), active.sessions)
            assertEquals(listOf(listOf("normal.example")), active.rules.map { it.websites })
            assertTrue(app.observeWebsiteRestrictions().first())

            assertEquals(ProfileCloseResult.ENDED, repo.endNormalSession(added.id))
            receiver.recover(app)
            assertNull(system.nextStartedService)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.activeSet().hasUnsupportedSessions)
            val raw = app.database.profileDao().sessions().map { it.id }.toSet()
            assertEquals(persisted.map { it.id }.toSet(), raw)
        } finally {
            app.database.close()
        }
    }
}
