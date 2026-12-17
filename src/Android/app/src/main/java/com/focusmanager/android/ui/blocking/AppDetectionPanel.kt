package com.focusmanager.android.ui.blocking

import android.content.ActivityNotFoundException
import android.content.Intent
import android.os.Build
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
import androidx.core.net.toUri
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
import com.focusmanager.android.service.AppDetectionService
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.service.hasUsageAccess
import com.focusmanager.android.service.message
import kotlinx.coroutines.flow.map

/** Keep empty-list warnings and degraded protection next to the switch, above navigation. */
@Composable
internal fun AppDetectionSummary(active: Boolean) {
    val context = LocalContext.current
    val app = context.applicationContext as FocusManagerApplication
    val count by remember(app) {
        app.appRuleRepository.observeRules().map { it.packages.size }
    }.collectAsStateWithLifecycle(initialValue = -1)
    val running by FocusSessionService.detection.collectAsStateWithLifecycle()
    Text(stringResource(R.string.detection_title), style = MaterialTheme.typography.titleMedium)
    if (count >= 0) {
        val status = when {
            count == 0 -> R.string.detection_empty
            active -> running?.message ?: R.string.detection_unavailable
            else -> R.string.detection_ready
        }
        Text(stringResource(status))
    }
}

/** Session controls only. Full permission onboarding remains separate (T115). */
@Composable
internal fun AppDetectionPanel() {
    val context = LocalContext.current
    val app = context.applicationContext as FocusManagerApplication
    var optedIn by remember { mutableStateOf(AppDetectionService.consented(app)) }
    var disclose by remember { mutableStateOf(false) }
    var unavailable by remember { mutableStateOf(false) }
    var usage by remember { mutableStateOf(false) }
    var overlay by remember { mutableStateOf(false) }
    val connected by AppDetectionService.isConnected.collectAsStateWithLifecycle()
    LifecycleResumeEffect(Unit) {
        usage = app.hasUsageAccess()
        overlay = Settings.canDrawOverlays(app)
        onPauseOrDispose { }
    }

    fun open(action: String, packageOnly: Boolean = false) {
        val intent = Intent(action)
        if (packageOnly) intent.data = ("package:" + app.packageName).toUri()
        unavailable = try {
            context.startActivity(intent)
            false
        } catch (_: ActivityNotFoundException) {
            true
        } catch (_: SecurityException) {
            true
        }
    }

    if (!usage) {
        Text(stringResource(R.string.usage_explanation))
        OutlinedButton(onClick = { open(Settings.ACTION_USAGE_ACCESS_SETTINGS) }) {
            Text(stringResource(R.string.usage_action))
        }
    }
    if (Build.VERSION.SDK_INT >= 29 && !overlay && !connected) {
        Text(stringResource(R.string.overlay_explanation))
        OutlinedButton(onClick = { open(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, true) }) {
            Text(stringResource(R.string.overlay_action))
        }
    }
    if (optedIn) {
        if (!connected) {
            Text(stringResource(R.string.detection_disconnected))
            OutlinedButton(onClick = { open(Settings.ACTION_ACCESSIBILITY_SETTINGS) }) {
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
                    open(Settings.ACTION_ACCESSIBILITY_SETTINGS)
                }) { Text(stringResource(R.string.detection_authorize)) }
            },
            dismissButton = {
                TextButton(onClick = { disclose = false }) { Text(stringResource(R.string.detection_decline)) }
            },
        )
    }
}
