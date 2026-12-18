package com.focusmanager.android.permissions

import android.os.Build
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.Card
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.repeatOnLifecycle
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.service.AppDetectionService
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

private class AdvancedProtectionVisit {
    var result by mutableStateOf<AdvancedProtectionStatus?>(null)
    var checking by mutableStateOf(false)
    var job: Job? = null
}

/** Read only while this route is shown and resumed. Returning from another app re-observes own grants. */
@Composable
internal fun PermissionStatusRoute(
    app: FocusManagerApplication,
    activeSet: ActiveProfileSet?,
    onBack: () -> Unit,
) {
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    val context = LocalContext.current
    val advancedProtection = remember(app) { AndroidAdvancedProtectionStatus.forApplication(app) }
    val checkScope = rememberCoroutineScope()
    var protectionVisit by remember(advancedProtection, lifecycle) { mutableStateOf<AdvancedProtectionVisit?>(null) }
    if (advancedProtection.isApplicable) {
        LifecycleResumeEffect(advancedProtection) {
            val visit = AdvancedProtectionVisit()
            protectionVisit = visit
            onPauseOrDispose {
                protectionVisit = null
                visit.result = null
                visit.job?.cancel()
            }
        }
    }
    // This existing app-only signal suppresses the fallback prompt; never a website consent signal.
    val appAccessibilityConnected by AppDetectionService.isConnected.collectAsStateWithLifecycle()
    val snapshot = remember(app) { AndroidPermissionSnapshot.forApplication(app) }
    var observations by remember(snapshot, lifecycle) { mutableStateOf<PermissionObservations?>(null) }
    var openingSettings by remember(snapshot, lifecycle) { mutableStateOf(false) }
    var failedStep by remember(snapshot, lifecycle) { mutableStateOf<StandardAppGrant?>(null) }
    var failedNotificationStep by remember(snapshot, lifecycle) { mutableStateOf<SessionNotificationSettings?>(null) }
    LaunchedEffect(snapshot, lifecycle) {
        lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            try {
                val ownGrants = withContext(Dispatchers.IO) { snapshot.capture() }
                AppDetectionService.isConnected.collectLatest { connected ->
                    // Do not display previously confirmed status while re-reading app consent.
                    observations = ownGrants
                    val updated = withContext(Dispatchers.IO) {
                        ownGrants.withOwnAppAccessibility(connected) { AppDetectionService.consented(app) }
                    }
                    if (AppDetectionService.isConnected.value == connected) observations = updated
                }
            } finally {
                observations = null
                openingSettings = false
                failedStep = null
                failedNotificationStep = null
            }
        }
    }

    val current = observations?.forCurrentAppAccessibilityConnection(appAccessibilityConnected)
        ?: PermissionObservations(api = Build.VERSION.SDK_INT)
    val nextStep = nextAppPreparationSettings(observations, appAccessibilityConnected)
    val nextNotificationStep = sessionNotificationSettingsStep(observations)
    PermissionStatusScreen(
        rows = PermissionStatusPresentation.currentRows(activeSet, current),
        observations = current,
        appAccessibilityConnected = appAccessibilityConnected,
        settingsStep = nextStep.takeUnless { openingSettings },
        settingsUnavailable = nextStep != null && failedStep == nextStep,
        onReviewSettings = { grant ->
            // Recheck the live snapshot and connection before honoring a potentially stale click.
            if (!openingSettings && lifecycle.currentState == Lifecycle.State.RESUMED &&
                nextAppPreparationSettings(observations, appAccessibilityConnected) == grant
            ) {
                openingSettings = openStandardAppGrantSettings(context, grant)
                failedStep = grant.takeUnless { openingSettings }
            }
        },
        notificationStep = nextNotificationStep.takeUnless { openingSettings },
        notificationSettingsUnavailable = nextNotificationStep != null && failedNotificationStep == nextNotificationStep,
        onReviewNotificationSettings = { step ->
            // Recheck the latest own-app snapshot. Never open Settings as a result of observing it.
            if (!openingSettings && lifecycle.currentState == Lifecycle.State.RESUMED &&
                sessionNotificationSettingsStep(observations) == step
            ) {
                openingSettings = openSessionNotificationSettings(context, step)
                failedNotificationStep = step.takeUnless { openingSettings }
            }
        },
        protectionVisit = protectionVisit,
        onCheckAdvancedProtection = {
            val visit = protectionVisit
            if (visit != null && !visit.checking && lifecycle.currentState == Lifecycle.State.RESUMED) {
                visit.checking = true
                visit.result = null
                visit.job = checkScope.launch {
                    try {
                        val result = withContext(Dispatchers.IO) { advancedProtection.read() }
                        if (protectionVisit === visit && lifecycle.currentState == Lifecycle.State.RESUMED) {
                            visit.result = result
                        }
                    } finally {
                        visit.checking = false
                    }
                }
            }
        },
        onBack = onBack,
    )
}

/** Current status remains read-only. The optional guide exposes only explicit Settings navigation. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun PermissionStatusScreen(
    rows: List<PermissionStatusRow>,
    observations: PermissionObservations,
    appAccessibilityConnected: Boolean,
    settingsStep: StandardAppGrant?,
    settingsUnavailable: Boolean,
    onReviewSettings: (StandardAppGrant) -> Unit,
    notificationStep: SessionNotificationSettings?,
    notificationSettingsUnavailable: Boolean,
    onReviewNotificationSettings: (SessionNotificationSettings) -> Unit,
    protectionVisit: AdvancedProtectionVisit?,
    onCheckAdvancedProtection: () -> Unit,
    onBack: () -> Unit,
) {
    var showGuide by remember { mutableStateOf(false) }
    BackHandler(onBack = onBack)
    Scaffold(
        modifier = Modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = { Text(stringResource(R.string.permission_status_screen_title)) },
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(
                            imageVector = Icons.AutoMirrored.Filled.ArrowBack,
                            contentDescription = stringResource(R.string.navigation_back),
                        )
                    }
                },
            )
        },
    ) { padding ->
        LazyColumn(
            modifier = Modifier.fillMaxSize().padding(padding),
            contentPadding = PaddingValues(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            item {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    Text(
                        text = stringResource(R.string.permission_status_screen_scope),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                    Text(
                        text = stringResource(R.string.permission_status_active_scope),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                }
            }
            item {
                OutlinedButton(onClick = { showGuide = !showGuide }, modifier = Modifier.fillMaxWidth()) {
                    Text(stringResource(if (showGuide) R.string.permission_guide_hide else R.string.permission_guide_show))
                }
            }
            if (showGuide) {
                item {
                    AppPreparationGuide(
                        observations, appAccessibilityConnected, settingsStep, settingsUnavailable, onReviewSettings,
                    )
                }
                item {
                    Text(
                        text = stringResource(R.string.permission_guide_current_heading),
                        modifier = Modifier.semantics { heading() },
                        style = MaterialTheme.typography.titleLarge,
                    )
                }
            }
            if (protectionVisit != null) {
                item { AdvancedProtectionCheck(protectionVisit, onCheckAdvancedProtection) }
            }
            items(rows, key = { it.titleRes }) { row ->
                Card(modifier = Modifier.fillMaxWidth()) {
                    Column(
                        modifier = Modifier.padding(12.dp),
                        verticalArrangement = Arrangement.spacedBy(4.dp),
                    ) {
                        Text(
                            text = stringResource(row.titleRes),
                            modifier = Modifier.semantics { heading() },
                            style = MaterialTheme.typography.titleMedium,
                        )
                        Text(
                            text = stringResource(row.detailRes),
                            style = MaterialTheme.typography.bodyMedium,
                        )
                        if (row.titleRes == R.string.permission_status_drawer) {
                            if (notificationStep != null) {
                                Text(stringResource(notificationStep.guidance), style = MaterialTheme.typography.bodyMedium)
                                OutlinedButton(onClick = { onReviewNotificationSettings(notificationStep) }) {
                                    Text(stringResource(notificationStep.reviewLabel))
                                }
                            }
                            if (notificationSettingsUnavailable) {
                                Text(stringResource(R.string.permission_notification_settings_unavailable))
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun AppPreparationGuide(
    observations: PermissionObservations,
    appAccessibilityConnected: Boolean,
    settingsStep: StandardAppGrant?,
    settingsUnavailable: Boolean,
    onReviewSettings: (StandardAppGrant) -> Unit,
) {
    val prerequisites = PermissionStatusPresentation.appPreparationRows(observations, appAccessibilityConnected)
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            for (row in prerequisites) {
                Text(
                    text = stringResource(row.titleRes),
                    modifier = Modifier.semantics { heading() },
                    style = MaterialTheme.typography.titleMedium,
                )
                Text(stringResource(if (row.titleRes == R.string.permission_status_usage) {
                    R.string.permission_guide_baseline
                } else R.string.permission_guide_overlay))
                Text(stringResource(row.detailRes), style = MaterialTheme.typography.bodyMedium)
            }
            if (settingsStep != null) {
                Text(stringResource(R.string.permission_guide_settings_action_help))
                OutlinedButton(onClick = { onReviewSettings(settingsStep) }, modifier = Modifier.fillMaxWidth()) {
                    Text(stringResource(settingsStep.reviewLabel))
                }
            }
            if (settingsUnavailable) Text(stringResource(R.string.settings_unavailable))
            Text(stringResource(R.string.permission_guide_accessibility))
            if (observations.api >= Build.VERSION_CODES.TIRAMISU) {
                Text(stringResource(R.string.permission_guide_restricted_settings))
            }
        }
    }
}

@Composable
private fun AdvancedProtectionCheck(visit: AdvancedProtectionVisit, onCheck: () -> Unit) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            Text(
                text = stringResource(R.string.permission_advanced_protection_title),
                modifier = Modifier.semantics { heading() },
                style = MaterialTheme.typography.titleMedium,
            )
            Text(stringResource(R.string.permission_advanced_protection_description))
            OutlinedButton(onClick = onCheck, enabled = !visit.checking) {
                Text(stringResource(if (visit.checking) {
                    R.string.permission_advanced_protection_checking
                } else R.string.permission_advanced_protection_check))
            }
            val result = when (visit.result) {
                AdvancedProtectionStatus.ENABLED -> R.string.permission_advanced_protection_enabled
                AdvancedProtectionStatus.DISABLED -> R.string.permission_advanced_protection_disabled
                AdvancedProtectionStatus.UNKNOWN, AdvancedProtectionStatus.NOT_APPLICABLE ->
                    R.string.permission_advanced_protection_unknown
                null -> null
            }
            result?.let { Text(stringResource(it), style = MaterialTheme.typography.bodyMedium) }
        }
    }
}
