package com.focusmanager.android.permissions

import android.os.Build
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.lifecycle.compose.LifecycleResumeEffect
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R

@Composable
internal fun BatteryGuidancePanel(application: FocusManagerApplication) {
    val context = LocalContext.current
    val snapshot = remember(application) { AndroidPermissionSnapshot.forApplication(application) }
    var advisory by remember(snapshot) { mutableStateOf(Advisory.UNKNOWN) }
    var expanded by rememberSaveable { mutableStateOf(false) }
    var settingsUnavailable by rememberSaveable { mutableStateOf(false) }
    LifecycleResumeEffect(snapshot) {
        advisory = BatteryGuidance.advisory(snapshot.captureBatteryExemption())
        onPauseOrDispose { }
    }

    Text(
        text = stringResource(R.string.permission_status_battery),
        modifier = Modifier.semantics { heading() },
        style = MaterialTheme.typography.titleMedium,
    )
    Text(stringResource(BatteryGuidance.statusDescription(advisory)))
    OutlinedButton(onClick = {
        expanded = !expanded
        settingsUnavailable = false
    }) {
        Text(stringResource(if (expanded) R.string.battery_guidance_hide else R.string.battery_guidance_show))
    }

    if (expanded) {
        Text(stringResource(R.string.battery_guidance_fallback))
        BatteryGuidance.manufacturerHint(Build.MANUFACTURER)?.let { Text(stringResource(it)) }
        Text(stringResource(R.string.battery_guidance_limits))
        if (advisory != Advisory.NO_KNOWN_RESTRICTION) {
            OutlinedButton(onClick = { settingsUnavailable = !BatteryGuidance.openSettings(context::startActivity) }) {
                Text(stringResource(R.string.battery_guidance_open_settings))
            }
            if (settingsUnavailable) Text(stringResource(R.string.battery_guidance_settings_unavailable))
        }
    }
}
