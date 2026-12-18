package com.focusmanager.android.permissions

import com.focusmanager.android.R
import com.focusmanager.android.enforcement.Detection
import com.focusmanager.android.profiles.data.ActiveProfileSet

internal data class PermissionStatusRow(val titleRes: Int, val detailRes: Int)

/** Localized text for one supplied diagnostic snapshot. No permission reads, actions or runtime verdict. */
internal object PermissionStatusPresentation {
    /** Active rule intent and permission observations are distinct; neither confirms that blocking works. */
    fun currentRows(activeSet: ActiveProfileSet?, observations: PermissionObservations): List<PermissionStatusRow> {
        val knownRules = activeSet?.takeUnless { it.hasUnsupportedSessions }?.let { set ->
            val profileIds = set.sessions.map { it.profileId }.toSet()
            val ruleIds = set.rules.map { it.profileId }.toSet()
            set.rules.takeIf { ruleIds == profileIds && it.size == ruleIds.size && profileIds.none(String::isBlank) }
        }
        val appUse = if (knownRules?.any { it.applications.isNotEmpty() } == true) FeatureUse.ACTIVE
            else FeatureUse.NOT_REQUESTED
        val websiteUse = if (knownRules?.any { it.websites.isNotEmpty() } == true) FeatureUse.ACTIVE
            else FeatureUse.NOT_REQUESTED
        return buildList {
            for (row in rows(AndroidCapabilityDiagnostics.evaluate(appUse, websiteUse, observations))) {
                add(if (knownRules == null && row.titleRes == R.string.permission_status_app) {
                    row.copy(detailRes = R.string.permission_status_active_rules_unknown)
                } else row)
                if (row.titleRes == R.string.permission_status_app && websiteUse == FeatureUse.NOT_REQUESTED) {
                    // Website filtering is unimplemented even if the current request is absent or unreadable.
                    add(PermissionStatusRow(R.string.permission_status_website, R.string.permission_status_website_unavailable))
                }
            }
        }
    }

    /** An explicit preview for app blocking, separate from actual active-session intent. */
    fun appPreparationRows(
        observations: PermissionObservations,
        appAccessibilityConnected: Boolean = false,
    ): List<PermissionStatusRow> =
        rows(AndroidCapabilityDiagnostics.evaluate(FeatureUse.CONFIGURED, FeatureUse.NOT_REQUESTED, observations))
            .filter {
                it.titleRes == R.string.permission_status_usage ||
                    (it.titleRes == R.string.permission_status_overlay && !appAccessibilityConnected)
            }

    fun rows(diagnostics: CapabilityDiagnostics): List<PermissionStatusRow> = buildList {
        add(PermissionStatusRow(R.string.permission_status_app, when (diagnostics.candidateDetector) {
            Detection.EMPTY -> R.string.permission_status_app_not_requested
            Detection.MISSING_USAGE -> R.string.permission_status_app_missing_usage
            Detection.MISSING_OVERLAY -> R.string.permission_status_app_missing_overlay
            Detection.USAGE, Detection.ACCESSIBILITY -> R.string.permission_status_app_candidate
            Detection.ACCESSIBILITY_SWITCHES_ONLY -> R.string.permission_status_app_switches_only
            null, Detection.AWAITING_DISPLAY, Detection.UNAVAILABLE -> R.string.permission_status_app_unknown
        }))

        if (diagnostics.appUse != FeatureUse.NOT_REQUESTED) {
            val usage = diagnostics.usageAccess
            prerequisiteRow(
                R.string.permission_status_usage,
                usage,
                R.string.permission_status_usage_missing,
            )?.let { add(it) }
            prerequisiteRow(
                R.string.permission_status_overlay,
                diagnostics.overlay,
                R.string.permission_status_overlay_missing,
                unknownRes = if (diagnostics.overlayGrantMissing) {
                    R.string.permission_status_overlay_conditionally_missing
                } else R.string.permission_status_unknown,
            )?.let { add(it) }
            val accessibilityDetail = when (diagnostics.appAccessibility) {
                AccessibilityStatus.NOT_NEEDED -> null
                AccessibilityStatus.NO_CONSENT -> R.string.permission_status_accessibility_no_consent
                AccessibilityStatus.DISCONNECTED -> R.string.permission_status_accessibility_disconnected
                AccessibilityStatus.CONNECTED -> R.string.permission_status_accessibility_connected
                AccessibilityStatus.UNKNOWN -> R.string.permission_status_unknown
            }
            accessibilityDetail?.let { add(PermissionStatusRow(R.string.permission_status_accessibility, it)) }
        }

        when (diagnostics.website) {
            WebsiteStatus.NOT_REQUESTED -> Unit
            WebsiteStatus.UNAVAILABLE -> add(PermissionStatusRow(
                R.string.permission_status_website, R.string.permission_status_website_unavailable,
            ))
        }

        add(PermissionStatusRow(R.string.permission_status_drawer, when (diagnostics.sessionNotificationDrawer) {
            Advisory.NO_KNOWN_RESTRICTION -> R.string.permission_status_drawer_no_known_restriction
            Advisory.RESTRICTED -> R.string.permission_status_drawer_restricted
            Advisory.UNKNOWN -> R.string.permission_status_drawer_unknown
        }))
        prerequisiteRow(
            R.string.permission_status_notification_permission,
            diagnostics.notifications.permission,
            R.string.permission_status_notification_permission_missing,
        )?.let { add(it) }
        diagnostics.notifications.appSetting?.let { appSetting ->
            add(notificationSetting(
                R.string.permission_status_notification_app_setting,
                appSetting,
                R.string.permission_status_notification_app_setting_off,
            ))
        }
        add(notificationSetting(
            R.string.permission_status_notification_channel,
            diagnostics.notifications.channel,
            R.string.permission_status_notification_channel_off,
        ))

        add(PermissionStatusRow(
            R.string.permission_status_battery, BatteryGuidance.statusDescription(diagnostics.batteryOptimization),
        ))
    }

    private fun prerequisiteRow(
        titleRes: Int,
        state: Prerequisite,
        missingRes: Int,
        unknownRes: Int = R.string.permission_status_unknown,
    ): PermissionStatusRow? =
        when (state) {
            Prerequisite.NOT_NEEDED -> null
            Prerequisite.AVAILABLE -> PermissionStatusRow(titleRes, R.string.permission_status_granted)
            Prerequisite.MISSING -> PermissionStatusRow(titleRes, missingRes)
            Prerequisite.UNKNOWN -> PermissionStatusRow(titleRes, unknownRes)
        }

    private fun notificationSetting(titleRes: Int, state: Advisory, offRes: Int) =
        PermissionStatusRow(titleRes, when (state) {
            Advisory.NO_KNOWN_RESTRICTION -> R.string.permission_status_notification_setting_on
            Advisory.RESTRICTED -> offRes
            Advisory.UNKNOWN -> R.string.permission_status_unknown
        })
}
