package com.focusmanager.android.enforcement

import android.app.AppOpsManager
import android.app.usage.UsageEvents
import android.app.usage.UsageStatsManager
import android.content.Context
import android.os.Process
import android.os.SystemClock
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.service.AppDetectionService
import com.focusmanager.android.service.UsageReader
import com.focusmanager.android.service.detector
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import com.focusmanager.android.ui.blocking.BlockingActivity
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config
import org.robolectric.shadows.ShadowSettings

/** Exercise Android adapters offline. This is not a substitute for the API 26/29/36 device matrix. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class AndroidDetectionTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun grantingUsageAloneNeverOpensTheBackgroundLaunchGate() {
        val ops = shadowOf(checkNotNull(context.getSystemService(AppOpsManager::class.java)))
        ShadowSettings.setCanDrawOverlays(false)
        ops.setMode(AppOpsManager.OPSTR_GET_USAGE_STATS, Process.myUid(), context.packageName, AppOpsManager.MODE_IGNORED)
        assertEquals(Detection.MISSING_USAGE, context.detector(true))
        ops.setMode(AppOpsManager.OPSTR_GET_USAGE_STATS, Process.myUid(), context.packageName, AppOpsManager.MODE_ALLOWED)
        assertEquals(Detection.MISSING_OVERLAY, context.detector(true))
        ShadowSettings.setCanDrawOverlays(true)
        assertEquals(Detection.USAGE, context.detector(true))
        ShadowSettings.setCanDrawOverlays(false)
        assertEquals(Detection.MISSING_OVERLAY, context.detector(true))
    }

    @Test
    fun staleActivityIsDismissedWithoutALiveDenial() {
        val activity = Robolectric.buildActivity(BlockingActivity::class.java).create()
        assertTrue(activity.get().isFinishing)
        activity.destroy()
    }

    @Test
    fun disclosureDoesNotPretendThatAnOsServiceIsConnected() {
        assertFalse(AppDetectionService.consented(context))
        AppDetectionService.setConsent(context, true)
        assertTrue(AppDetectionService.consented(context))
        assertNull(AppDetectionService.connected)
        AppDetectionService.setConsent(context, false)
        assertFalse(AppDetectionService.consented(context))
    }

    @Suppress("DEPRECATION")
    @Test
    fun initialReadFindsAlreadyForegroundAppThenDropsAPausedPackage() {
        SystemClock.sleep(1_000)
        val usage = shadowOf(checkNotNull(context.getSystemService(UsageStatsManager::class.java)))
        usage.addEvent("org.game", System.currentTimeMillis() - 500, UsageEvents.Event.ACTIVITY_RESUMED)
        val reader = UsageReader(context)
        assertEquals("org.game", reader.read())
        SystemClock.sleep(250)
        usage.addEvent("org.game", System.currentTimeMillis() - 100, UsageEvents.Event.ACTIVITY_PAUSED)
        assertNull(reader.read())
    }
}
