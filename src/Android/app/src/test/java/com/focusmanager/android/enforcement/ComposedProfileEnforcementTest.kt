package com.focusmanager.android.enforcement

import android.app.Application
import android.app.usage.UsageEvents
import android.app.usage.UsageStatsManager
import android.content.Context
import android.os.SystemClock
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.profiles.data.ActiveProfileSession
import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.service.UsageReader
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ComposedProfileEnforcementTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val p1 = ProfileRules("one", ProfileMode.ALLOWLIST, listOf("org.editor", "org.chat"))
    private val p2 = ProfileRules("two", ProfileMode.ALLOWLIST, listOf("org.editor", "org.music"))
    private val blockChat = ProfileRules("bchat", ProfileMode.BLOCKLIST, listOf("org.chat"))
    private val blockEditor = ProfileRules("bedit", ProfileMode.BLOCKLIST, listOf("org.editor"))

    @Test
    fun effectivePolicyChecksTheAlreadyForegroundAppUsingTheProductionUsageReader() {
        val usage = shadowOf(checkNotNull(context.getSystemService(UsageStatsManager::class.java)))
        SystemClock.sleep(1_000)
        usage.addEvent("org.chat", System.currentTimeMillis() - 150, UsageEvents.Event.ACTIVITY_RESUMED)
        val foreground = UsageReader(context).read()
        assertEquals("org.chat", foreground)
        assertNull(policy(p1).denial(foreground))
        assertEquals(DenialReason.OUTSIDE_ALLOWLIST, policy(p1, p2).denial(foreground))
        assertEquals(DenialReason.BLOCKLIST, policy(p1, p2, blockChat).denial(foreground))
        assertNull(policy(blockEditor).denial(foreground)) // closing one profile recomputes from remaining
    }

    @Test
    fun activationReadsCurrentForegroundWhenAvailableWithoutClaimingAccessibilityCanReplay() {
        assertTrue(shouldReadUsage(Detection.ACCESSIBILITY, enteringSource = true))
        assertFalse(shouldReadUsage(Detection.ACCESSIBILITY, enteringSource = false))
        assertTrue(shouldReadUsage(Detection.USAGE, enteringSource = true))
        assertTrue(shouldReadUsage(Detection.USAGE, enteringSource = false))
        assertFalse(shouldReadUsage(Detection.ACCESSIBILITY_SWITCHES_ONLY, enteringSource = true))
        assertFalse(shouldReadUsage(Detection.MISSING_USAGE, enteringSource = true))
        assertFalse(shouldReadUsage(Detection.MISSING_OVERLAY, enteringSource = true))
    }

    @Test
    fun blocklistsUnionAndOrdinaryDefaultsNeverDefeatExplicitDenials() {
        val restrictive = policy(blockChat, blockEditor, defaults = setOf("org.chat"))
        assertEquals(DenialReason.BLOCKLIST, restrictive.denial("org.chat"))
        assertEquals(DenialReason.BLOCKLIST, restrictive.denial("org.editor"))
        assertNull(restrictive.denial("org.other"))
        assertNull(restrictive.denial("org.chat", protectedPackages = setOf("org.chat")))

        val excluded = "org.calc"
        assertNull(policy(p1, p2, defaults = setOf(excluded)).denial(excluded))
        assertEquals(DenialReason.OUTSIDE_ALLOWLIST, policy(p1, p2).denial(excluded))
        assertNull(policy(p1, p2).denial(excluded, protectedPackages = setOf(excluded)))
        assertNull(policy(p1, p2).denial(null))
    }

    @Test
    fun websiteCategoryIndependentOfAppCategoryAndEmptyListsDoNotRestrict() {
        val empty = policy(ProfileRules("empty", ProfileMode.ALLOWLIST))
        assertFalse(empty.restrictsApplications)
        assertFalse(empty.restrictsWebsites)
        assertNull(empty.denial("org.editor"))
        val siteOnly = policy(ProfileRules("sites", ProfileMode.BLOCKLIST, websites = listOf("example.com")))
        assertFalse(siteOnly.restrictsApplications)
        assertTrue(siteOnly.restrictsWebsites)
        assertNull(siteOnly.denial("org.editor"))
    }

    private fun policy(vararg profiles: ProfileRules, defaults: Set<String> = emptySet()): ComposedProfileEnforcement {
        val sessions = profiles.map { ActiveProfileSession("session-${it.profileId}", it.profileId, ProfileSessionSource.MANUAL, 1_000L) }
        return ComposedProfileEnforcement(ActiveProfileSet(sessions, profiles.toList()), defaults)
    }
}
