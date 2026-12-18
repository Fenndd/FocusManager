package com.focusmanager.android

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.repeatOnLifecycle
import androidx.lifecycle.lifecycleScope
import com.focusmanager.android.permissions.PermissionStatusRoute
import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.service.ProfileSessionCommandAdapter
import com.focusmanager.android.profiles.startup.handleStartupLaunch
import com.focusmanager.android.sites.accessibility.BrowserSitePolicy
import com.focusmanager.android.triggers.data.schedule.activation.OwnedScheduleCard
import com.focusmanager.android.ui.apps.DefaultExceptionsScreen
import com.focusmanager.android.ui.apps.DefaultExceptionsViewModel
import com.focusmanager.android.ui.blocking.AppDetectionPanel
import com.focusmanager.android.ui.blocking.AppDetectionSummary
import com.focusmanager.android.ui.profiles.ProfileManagementScreen
import com.focusmanager.android.ui.profiles.ProfileManagementViewModel
import com.focusmanager.android.ui.theme.FocusManagerTheme
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.retryWhen
import kotlinx.coroutines.launch
import java.util.concurrent.atomic.AtomicBoolean

private enum class Destination { HOME, PROFILES, DEFAULT_EXCEPTIONS, PERMISSION_STATUS }

private data class RuntimeSummary(
    val set: ActiveProfileSet? = null,
    val unavailable: Boolean = false,
    val schedules: List<OwnedScheduleCard> = emptyList(),
    val scheduleStorageUnavailable: Boolean = false,
)

class MainActivity : ComponentActivity() {
    private val app get() = application as FocusManagerApplication

    private val profiles by viewModels<ProfileManagementViewModel> {
        ProfileManagementViewModel.Factory(
            app.profileRepository,
            app.installedAppSource,
            ProfileSessionCommandAdapter(app),
        )
    }

    private val exceptions by viewModels<DefaultExceptionsViewModel> {
        DefaultExceptionsViewModel.Factory(app.appRuleRepository)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            FocusManagerTheme {
                var destination by rememberSaveable { mutableStateOf(Destination.HOME) }
                val runtime by remember(app) {
                    app.schedules.observeForProfileStatus().map {
                        RuntimeSummary(it.activeSet, schedules = it.owned, scheduleStorageUnavailable = it.hasUnverifiedScheduleStorage)
                    }.retryWhen { failure, _ ->
                        if (failure !is RuntimeException || failure is CancellationException) return@retryWhen false
                        emit(RuntimeSummary(unavailable = true))
                        delay(2_000)
                        true
                    }
                }.collectAsStateWithLifecycle(initialValue = RuntimeSummary())
                when (destination) {
                    Destination.HOME -> Home(
                        runtime,
                        onProfiles = { destination = Destination.PROFILES },
                        onExceptions = {
                            exceptions.refresh()
                            destination = Destination.DEFAULT_EXCEPTIONS
                        },
                        onPermissionStatus = { destination = Destination.PERMISSION_STATUS },
                    )
                    Destination.PERMISSION_STATUS -> PermissionStatusRoute(
                        app = app,
                        activeSet = runtime.set.takeUnless { runtime.unavailable },
                        onBack = { destination = Destination.HOME },
                    )
                    Destination.PROFILES -> Column(Modifier.fillMaxSize().statusBarsPadding()) {
                        if (runtime.unavailable || runtime.set?.let { it.hasEnforcementOwners || it.hasUnsupportedSessions } == true) {
                            Column(Modifier.padding(horizontal = 16.dp, vertical = 6.dp)) {
                                RuntimeBanner(runtime)
                            }
                        }
                        ProfileManagementScreen(
                            viewModel = profiles,
                            onBack = { destination = Destination.HOME },
                            modifier = Modifier.weight(1f),
                            schedules = runtime.schedules,
                            scheduleStorageUnavailable = runtime.scheduleStorageUnavailable,
                            endSchedule = { key -> profiles.endSchedule(key, app.schedules::end) },
                        )
                    }
                    Destination.DEFAULT_EXCEPTIONS -> {
                        val state by exceptions.uiState.collectAsStateWithLifecycle()
                        DefaultExceptionsScreen(
                            state = state,
                            onSetRemoved = exceptions::setRemoved,
                            onBack = { destination = Destination.HOME },
                        )
                    }
                }
            }
        }
        lifecycleScope.launch {
            repeatOnLifecycle(Lifecycle.State.RESUMED) {
                val visible = AtomicBoolean(true)
                val entryJob = coroutineContext[kotlinx.coroutines.Job]
                try {
                    handleStartupLaunch(app) { visible.get() && entryJob?.isActive == true }
                } catch (e: CancellationException) {
                    throw e
                } catch (_: RuntimeException) {
                    // Saved sessions stay visible. AppDetectionSummary reports unavailable protection.
                } finally {
                    visible.set(false)
                }
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun Home(
    runtime: RuntimeSummary,
    onProfiles: () -> Unit,
    onExceptions: () -> Unit,
    onPermissionStatus: () -> Unit,
) {
    Scaffold(topBar = { TopAppBar(title = { Text(stringResource(R.string.app_name)) }) }) { padding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(padding)
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            OutlinedButton(onClick = onProfiles, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.profiles_title))
            }
            OutlinedButton(onClick = onExceptions, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.apps_open_exceptions))
            }
            Text(stringResource(R.string.permission_guide_home_hint))
            OutlinedButton(onClick = onPermissionStatus, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.permission_status_screen_title))
            }
            RuntimeBanner(runtime)
            AppDetectionPanel()
        }
    }
}

@Composable
private fun RuntimeBanner(runtime: RuntimeSummary) {
    if (runtime.unavailable) {
        Text(stringResource(R.string.profile_adoption_state_unavailable))
        return
    }
    val set = runtime.set
    if (set?.hasUnsupportedSessions == true) {
        Text(stringResource(R.string.profile_adoption_unsupported_sessions))
        if (!set.hasEnforcementOwners) return
    }
    AppDetectionSummary(
        active = set?.hasEnforcementOwners == true,
        hasAppRestrictions = set?.rules?.any { it.applications.isNotEmpty() },
    )
    // Site-rule intent is separate from application detection and does not prove protection.
    // No browser Accessibility path is mounted yet; never imply that these sites are blocked.
    if (set != null && BrowserSitePolicy.hasActiveWebsiteRestrictions(set)) {
        Text(stringResource(R.string.sites_active_filtering_unavailable))
    }
}
