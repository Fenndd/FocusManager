package com.focusmanager.android.permissions

import com.focusmanager.android.enforcement.Detection

/** Intent only. ACTIVE refers to a requested session, not acknowledgement of protection. */
internal enum class FeatureUse { NOT_REQUESTED, CONFIGURED, ACTIVE }

internal enum class Prerequisite { NOT_NEEDED, AVAILABLE, MISSING, UNKNOWN }

internal enum class AccessibilityStatus { NOT_NEEDED, NO_CONSENT, DISCONNECTED, CONNECTED, UNKNOWN }

internal enum class WebsiteStatus { NOT_REQUESTED, UNAVAILABLE }

internal enum class Advisory { NO_KNOWN_RESTRICTION, RESTRICTED, UNKNOWN }

/** Null observations mean evidence is unavailable, not that a permission was denied. */
internal data class PermissionObservations(
    val api: Int,
    val usageAccess: Boolean? = null,
    val overlayAllowed: Boolean? = null,
    val appAccessibilityConsent: Boolean? = null,
    val appAccessibilityConnected: Boolean? = null,
    val notificationPermission: Boolean? = null,
    val notificationsEnabled: Boolean? = null,
    val sessionNotificationChannelEnabled: Boolean? = null,
    val batteryOptimizationExempt: Boolean? = null,
)

/** Known reasons behind the drawer advisory. They never alter app detection or grant permission. */
internal data class NotificationDrawerDiagnostics(
    val permission: Prerequisite,
    /** No independent app-wide setting on API 33+, where it is represented by the permission. */
    val appSetting: Advisory?,
    val channel: Advisory,
) {
    val advisory: Advisory
        get() = when {
            permission == Prerequisite.MISSING || appSetting == Advisory.RESTRICTED ||
                channel == Advisory.RESTRICTED -> Advisory.RESTRICTED
            permission == Prerequisite.UNKNOWN || appSetting == Advisory.UNKNOWN ||
                channel == Advisory.UNKNOWN -> Advisory.UNKNOWN
            else -> Advisory.NO_KNOWN_RESTRICTION
        }
}

internal data class CapabilityDiagnostics(
    val appUse: FeatureUse,
    /** A possible detector, not runtime acknowledgement. Null means the detector is unknown. */
    val candidateDetector: Detection?,
    val usageAccess: Prerequisite,
    val overlay: Prerequisite,
    /** A known negative grant can coincide with uncertainty about whether the fallback is needed. */
    val overlayGrantMissing: Boolean,
    val appAccessibility: AccessibilityStatus,
    val websiteUse: FeatureUse,
    val website: WebsiteStatus,
    val notifications: NotificationDrawerDiagnostics,
    val batteryOptimization: Advisory,
) {
    val sessionNotificationDrawer: Advisory get() = notifications.advisory
}

/** AND-004/AND-007 pure mapping. No platform reads, prompts, device actions or runtime status. */
internal object AndroidCapabilityDiagnostics {
    fun evaluate(
        appUse: FeatureUse,
        websiteUse: FeatureUse,
        observations: PermissionObservations,
    ): CapabilityDiagnostics {
        require(observations.api >= 26) { "Android API 26 or higher is required" }

        val appRequested = appUse != FeatureUse.NOT_REQUESTED
        val accessibility = allKnown(observations.appAccessibilityConsent, observations.appAccessibilityConnected)
        val candidate = if (!appRequested) {
            Detection.EMPTY
        } else {
            // Complete the unknown observations both ways. Use T111's policy, and report a
            // candidate only if every possible observation would choose the same detector.
            val possible = buildSet {
                for (a11y in accessibility.possibilities()) {
                    for (usage in observations.usageAccess.possibilities()) {
                        for (overlay in observations.overlayAllowed.possibilities()) {
                            add(Detection.choose(true, a11y, usage, observations.api, overlay))
                        }
                    }
                }
            }
            possible.singleOrNull()
        }
        val overlay = when {
            !appRequested || observations.api < 29 || accessibility == true -> Prerequisite.NOT_NEEDED
            observations.overlayAllowed == true -> Prerequisite.AVAILABLE
            accessibility == null -> Prerequisite.UNKNOWN
            else -> observations.overlayAllowed.asPrerequisite()
        }
        val appAccessibility = when {
            !appRequested -> AccessibilityStatus.NOT_NEEDED
            observations.appAccessibilityConsent == false -> AccessibilityStatus.NO_CONSENT
            observations.appAccessibilityConsent == null -> AccessibilityStatus.UNKNOWN
            accessibility == true -> AccessibilityStatus.CONNECTED
            accessibility == false -> AccessibilityStatus.DISCONNECTED
            else -> AccessibilityStatus.UNKNOWN
        }

        return CapabilityDiagnostics(
            appUse = appUse,
            candidateDetector = candidate,
            usageAccess = if (appRequested) observations.usageAccess.asPrerequisite() else Prerequisite.NOT_NEEDED,
            overlay = overlay,
            overlayGrantMissing = overlay != Prerequisite.NOT_NEEDED && observations.overlayAllowed == false,
            appAccessibility = appAccessibility,
            websiteUse = websiteUse,
            website = if (websiteUse == FeatureUse.NOT_REQUESTED) {
                WebsiteStatus.NOT_REQUESTED
            } else {
                // App-switch Accessibility is not consent or evidence for T114 website filtering.
                WebsiteStatus.UNAVAILABLE
            },
            notifications = NotificationDrawerDiagnostics(
                permission = if (observations.api < 33) Prerequisite.NOT_NEEDED else
                    observations.notificationPermission.asPrerequisite(),
                appSetting = if (observations.api < 33) observations.notificationsEnabled.asAdvisory() else null,
                channel = observations.sessionNotificationChannelEnabled.asAdvisory(),
            ),
            batteryOptimization = observations.batteryOptimizationExempt.asAdvisory(),
        )
    }

    private fun allKnown(vararg facts: Boolean?): Boolean? = when {
        facts.any { it == false } -> false
        facts.all { it == true } -> true
        else -> null
    }

    private fun Boolean?.possibilities(): List<Boolean> = if (this == null) listOf(false, true) else listOf(this)

    private fun Boolean?.asPrerequisite(): Prerequisite = when (this) {
        true -> Prerequisite.AVAILABLE
        false -> Prerequisite.MISSING
        null -> Prerequisite.UNKNOWN
    }

    private fun Boolean?.asAdvisory(): Advisory = when (this) {
        true -> Advisory.NO_KNOWN_RESTRICTION
        false -> Advisory.RESTRICTED
        null -> Advisory.UNKNOWN
    }
}
