package com.focusmanager.android.permissions

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Settings
import com.focusmanager.android.R
import com.focusmanager.android.service.FocusSessionService

internal enum class SessionNotificationSettings(
    val reviewLabel: Int,
    val guidance: Int,
) {
    APP(
        R.string.permission_notification_review_app,
        R.string.permission_notification_app_guidance,
    ),
    SESSION_CHANNEL(
        R.string.permission_notification_review_session_channel,
        R.string.permission_notification_session_channel_guidance,
    ),
}

/** Optional API 33+ guidance only; neither notification setting gates app blocking. */
internal fun sessionNotificationSettingsStep(observations: PermissionObservations?): SessionNotificationSettings? {
    if (observations == null || observations.api < Build.VERSION_CODES.TIRAMISU) return null
    if (observations.notificationPermission != true) return SessionNotificationSettings.APP
    // An unobserved (including absent) channel is not a denied one, and cannot be configured here.
    return if (observations.sessionNotificationChannelEnabled == false) {
        SessionNotificationSettings.SESSION_CHANNEL
    } else null
}

/** Targets only this app or its existing session status channel; never the blocked-notice channel. */
internal fun SessionNotificationSettings.settingsIntent(context: Context): Intent {
    val action = when (this) {
        SessionNotificationSettings.APP -> Settings.ACTION_APP_NOTIFICATION_SETTINGS
        SessionNotificationSettings.SESSION_CHANNEL -> Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS
    }
    return Intent(action).apply {
        putExtra(Settings.EXTRA_APP_PACKAGE, context.applicationContext.packageName)
        if (this@settingsIntent == SessionNotificationSettings.SESSION_CHANNEL) {
            putExtra(Settings.EXTRA_CHANNEL_ID, FocusSessionService.CHANNEL_ID)
        }
    }
}

/** Intent navigation after an explicit click. No request for a grant or channel creation. */
internal fun openSessionNotificationSettings(context: Context, step: SessionNotificationSettings): Boolean {
    if (Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU) return false
    return try {
        context.startActivity(step.settingsIntent(context))
        true
    } catch (_: ActivityNotFoundException) {
        false
    } catch (_: SecurityException) {
        false
    }
}
