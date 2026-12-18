package com.focusmanager.android.permissions

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Settings
import androidx.core.net.toUri
import com.focusmanager.android.R

internal enum class StandardAppGrant(val reviewLabel: Int) {
    USAGE_ACCESS(R.string.usage_action),
    DISPLAY_OVER_APPS(R.string.overlay_action),
}

/** The next step in the optional standard-route guide, not proof of enforcement. */
internal fun nextAppPreparationSettings(
    observations: PermissionObservations?,
    appAccessibilityConnected: Boolean,
): StandardAppGrant? {
    if (observations == null) return null // Still observing; do not treat it as a missing grant.
    if (observations.usageAccess != true) return StandardAppGrant.USAGE_ACCESS
    return if (
        observations.api >= Build.VERSION_CODES.Q &&
        !appAccessibilityConnected &&
        observations.overlayAllowed != true
    ) StandardAppGrant.DISPLAY_OVER_APPS else null
}

/** Fixed Settings targets shared with Home. No caller-supplied action or package. */
internal fun StandardAppGrant.settingsIntent(context: Context): Intent = when (this) {
    StandardAppGrant.USAGE_ACCESS -> Intent(Settings.ACTION_USAGE_ACCESS_SETTINGS)
    StandardAppGrant.DISPLAY_OVER_APPS -> Intent(
        Settings.ACTION_MANAGE_OVERLAY_PERMISSION,
        ("package:" + context.applicationContext.packageName).toUri(),
    )
}

/** Call exclusively from a user click; Android and the user still own all grants. */
internal fun openStandardAppGrantSettings(context: Context, grant: StandardAppGrant): Boolean {
    if (grant == StandardAppGrant.DISPLAY_OVER_APPS && Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return false
    return try {
        context.startActivity(grant.settingsIntent(context))
        true
    } catch (_: ActivityNotFoundException) {
        false
    } catch (_: SecurityException) {
        false
    }
}
