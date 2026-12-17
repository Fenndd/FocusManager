package com.focusmanager.android.permissions

import com.focusmanager.android.R
import com.focusmanager.android.permissions.FeatureUse.ACTIVE
import com.focusmanager.android.permissions.FeatureUse.CONFIGURED
import com.focusmanager.android.permissions.FeatureUse.NOT_REQUESTED
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Test

class PermissionStatusPresentationTest {
    @Test
    fun revokingUsageAndOverlayShowsBothMissingWithoutWaitingForASecondSnapshot() {
        for (api in listOf(26, 29, 33, 36)) {
            val granted = status(permissionFacts(api))
            val denied = status(permissionFacts(api).copy(usageAccess = false, overlayAllowed = false))
            assertEquals(R.string.permission_status_app_candidate, granted[R.string.permission_status_app])
            assertEquals(R.string.permission_status_app_missing_usage, denied[R.string.permission_status_app])
            assertEquals(R.string.permission_status_usage_missing, denied[R.string.permission_status_usage])
            if (api == 26) {
                assertFalse(denied.containsKey(R.string.permission_status_overlay))
            } else {
                assertEquals(R.string.permission_status_overlay_missing, denied[R.string.permission_status_overlay])
                val usageRestored = status(permissionFacts(api).copy(overlayAllowed = false))
                assertEquals(R.string.permission_status_app_missing_overlay, usageRestored[R.string.permission_status_app])
            }
            assertEquals(granted, status(permissionFacts(api)))
        }
    }

    @Test
    fun deniedOverlayWithUncertainNeedIsNotMistakenForAnUnknownGrantOrDefiniteLoss() {
        val conditional = permissionFacts(29).copy(
            appAccessibilityConsent = null, appAccessibilityConnected = null, overlayAllowed = false,
        )
        val knownGrant = status(conditional)
        val unknownGrant = status(conditional.copy(overlayAllowed = null))
        assertEquals(R.string.permission_status_app_unknown, knownGrant[R.string.permission_status_app])
        assertEquals(R.string.permission_status_overlay_conditionally_missing, knownGrant[R.string.permission_status_overlay])
        assertEquals(R.string.permission_status_unknown, unknownGrant[R.string.permission_status_overlay])
        val accessibilityConnected = status(conditional.copy(appAccessibilityConsent = true, appAccessibilityConnected = true))
        assertFalse(accessibilityConnected.containsKey(R.string.permission_status_overlay))
    }

    @Test
    fun accessibilitySwitchesOnlyDoesNotBecomeLiveOrEnableWebsitesEvenForAnActiveRequest() {
        val consented = permissionFacts(36).copy(
            usageAccess = false, overlayAllowed = false, appAccessibilityConsent = true, appAccessibilityConnected = true,
        )
        val limited = status(consented, app = CONFIGURED, web = CONFIGURED)
        assertEquals(limited, status(consented, app = ACTIVE, web = ACTIVE))
        assertEquals(R.string.permission_status_app_switches_only, limited[R.string.permission_status_app])
        assertEquals(R.string.permission_status_usage_missing, limited[R.string.permission_status_usage])
        assertEquals(R.string.permission_status_accessibility_connected, limited[R.string.permission_status_accessibility])
        assertEquals(R.string.permission_status_website_unavailable, limited[R.string.permission_status_website])
        assertFalse(limited.containsKey(R.string.permission_status_overlay))

        val restored = status(consented.copy(usageAccess = true))
        assertEquals(R.string.permission_status_app_candidate, restored[R.string.permission_status_app])
        val noApps = status(consented, app = NOT_REQUESTED, web = ACTIVE)
        assertEquals(R.string.permission_status_app_not_requested, noApps[R.string.permission_status_app])
        assertFalse(noApps.containsKey(R.string.permission_status_usage))
        assertFalse(noApps.containsKey(R.string.permission_status_accessibility))
        assertEquals(R.string.permission_status_website_unavailable, noApps[R.string.permission_status_website])
        assertFalse(status(consented, web = NOT_REQUESTED).containsKey(R.string.permission_status_website))
    }

    @Test
    fun missingAppConsentDisconnectedAndUnknownAreDifferentWithoutRemovingTheKnownFallback() {
        val connected = permissionFacts(29).copy(appAccessibilityConnected = true)
        val noConsent = status(connected)
        val disconnected = status(connected.copy(appAccessibilityConsent = true, appAccessibilityConnected = false))
        val unknown = status(connected.copy(appAccessibilityConsent = null))
        assertEquals(R.string.permission_status_accessibility_no_consent, noConsent[R.string.permission_status_accessibility])
        assertEquals(R.string.permission_status_accessibility_disconnected, disconnected[R.string.permission_status_accessibility])
        assertEquals(R.string.permission_status_unknown, unknown[R.string.permission_status_accessibility])
        assertEquals(R.string.permission_status_app_candidate, noConsent[R.string.permission_status_app])
        assertEquals(noConsent[R.string.permission_status_app], disconnected[R.string.permission_status_app])
        // The outcome could be a UsageStats or an Accessibility candidate, not a confirmed active route.
        assertEquals(R.string.permission_status_app_unknown, unknown[R.string.permission_status_app])
    }

    @Test
    fun drawerStatusSeparatesPermissionAppAndChannelWithoutAscribingUnobservedDenial() {
        for (api in listOf(26, 29, 33, 36)) {
            val initial = permissionFacts(api)
            val denial = status(initial.copy(notificationPermission = false))
            val appOff = status(initial.copy(notificationsEnabled = false))
            val unknownWithAppOff = status(initial.copy(notificationPermission = null, notificationsEnabled = false))
            val allOff = status(initial.copy(
                notificationPermission = false, notificationsEnabled = false, sessionNotificationChannelEnabled = false,
            ))
            assertEquals(R.string.permission_status_notification_channel_off, allOff[R.string.permission_status_notification_channel])
            assertEquals(R.string.permission_status_drawer_restricted, allOff[R.string.permission_status_drawer])
            if (api < 33) {
                assertEquals(R.string.permission_status_notification_app_setting_off, allOff[R.string.permission_status_notification_app_setting])
                assertEquals(R.string.permission_status_drawer_restricted, unknownWithAppOff[R.string.permission_status_drawer])
                assertFalse(denial.containsKey(R.string.permission_status_notification_permission))
                assertEquals(R.string.permission_status_drawer_no_known_restriction, denial[R.string.permission_status_drawer])
            } else {
                assertFalse(allOff.containsKey(R.string.permission_status_notification_app_setting))
                assertEquals(R.string.permission_status_notification_permission_missing, denial[R.string.permission_status_notification_permission])
                assertEquals(R.string.permission_status_drawer_restricted, denial[R.string.permission_status_drawer])
                assertEquals(R.string.permission_status_granted, appOff[R.string.permission_status_notification_permission])
                assertEquals(R.string.permission_status_drawer_no_known_restriction, appOff[R.string.permission_status_drawer])
                assertEquals(R.string.permission_status_drawer_unknown, unknownWithAppOff[R.string.permission_status_drawer])
                assertEquals(R.string.permission_status_unknown, unknownWithAppOff[R.string.permission_status_notification_permission])
            }
        }
    }

    @Test
    fun notificationAndBatteryAdvisoriesDoNotChangeCandidateOrStrictlyDenyUnknownFacts() {
        val base = permissionFacts(36)
        val initial = status(base)
        val unknown = status(base.copy(batteryOptimizationExempt = null, sessionNotificationChannelEnabled = null))
        val restricted = status(base.copy(batteryOptimizationExempt = false, notificationPermission = false))
        assertEquals(R.string.permission_status_drawer_unknown, unknown[R.string.permission_status_drawer])
        assertEquals(R.string.permission_status_battery_unknown, unknown[R.string.permission_status_battery])
        assertEquals(R.string.permission_status_battery_restricted, restricted[R.string.permission_status_battery])
        assertNotEquals(initial[R.string.permission_status_battery], restricted[R.string.permission_status_battery])
        assertEquals(initial[R.string.permission_status_app], restricted[R.string.permission_status_app])
        assertEquals(initial[R.string.permission_status_app], unknown[R.string.permission_status_app])
    }

    private fun status(facts: PermissionObservations, app: FeatureUse = ACTIVE, web: FeatureUse = ACTIVE): Map<Int, Int> {
        val rows = PermissionStatusPresentation.rows(AndroidCapabilityDiagnostics.evaluate(app, web, facts))
        val indexed = rows.associate { it.titleRes to it.detailRes }
        assertEquals("Each heading can appear only once", rows.size, indexed.size)
        return indexed
    }
}

internal fun permissionFacts(api: Int) = PermissionObservations(
    api = api,
    usageAccess = true,
    overlayAllowed = true,
    appAccessibilityConsent = false,
    appAccessibilityConnected = false,
    notificationPermission = true,
    notificationsEnabled = true,
    sessionNotificationChannelEnabled = true,
    batteryOptimizationExempt = true,
)
