package com.focusmanager.android.ui.profiles

import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.Checkbox
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.focusmanager.android.R
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.ProfileSessionSource
import com.focusmanager.android.profiles.data.StoredProfile
import com.focusmanager.android.triggers.data.schedule.activation.OwnedScheduleCard
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySessionKey
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleExpiryWakeStatus
import com.focusmanager.android.ui.apps.AppEntry
import com.focusmanager.android.ui.apps.AppPickerScreen
import com.focusmanager.android.ui.apps.AppRuleFeedback
import com.focusmanager.android.ui.apps.AppRulesUiState
import com.focusmanager.android.ui.sites.SiteRuleFeedback
import com.focusmanager.android.ui.sites.SiteRulesScreen
import com.focusmanager.android.ui.sites.SiteRulesUiState

private enum class Page { OVERVIEW, EDITOR, APP_PICKER, WEBSITES, STARTUP }

private fun LazyListScope.scheduleCards(
    schedules: List<OwnedScheduleCard>,
    canEnd: Boolean,
    endSchedule: (ScheduleOnlySessionKey) -> Unit,
) {
    items(schedules, key = { "schedule:${it.key.sessionId}" }) { schedule ->
        Card(modifier = Modifier.fillMaxWidth()) {
            Column(Modifier.padding(12.dp)) {
                Text(schedule.name)
                Text(stringResource(R.string.profiles_session_schedule))
                Text(stringResource(if (schedule.verifiedInProcess) R.string.profiles_schedule_verified
                    else R.string.profiles_schedule_degraded))
                val wakeMessage = when (schedule.expiryWakeStatus) {
                    ScheduleExpiryWakeStatus.BEST_EFFORT -> R.string.profiles_schedule_expiry_wake_best_effort
                    ScheduleExpiryWakeStatus.NOT_CONFIRMED -> R.string.profiles_schedule_expiry_wake_not_confirmed
                    null -> null
                }
                wakeMessage?.let { Text(stringResource(it)) }
                TextButton(enabled = canEnd, onClick = { endSchedule(schedule.key) }) {
                    Text(stringResource(R.string.profiles_end))
                }
            }
        }
    }
}

/** T141 feature entry point. Production only mounts this after the T142 single-source cutover. */
@Composable
internal fun ProfileManagementScreen(
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    schedules: List<OwnedScheduleCard> = emptyList(),
    scheduleStorageUnavailable: Boolean = false,
    endSchedule: (ScheduleOnlySessionKey) -> Unit = {},
) {
    val state by viewModel.uiState.collectAsStateWithLifecycle()
    var page by rememberSaveable { mutableStateOf(Page.OVERVIEW) }
    var selectedId by rememberSaveable { mutableStateOf<String?>(null) }
    val profile = state.snapshot?.profiles?.find { it.id == selectedId }
    val back: () -> Unit = {
        viewModel.clearFeedback()
        when (page) {
            Page.OVERVIEW -> onBack()
            Page.EDITOR, Page.STARTUP -> page = Page.OVERVIEW
            Page.APP_PICKER, Page.WEBSITES -> page = Page.EDITOR
        }
    }
    BackHandler(onBack = back)

    when {
        state.snapshot == null -> ProfilePage(R.string.profiles_title, back, modifier) {
            scheduleCards(schedules, !state.busy, endSchedule)
            if (scheduleStorageUnavailable) item { Text(stringResource(R.string.profiles_schedule_storage_unavailable)) }
            item {
                if (state.loadFailed) {
                    Text(stringResource(R.string.profiles_unavailable))
                    TextButton(onClick = viewModel::reloadProfiles) { Text(stringResource(R.string.profiles_retry)) }
                } else {
                    Text(stringResource(R.string.profiles_loading))
                }
            }
        }
        page == Page.OVERVIEW -> ProfilesOverview(
            state, viewModel, back, modifier,
            onEdit = { selectedId = it; page = Page.EDITOR },
            onStartup = { page = Page.STARTUP },
            schedules = schedules,
            scheduleStorageUnavailable = scheduleStorageUnavailable,
            endSchedule = endSchedule,
        )
        page == Page.STARTUP -> ProfileStartupScreen(state, viewModel, back, modifier)
        profile == null -> ProfilePage(R.string.profiles_editor_title, back, modifier) {
            item { Text(stringResource(R.string.profiles_not_found)) }
        }
        page == Page.EDITOR -> ProfileEditorScreen(
            profile, state, viewModel, back, modifier,
            onPicker = {
                viewModel.refreshInstalledApps()
                page = Page.APP_PICKER
            },
            onSites = { page = Page.WEBSITES },
            onDeleted = {
                if (selectedId == profile.id && page == Page.EDITOR) page = Page.OVERVIEW
            },
        )
        page == Page.APP_PICKER -> ProfileAppPicker(profile, state, viewModel, back, modifier)
        page == Page.WEBSITES -> ProfileWebsiteEditor(profile, state, viewModel, back, modifier)
    }
}

@Composable
private fun ProfilesOverview(
    state: ProfileManagementUiState,
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier,
    onEdit: (String) -> Unit,
    onStartup: () -> Unit,
    schedules: List<OwnedScheduleCard>,
    scheduleStorageUnavailable: Boolean,
    endSchedule: (ScheduleOnlySessionKey) -> Unit,
) {
    val snapshot = checkNotNull(state.snapshot)
    var selectedIds by rememberSaveable { mutableStateOf<List<String>>(arrayListOf()) }
    var createOpen by rememberSaveable { mutableStateOf(false) }
    var newName by rememberSaveable { mutableStateOf("") }
    val selectedNow = snapshot.profiles
        .filter {
            it.id in selectedIds && it.id !in snapshot.activeProfileIds &&
                it.settings.protectionLevel == ProfileProtectionLevel.NORMAL
        }
        .map(StoredProfile::id)

    ProfilePage(R.string.profiles_title, onBack, modifier) {
        item {
            Button(
                onClick = {
                    viewModel.clearFeedback()
                    newName = ""
                    createOpen = true
                },
                enabled = state.canWrite,
            ) { Text(stringResource(R.string.profiles_create)) }
            TextButton(onClick = { viewModel.clearFeedback(); onStartup() }) {
                Text(stringResource(R.string.profiles_startup_title))
            }
        }
        if (snapshot.profiles.isEmpty()) {
            item { Text(stringResource(R.string.profiles_empty)) }
        } else {
            item { Text(stringResource(R.string.profiles_select_hint)) }
        }
        items(snapshot.profiles, key = { "profile:${it.id}" }) { profile ->
            val active = state.isActive(profile.id)
            val supportedStart = profile.settings.protectionLevel == ProfileProtectionLevel.NORMAL
            Card(modifier = Modifier.fillMaxWidth()) {
                Column(Modifier.padding(12.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        val selectionLabel = stringResource(R.string.profiles_select_profile, profile.settings.name)
                        Checkbox(
                            modifier = Modifier.semantics { contentDescription = selectionLabel },
                            checked = !active && profile.id in selectedNow,
                            onCheckedChange = { checked ->
                                selectedIds = ArrayList(selectedIds - profile.id + if (checked) listOf(profile.id) else emptyList())
                            },
                            enabled = state.canWrite && !active && supportedStart,
                        )
                        Column(Modifier.weight(1f)) {
                            Text(profile.settings.name, style = MaterialTheme.typography.titleMedium)
                            Text(stringResource(profile.settings.mode.label))
                        }
                        TextButton(onClick = { viewModel.clearFeedback(); onEdit(profile.id) }) {
                            Text(stringResource(if (active) R.string.profiles_view else R.string.profiles_edit))
                        }
                    }
                    if (!active && !supportedStart) Text(stringResource(R.string.profiles_protected_start))
                    ProfileCategorySummary(profile)
                }
            }
        }
        if (snapshot.profiles.isNotEmpty()) {
            item {
                Button(
                    onClick = { viewModel.startManual(selectedNow); selectedIds = arrayListOf() },
                    enabled = state.canWrite && selectedNow.isNotEmpty(),
                ) { Text(stringResource(R.string.profiles_start)) }
            }
        }
        item {
            state.feedback?.takeIf { it.action == ProfileAction.SESSION }?.let { ProfileFeedbackText(it) }
            Text(stringResource(R.string.profiles_active_title), style = MaterialTheme.typography.titleLarge)
            if (snapshot.sessions.isEmpty() && schedules.isEmpty() && !scheduleStorageUnavailable) {
                Text(stringResource(R.string.profiles_active_empty))
            }
            if (scheduleStorageUnavailable) Text(stringResource(R.string.profiles_schedule_storage_unavailable))
        }
        scheduleCards(schedules, !state.busy, endSchedule)
        val byId = snapshot.profiles.associateBy(StoredProfile::id)
        items(snapshot.sessions, key = { "session:${it.id}" }) { session ->
            val profile = byId[session.profileId]
            val canEnd = profile?.settings?.protectionLevel == ProfileProtectionLevel.NORMAL
            Card(modifier = Modifier.fillMaxWidth()) {
                Column(Modifier.padding(12.dp)) {
                    Text(profile?.settings?.name ?: stringResource(R.string.profiles_not_found))
                    Text(stringResource(when (session.source) {
                        ProfileSessionSource.MANUAL -> R.string.profiles_session_manual
                        ProfileSessionSource.AUTO_START -> R.string.profiles_session_auto
                    }))
                    TextButton(
                        enabled = canEnd && state.canWrite,
                        onClick = { viewModel.endSession(session.id) },
                    ) { Text(stringResource(R.string.profiles_end)) }
                    if (!canEnd) Text(stringResource(R.string.profiles_protected))
                }
            }
        }
    }

    if (createOpen) {
        AlertDialog(
            onDismissRequest = { if (!state.busy) createOpen = false },
            title = { Text(stringResource(R.string.profiles_create)) },
            text = {
                Column {
                    OutlinedTextField(
                        value = newName,
                        onValueChange = { newName = it; viewModel.clearFeedback() },
                        enabled = !state.busy,
                        singleLine = true,
                        label = { Text(stringResource(R.string.profiles_name)) },
                    )
                    state.feedback?.let { ProfileFeedbackText(it) }
                }
            },
            confirmButton = {
                TextButton(
                    enabled = state.canWrite && newName.isNotBlank(),
                    onClick = { viewModel.create(newName) { createOpen = false; onEdit(it) } },
                ) { Text(stringResource(R.string.profiles_create)) }
            },
            dismissButton = {
                TextButton(enabled = !state.busy, onClick = { createOpen = false }) {
                    Text(stringResource(R.string.profiles_cancel))
                }
            },
        )
    }
}

@Composable
private fun ProfileAppPicker(
    profile: StoredProfile,
    state: ProfileManagementUiState,
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier,
) {
    val feedback = state.feedback?.takeIf { it.action == ProfileAction.APP && it.profileId == profile.id }
    if (feedback?.message == ProfileMessage.UNAVAILABLE || feedback?.message == ProfileMessage.NOT_FOUND) {
        ProfilePage(R.string.apps_picker_title, onBack, modifier) {
            item {
                ProfileFeedbackText(feedback)
                TextButton(onClick = viewModel::clearFeedback) { Text(stringResource(R.string.profiles_retry)) }
            }
        }
        return
    }
    if (state.catalogFailed) {
        ProfilePage(R.string.apps_picker_title, onBack, modifier) {
            item {
                Text(stringResource(R.string.profiles_catalog_failed))
                TextButton(onClick = viewModel::refreshInstalledApps) { Text(stringResource(R.string.profiles_retry)) }
            }
        }
        return
    }

    // Leave the active explanation on the editor; a picker already open when a profile starts
    // remains read-only, and the repository still enforces the edit guard transactionally.
    AppPickerScreen(
        state = AppRulesUiState(
            entries = profile.applications.map { AppEntry(it, null, null) },
            installedApps = state.installedApps.orEmpty(),
            installedAppsLoaded = state.installedApps != null,
            isLoaded = true,
            isReadOnly = !state.canEdit(profile.id),
            feedback = feedback?.let {
                when (it.message) {
                    ProfileMessage.SAVED -> AppRuleFeedback.ADDED
                    ProfileMessage.DUPLICATE -> AppRuleFeedback.DUPLICATE
                    ProfileMessage.NOT_INSTALLED -> AppRuleFeedback.NOT_INSTALLED
                    ProfileMessage.ACTIVE_READ_ONLY -> AppRuleFeedback.REJECTED_ACTIVE
                    else -> AppRuleFeedback.INVALID
                }
            },
            feedbackPackage = feedback?.entry,
        ),
        onSelect = { viewModel.addApp(profile.id, it) },
        onQueryChanged = viewModel::clearFeedback,
        onBack = onBack,
        modifier = modifier,
    )
}

@Composable
private fun ProfileWebsiteEditor(
    profile: StoredProfile,
    state: ProfileManagementUiState,
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier,
) {
    val feedback = state.feedback?.takeIf { it.action == ProfileAction.SITE && it.profileId == profile.id }
    SiteRulesScreen(
        state = SiteRulesUiState(
            patterns = profile.websites,
            isReadOnly = state.isActive(profile.id),
            isLoaded = true,
            feedback = feedback?.let {
                when (it.message) {
                    ProfileMessage.SAVED -> SiteRuleFeedback.ADDED
                    ProfileMessage.DUPLICATE -> SiteRuleFeedback.DUPLICATE
                    ProfileMessage.ACTIVE_READ_ONLY -> SiteRuleFeedback.REJECTED_ACTIVE
                    else -> SiteRuleFeedback.INVALID
                }
            },
            feedbackPattern = feedback?.entry,
        ),
        onAddPattern = { input, onAdded -> viewModel.addSite(profile.id, input, onAdded) },
        onRemovePattern = { viewModel.removeSite(profile.id, it) },
        onModeSelected = {},
        onInputChanged = viewModel::clearFeedback,
        onBack = onBack,
        modifier = modifier,
        showModeSelector = false,
        emptyWarning = R.string.profiles_sites_unrestricted,
        actionPending = state.busy,
        feedbackOverride = when (feedback?.message) {
            ProfileMessage.UNAVAILABLE -> stringResource(R.string.profiles_unavailable)
            ProfileMessage.NOT_FOUND -> stringResource(R.string.profiles_not_found)
            else -> null
        },
    )
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun ProfilePage(
    @StringRes title: Int,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    content: androidx.compose.foundation.lazy.LazyListScope.() -> Unit,
) {
    Scaffold(
        modifier = modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = { Text(stringResource(title)) },
                navigationIcon = {
                    IconButton(onClick = onBack) {
                        Icon(Icons.AutoMirrored.Filled.ArrowBack, stringResource(R.string.navigation_back))
                    }
                },
            )
        },
    ) { padding ->
        LazyColumn(
            modifier = Modifier.fillMaxSize().padding(padding),
            contentPadding = PaddingValues(20.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
            content = content,
        )
    }
}

@get:StringRes
internal val ProfileMode.label: Int get() =
    if (this == ProfileMode.ALLOWLIST) R.string.profiles_allowlist else R.string.profiles_blocklist

@Composable
internal fun ProfileCategorySummary(profile: StoredProfile) {
    val categories = ProfileCategories.of(profile)
    if (categories.appCount == 0) Text(stringResource(R.string.profiles_apps_unrestricted))
    else Text(stringResource(R.string.apps_list_title, categories.appCount))
    if (categories.siteCount == 0) Text(stringResource(R.string.profiles_sites_unrestricted))
    else Text(stringResource(R.string.sites_list_title, categories.siteCount))
}

@Composable
internal fun ProfileFeedbackText(feedback: ProfileFeedback) {
    val text = when (feedback.message) {
        ProfileMessage.SAVED -> stringResource(R.string.profiles_saved)
        ProfileMessage.INVALID -> stringResource(R.string.profiles_invalid)
        ProfileMessage.ACTIVE_READ_ONLY -> stringResource(R.string.profiles_read_only)
        ProfileMessage.DUPLICATE -> stringResource(R.string.profiles_duplicate)
        ProfileMessage.NOT_INSTALLED -> stringResource(R.string.apps_feedback_not_installed, feedback.entry.orEmpty())
        ProfileMessage.NOT_FOUND -> stringResource(R.string.profiles_not_found)
        ProfileMessage.UNAVAILABLE -> stringResource(R.string.profiles_unavailable)
        ProfileMessage.STARTED -> stringResource(R.string.profiles_started, feedback.startedCount, feedback.alreadyActiveCount)
        ProfileMessage.ALREADY_ACTIVE -> stringResource(R.string.profiles_already_active, feedback.alreadyActiveCount)
        ProfileMessage.INVALID_SELECTION -> stringResource(R.string.profiles_invalid_selection)
        ProfileMessage.ENDED -> stringResource(R.string.profiles_ended)
        ProfileMessage.PROTECTED_START -> stringResource(R.string.profiles_protected_start)
        ProfileMessage.PROTECTED -> stringResource(R.string.profiles_protected)
        ProfileMessage.STARTUP_SAVED -> stringResource(R.string.profiles_startup_saved)
    }
    Text(text, style = MaterialTheme.typography.bodyMedium)
}
