package com.focusmanager.android.enforcement

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class DetectionTest {
    @Test
    fun pre29NeedsUsageButNoOverlay() {
        assertEquals(Detection.USAGE, Detection.choose(true, false, true, 26, false))
        assertEquals(Detection.MISSING_USAGE, Detection.choose(true, false, false, 26, true))
    }

    @Test
    fun accessibilityDisconnectAlwaysRechecksBothBaselineGrants() {
        for (sdk in listOf(29, 36)) {
            assertEquals(Detection.ACCESSIBILITY_SWITCHES_ONLY, Detection.choose(true, true, false, sdk, false))
            assertEquals(Detection.ACCESSIBILITY, Detection.choose(true, true, true, sdk, false))
            assertEquals(Detection.MISSING_USAGE, Detection.choose(true, false, false, sdk, false))
            assertEquals(Detection.MISSING_OVERLAY, Detection.choose(true, false, true, sdk, false))
            assertEquals(Detection.USAGE, Detection.choose(true, false, true, sdk, true))
            assertEquals(Detection.EMPTY, Detection.choose(false, true, true, sdk, true))
        }
    }

    @Test
    fun noBaselineLaunchWhenARequiredGrantIsAbsent() {
        val choices = listOf(false, true)
        for (api in listOf(26, 28, 29, 34, 36)) {
            for (usage in choices) for (overlay in choices) {
                val needsOverlay = api >= 29
                val source = Detection.choose(true, false, usage, api, overlay)
                assertEquals(usage && (!needsOverlay || overlay), source == Detection.USAGE)
                assertEquals(Detection.EMPTY, Detection.choose(false, false, usage, api, overlay))
            }
        }
    }

    @Test
    fun foregroundAtActivationIsNotExemptAndExitedAppsCannotBeReplayed() {
        val tracker = ForegroundApp()
        tracker.resume("org.first")
        assertEquals("org.first", tracker.current)
        tracker.resume("org.second")
        tracker.pause("org.first")
        assertEquals("org.second", tracker.current)
        tracker.pause("org.second")
        assertNull(tracker.current)
        tracker.resume("org.third")
        tracker.clear()
        assertNull(tracker.current)
    }
}
