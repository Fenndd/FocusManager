package com.focusmanager.android.permissions

import android.os.Build
import com.focusmanager.android.R

/** A completed own-app observation. Null grant means unreadable, not denied. */
internal data class AppDetectionGrants(
    val api: Int,
    val usageAccess: Boolean?,
    val overlayAllowed: Boolean?,
) {
    val usageProblem: Int?
        get() = problem(usageAccess, R.string.permission_status_usage_missing)

    fun overlayProblem(accessibilityConnected: Boolean): Int? =
        if (api < Build.VERSION_CODES.Q || accessibilityConnected) null
        else problem(overlayAllowed, R.string.permission_status_overlay_missing)

    private fun problem(granted: Boolean?, missing: Int): Int? = when (granted) {
        true -> null
        false -> missing
        null -> R.string.permission_status_unknown
    }
}
