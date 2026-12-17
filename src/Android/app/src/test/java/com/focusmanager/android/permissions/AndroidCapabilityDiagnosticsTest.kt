package com.focusmanager.android.permissions

import com.focusmanager.android.enforcement.Detection
import com.focusmanager.android.permissions.AccessibilityStatus.CONNECTED
import com.focusmanager.android.permissions.AccessibilityStatus.DISCONNECTED
import com.focusmanager.android.permissions.AccessibilityStatus.NO_CONSENT
import com.focusmanager.android.permissions.Advisory.NO_KNOWN_RESTRICTION
import com.focusmanager.android.permissions.Advisory.RESTRICTED
import com.focusmanager.android.permissions.FeatureUse.ACTIVE
import com.focusmanager.android.permissions.FeatureUse.CONFIGURED
import com.focusmanager.android.permissions.FeatureUse.NOT_REQUESTED
import com.focusmanager.android.permissions.Prerequisite.AVAILABLE
import com.focusmanager.android.permissions.Prerequisite.MISSING
import com.focusmanager.android.permissions.Prerequisite.NOT_NEEDED
import org.junit.Assert.*
import org.junit.Test

class AndroidCapabilityDiagnosticsTest {
    private val apis = listOf(26, 29, 33, 36)
    private val known = listOf(false, true)

    @Test
    fun completeObservationsFollowT111AcrossApisConsentAndForegroundDemand() {
        for (api in apis) for (appUse in FeatureUse.entries) {
            for (consent in known) for (connected in known) for (usage in known) for (overlay in known) {
                val facts = PermissionObservations(
                    api, usage, overlay, appAccessibilityConsent = consent, appAccessibilityConnected = connected,
                )
                val diagnosis = AndroidCapabilityDiagnostics.evaluate(appUse, NOT_REQUESTED, facts)
                val eligibleAccessibility = consent && connected
                assertEquals(Detection.choose(appUse != NOT_REQUESTED, eligibleAccessibility, usage, api, overlay),
                    diagnosis.candidateDetector)
                assertEquals(appUse, diagnosis.appUse)
            }
        }
    }

    @Test
    fun partialObservationsOnlyReturnAChoiceSharedByEveryCompatibleFullyKnownSnapshot() {
        val unknownOrKnown = listOf(null, false, true)
        val allAssignments = (0 until 16).map { bits -> (0 until 4).map { (bits and (1 shl it)) != 0 } }
        for (api in apis) for (demand in FeatureUse.entries) {
            for (consent in unknownOrKnown) for (connected in unknownOrKnown) {
                for (usage in unknownOrKnown) for (overlay in unknownOrKnown) {
                    val raw = listOf(consent, connected, usage, overlay)
                    val candidates = allAssignments.filter { assignment ->
                        raw.zip(assignment).all { (observed, expected) -> observed == null || observed == expected }
                    }.map { (c, a, u, o) ->
                        Detection.choose(demand != NOT_REQUESTED, c && a, u, api, o)
                    }.distinct()

                    val facts = PermissionObservations(api, usage, overlay, consent, connected)
                    assertEquals(
                        "API $api; $demand; observations=$raw",
                        candidates.singleOrNull(),
                        AndroidCapabilityDiagnostics.evaluate(demand, NOT_REQUESTED, facts).candidateDetector,
                    )
                }
            }
        }
    }

    @Test
    fun api26DoesNotNeedOverlayButApi29AndLaterDistinguishBothMissingPrerequisites() {
        for (api in apis) {
            val absent = PermissionObservations(api, false, false, false, false)
            val both = map(absent)
            assertEquals(Detection.MISSING_USAGE, both.candidateDetector)
            assertEquals(MISSING, both.usageAccess)
            assertEquals(if (api == 26) NOT_NEEDED else MISSING, both.overlay)
            val usageOnly = map(absent.copy(usageAccess = true))
            assertEquals(AVAILABLE, usageOnly.usageAccess)
            assertEquals(if (api == 26) Detection.USAGE else Detection.MISSING_OVERLAY, usageOnly.candidateDetector)
            assertEquals(Detection.USAGE, map(absent.copy(usageAccess = true, overlayAllowed = true)).candidateDetector)
        }
    }

    @Test
    fun connectedAccessibilityRequiresSeparateConsentAndCanOnlyObserveSwitchesWithoutUsage() {
        for (api in apis) {
            val facts = PermissionObservations(api, false, false, true, true)
            val subscribed = map(facts)
            assertEquals(CONNECTED, subscribed.appAccessibility)
            assertEquals(Detection.ACCESSIBILITY_SWITCHES_ONLY, subscribed.candidateDetector)
            assertEquals(MISSING, subscribed.usageAccess)
            assertEquals(NOT_NEEDED, subscribed.overlay)
            assertEquals(Detection.ACCESSIBILITY, map(facts.copy(usageAccess = true)).candidateDetector)

            val revoked = map(facts.copy(appAccessibilityConsent = false))
            assertEquals(NO_CONSENT, revoked.appAccessibility)
            assertEquals(Detection.MISSING_USAGE, revoked.candidateDetector)

            val disconnected = map(facts.copy(appAccessibilityConnected = false))
            assertEquals(DISCONNECTED, disconnected.appAccessibility)
            assertEquals(Detection.MISSING_USAGE, disconnected.candidateDetector)
        }
    }

    @Test
    fun unknownObservationsNeverChooseAnUnprovedRouteOrBecomeDenials() {
        for (api in apis) {
            val unknown = map(PermissionObservations(api))
            assertNull(unknown.candidateDetector)
            assertEquals(Prerequisite.UNKNOWN, unknown.usageAccess)
            assertEquals(if (api == 26) NOT_NEEDED else Prerequisite.UNKNOWN, unknown.overlay)
            assertEquals(AccessibilityStatus.UNKNOWN, unknown.appAccessibility)

            val unknownUsage = map(PermissionObservations(api, overlayAllowed = true,
                appAccessibilityConsent = true, appAccessibilityConnected = true))
            assertNull(unknownUsage.candidateDetector)
            assertEquals(NOT_NEEDED, unknownUsage.overlay)

            val noConsent = map(PermissionObservations(api, usageAccess = true, overlayAllowed = true,
                appAccessibilityConsent = false))
            assertEquals(Detection.USAGE, noConsent.candidateDetector)
            assertEquals(NO_CONSENT, noConsent.appAccessibility)

            val noConnection = map(PermissionObservations(api, usageAccess = true, overlayAllowed = true,
                appAccessibilityConnected = false))
            assertEquals(Detection.USAGE, noConnection.candidateDetector)
            assertEquals(AccessibilityStatus.UNKNOWN, noConnection.appAccessibility)
        }
    }

    @Test
    fun onlyARelevantUnknownOverlayHoldsBackTheCandidate() {
        for (api in apis) {
            val facts = PermissionObservations(api, usageAccess = true, appAccessibilityConsent = false)
            val result = map(facts)
            assertEquals(if (api == 26) Detection.USAGE else null, result.candidateDetector)
            assertEquals(if (api == 26) NOT_NEEDED else Prerequisite.UNKNOWN, result.overlay)
        }
    }

    @Test
    fun notificationRulesBelow33AreDistinctFromRuntimeGrantOn33AndAbove() {
        for (api in apis) {
            val visible = PermissionObservations(api, notificationsEnabled = true, sessionNotificationChannelEnabled = true)
            assertEquals(if (api < 33) NO_KNOWN_RESTRICTION else Advisory.UNKNOWN, map(visible).sessionNotificationDrawer)
            val allowed = visible.copy(notificationPermission = true)
            assertEquals(NO_KNOWN_RESTRICTION, map(allowed).sessionNotificationDrawer)
            val denied = visible.copy(notificationPermission = false)
            assertEquals(if (api < 33) NO_KNOWN_RESTRICTION else RESTRICTED, map(denied).sessionNotificationDrawer)
            val appOff = map(allowed.copy(notificationsEnabled = false))
            assertEquals(if (api < 33) RESTRICTED else NO_KNOWN_RESTRICTION, appOff.sessionNotificationDrawer)
            assertEquals(if (api < 33) RESTRICTED else null, appOff.notifications.appSetting)
            assertEquals(RESTRICTED, map(allowed.copy(sessionNotificationChannelEnabled = false)).sessionNotificationDrawer)
            assertEquals(Advisory.UNKNOWN, map(allowed.copy(sessionNotificationChannelEnabled = null)).sessionNotificationDrawer)
        }
    }

    @Test
    fun batteryAndNotificationWarningsNeverChangeAppDetection() {
        val observation = PermissionObservations(36, true, true, false, false, true, true, true, true)
        val good = map(observation)
        val warnings = map(observation.copy(notificationPermission = false, batteryOptimizationExempt = false))
        val unknown = map(observation.copy(batteryOptimizationExempt = null))
        assertEquals(Detection.USAGE, good.candidateDetector)
        assertEquals(NO_KNOWN_RESTRICTION, good.batteryOptimization)
        assertEquals(Advisory.UNKNOWN, unknown.batteryOptimization)
        assertEquals(
            good.copy(
                notifications = good.notifications.copy(permission = MISSING),
                batteryOptimization = RESTRICTED,
            ),
            warnings,
        )
    }

    @Test
    fun configuredAndActiveRequestsNeverImplyWebsiteProtectionOrLiveAppAcknowledgement() {
        val facts = PermissionObservations(36, true, true, true, true, true, true, true, true)
        val unused = AndroidCapabilityDiagnostics.evaluate(NOT_REQUESTED, NOT_REQUESTED, facts)
        assertEquals(Detection.EMPTY, unused.candidateDetector)
        assertEquals(NOT_NEEDED, unused.usageAccess)
        assertEquals(NOT_NEEDED, unused.overlay)
        assertEquals(AccessibilityStatus.NOT_NEEDED, unused.appAccessibility)
        assertEquals(WebsiteStatus.NOT_REQUESTED, unused.website)
        for (demand in listOf(CONFIGURED, ACTIVE)) {
            val result = AndroidCapabilityDiagnostics.evaluate(demand, demand, facts)
            assertEquals(demand, result.appUse)
            assertEquals(demand, result.websiteUse)
            assertEquals(Detection.ACCESSIBILITY, result.candidateDetector)
            assertEquals(WebsiteStatus.UNAVAILABLE, result.website)
        }
    }

    private fun map(facts: PermissionObservations) = AndroidCapabilityDiagnostics.evaluate(ACTIVE, NOT_REQUESTED, facts)
}
