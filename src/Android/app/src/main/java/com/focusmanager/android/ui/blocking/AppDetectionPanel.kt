package com.focusmanager.android.ui.blocking

import android.content.ActivityNotFoundException
import android.content.Intent
import android.provider.Settings
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
import com.focusmanager.android.notifications.OwnBlockedNoticeSettings
import com.focusmanager.android.permissions.AndroidPermissionSnapshot
import com.focusmanager.android.permissions.AppDetectionGrants
import com.focusmanager.android.permissions.BatteryGuidancePanel
import com.focusmanager.android.permissions.StandardAppGrant
import com.focusmanager.android.permissions.openStandardAppGrantSettings
import com.focusmanager.android.service.AppDetectionService
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.service.message

/** Show only the composed app category, never an old baseline app list. */
@Composable
internal fun AppDetectionSummary(active: Boolean, hasAppRestrictions: Boolean? = null) {
    val running by FocusSessionService.detection.collectAsStateWithLifecycle()
    Text(stringResource(R.string.detection_title), style = MaterialTheme.typography.titleMedium)
    val status = when {
        hasAppRestrictions == false -> R.string.detection_empty
        active -> running?.message ?: R.string.detection_unavailable
        hasAppRestrictions == true -> R.string.detection_ready
        else -> null
    }
    status?.let { Text(stringResource(it)) }
}

/** Session controls and a separate battery advisory. Full permission onboarding remains separate (T115). */
@Composable
internal fun AppDetectionPanel() {
    val context = LocalContext.current
    val app = context.applicationContext as FocusManagerApplication
    var optedIn by remember { mutableStateOf(AppDetectionService.consented(app)) }
    var disclose by remember { mutableStateOf(false) }
    var unavailable by remember { mutableStateOf(false) }
    val snapshot = remember(app) { AndroidPermissionSnapshot.forApplication(app) }
    var grants by remember(snapshot) { mutableStateOf<AppDetectionGrants?>(null) }
    val connected by AppDetectionService.isConnected.collectAsStateWithLifecycle()
    LifecycleResumeEffect(snapshot) {
        grants = snapshot.captureDetectionGrants()
        onPauseOrDispose { grants = null }
    }

    fun openAccessibilitySettings() {
        val intent = Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)
        unavailable = try {
            context.startActivity(intent)
            false
        } catch (_: ActivityNotFoundException) {
            true
        } catch (_: SecurityException) {
            true
        }
    }

    grants?.usageProblem?.let { problem ->
        Text(stringResource(problem))
        Text(stringResource(R.string.usage_explanation))
        OutlinedButton(onClick = {
            unavailable = !openStandardAppGrantSettings(context, StandardAppGrant.USAGE_ACCESS)
        }) {
            Text(stringResource(R.string.usage_action))
        }
    }
    grants?.overlayProblem(connected)?.let { problem ->
        Text(stringResource(problem))
        Text(stringResource(R.string.overlay_explanation))
        OutlinedButton(onClick = {
            unavailable = !openStandardAppGrantSettings(context, StandardAppGrant.DISPLAY_OVER_APPS)
        }) {
            Text(stringResource(R.string.overlay_action))
        }
    }
    if (optedIn) {
        if (!connected) {
            Text(stringResource(R.string.detection_disconnected))
            OutlinedButton(onClick = ::openAccessibilitySettings) {
                Text(stringResource(R.string.detection_settings))
            }
        }
        TextButton(onClick = {
            AppDetectionService.setConsent(app, false)
            optedIn = false
        }) { Text(stringResource(R.string.detection_revoke)) }
    } else {
        OutlinedButton(onClick = { disclose = true }) { Text(stringResource(R.string.detection_optional)) }
    }
    if (unavailable) Text(stringResource(R.string.settings_unavailable))
    BatteryGuidancePanel(app)
    OwnBlockedNoticeSettings(app.ownBlockedNotices)
    if (disclose) {
        AlertDialog(
            onDismissRequest = { disclose = false },
            title = { Text(stringResource(R.string.detection_label)) },
            text = { Text(stringResource(R.string.detection_disclosure)) },
            confirmButton = {
                TextButton(onClick = {
                    AppDetectionService.setConsent(app, true)
                    optedIn = true
                    disclose = false
                    openAccessibilitySettings()
                }) { Text(stringResource(R.string.detection_authorize)) }
            },
            dismissButton = {
                TextButton(onClick = { disclose = false }) { Text(stringResource(R.string.detection_decline)) }
            },
        )
    }
}
