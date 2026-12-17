package com.focusmanager.android.ui.profiles

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Switch
import androidx.compose.material3.Checkbox
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.data.AndroidStartupSelection
import com.focusmanager.android.profiles.data.StartupProfileMode
import com.focusmanager.android.profiles.data.StoredProfile
import com.focusmanager.android.ui.apps.AppIcon

@Composable
internal fun ProfileEditorScreen(
    profile: StoredProfile,
    state: ProfileManagementUiState,
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier,
    onPicker: () -> Unit,
    onSites: () -> Unit,
    onDeleted: () -> Unit,
) {
    var name by rememberSaveable(profile.id, profile.settings.name) { mutableStateOf(profile.settings.name) }
    var mode by rememberSaveable(profile.id, profile.settings.mode) { mutableStateOf(profile.settings.mode) }
    var deleting by rememberSaveable(profile.id) { mutableStateOf(false) }
    val active = state.isActive(profile.id)
    val editable = state.canEdit(profile.id)
    val shownMode = if (active) profile.settings.mode else mode
    val dirty = name != profile.settings.name || mode != profile.settings.mode
    val feedback = state.feedback?.takeIf { it.profileId == profile.id }
    val catalog = state.installedApps.orEmpty().associateBy { it.packageName }

    ProfilePage(R.string.profiles_editor_title, onBack, modifier) {
        item {
            if (active) Text(stringResource(R.string.profiles_read_only))
            feedback?.let { ProfileFeedbackText(it) }
            OutlinedTextField(
                value = if (active) profile.settings.name else name,
                onValueChange = { name = it; viewModel.clearFeedback() },
                enabled = editable,
                label = { Text(stringResource(R.string.profiles_name)) },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )
            Column(modifier = Modifier.selectableGroup()) {
                ProfileMode.entries.forEach { option ->
                    RadioOption(
                        stringResource(option.label),
                        selected = shownMode == option,
                        enabled = editable,
                        onClick = { mode = option; viewModel.clearFeedback() },
                    )
                }
            }
            Text(stringResource(if (shownMode == ProfileMode.ALLOWLIST) {
                R.string.profiles_allowlist_description
            } else {
                R.string.profiles_blocklist_description
            }))
            Button(
                onClick = { name = name.trim(); viewModel.saveSettings(profile.id, name, mode) },
                enabled = editable && name.isNotBlank() && dirty,
            ) { Text(stringResource(R.string.profiles_save_changes)) }
        }

        item {
            ProfileCategorySummary(profile)
            TextButton(
                enabled = editable && !dirty,
                onClick = { viewModel.clearFeedback(); onPicker() },
            ) { Text(stringResource(R.string.apps_add_button)) }
            TextButton(enabled = !dirty || active, onClick = { viewModel.clearFeedback(); onSites() }) {
                Text(stringResource(R.string.sites_screen_title))
            }
        }

        items(profile.applications, key = { "app:$it" }) { name ->
            val app = catalog[name]
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                AppIcon(app?.icon)
                Column(modifier = Modifier.weight(1f)) {
                    app?.label?.let { Text(it) }
                    Text(name)
                }
                TextButton(enabled = editable, onClick = { viewModel.removeApp(profile.id, name) }) {
                    Text(stringResource(R.string.apps_remove_description, name))
                }
            }
        }
        item {
            TextButton(enabled = editable, onClick = { deleting = true }) {
                Text(stringResource(R.string.profiles_delete))
            }
        }
    }

    if (deleting && !active) {
        AlertDialog(
            onDismissRequest = { if (!state.busy) deleting = false },
            title = { Text(stringResource(R.string.profiles_delete)) },
            text = {
                Column {
                    Text(stringResource(R.string.profiles_delete_confirm, profile.settings.name))
                    feedback?.let { ProfileFeedbackText(it) }
                }
            },
            confirmButton = {
                TextButton(
                    enabled = editable,
                    onClick = { viewModel.delete(profile.id) { deleting = false; onDeleted() } },
                ) { Text(stringResource(R.string.profiles_delete)) }
            },
            dismissButton = {
                TextButton(enabled = !state.busy, onClick = { deleting = false }) {
                    Text(stringResource(R.string.profiles_cancel))
                }
            },
        )
    }
}

@Composable
internal fun ProfileStartupScreen(
    state: ProfileManagementUiState,
    viewModel: ProfileManagementViewModel,
    onBack: () -> Unit,
    modifier: Modifier,
) {
    val snapshot = checkNotNull(state.snapshot)
    val current = snapshot.startup
    if (current == null) {
        ProfilePage(R.string.profiles_startup_title, onBack, modifier) {
            item { Text(stringResource(R.string.profile_adoption_startup_unavailable)) }
        }
        return
    }
    var enabled by rememberSaveable(current.enabled) { mutableStateOf(current.enabled) }
    var mode by rememberSaveable(current.mode) { mutableStateOf(current.mode) }
    var selectedIds by rememberSaveable(current.explicitProfileIds) {
        mutableStateOf<List<String>>(ArrayList(current.explicitProfileIds))
    }
    val existingIds = snapshot.profiles.mapTo(hashSetOf(), StoredProfile::id)
    val preferences = AndroidStartupSelection(enabled, mode, selectedIds.filter { it in existingIds })
    val lastUsed = snapshot.lastUsedProfileIds.mapNotNull { id ->
        snapshot.profiles.find { it.id == id }?.settings?.name
    }

    ProfilePage(R.string.profiles_startup_title, onBack, modifier) {
        item {
            Row(
                modifier = Modifier.fillMaxWidth().toggleable(
                    value = enabled,
                    enabled = state.canWrite,
                    role = Role.Switch,
                    onValueChange = { enabled = it; viewModel.clearFeedback() },
                ),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(stringResource(R.string.profiles_startup_enabled), modifier = Modifier.weight(1f))
                Switch(checked = enabled, onCheckedChange = null, enabled = state.canWrite)
            }
            Text(stringResource(R.string.profiles_startup_explanation))
            Column(modifier = Modifier.selectableGroup()) {
                RadioOption(
                    stringResource(R.string.profiles_startup_last_used),
                    selected = mode == StartupProfileMode.LAST_USED,
                    enabled = state.canWrite,
                    onClick = { mode = StartupProfileMode.LAST_USED; viewModel.clearFeedback() },
                )
                RadioOption(
                    stringResource(R.string.profiles_startup_explicit),
                    selected = mode == StartupProfileMode.EXPLICIT,
                    enabled = state.canWrite,
                    onClick = { mode = StartupProfileMode.EXPLICIT; viewModel.clearFeedback() },
                )
            }
        }
        if (mode == StartupProfileMode.LAST_USED) {
            item { Text(stringResource(R.string.profiles_last_used_explanation)) }
            if (lastUsed.isEmpty()) item { Text(stringResource(R.string.profiles_last_used_empty)) }
            items(lastUsed) { name -> Text(name) }
        } else {
            if (snapshot.profiles.isEmpty()) item { Text(stringResource(R.string.profiles_empty)) }
            items(snapshot.profiles, key = { it.id }) { profile ->
                val selected = profile.id in preferences.explicitProfileIds
                Row(
                    modifier = Modifier.fillMaxWidth().toggleable(
                        value = selected,
                        enabled = state.canWrite,
                        role = Role.Checkbox,
                        onValueChange = { checked ->
                            selectedIds = ArrayList(
                                selectedIds - profile.id + if (checked) listOf(profile.id) else emptyList(),
                            )
                            viewModel.clearFeedback()
                        },
                    ),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                ) {
                    Checkbox(checked = selected, onCheckedChange = null, enabled = state.canWrite)
                    Text(profile.settings.name)
                }
            }
        }
        item {
            Button(
                enabled = state.canWrite && preferences != current,
                onClick = { viewModel.saveStartup(preferences) },
            ) { Text(stringResource(R.string.profiles_save_changes)) }
            state.feedback?.takeIf { it.action == ProfileAction.STARTUP }?.let { ProfileFeedbackText(it) }
        }
    }
}

@Composable
private fun RadioOption(label: String, selected: Boolean, enabled: Boolean, onClick: () -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth().selectable(
            selected = selected,
            enabled = enabled,
            role = Role.RadioButton,
            onClick = onClick,
        ),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        RadioButton(selected = selected, onClick = null, enabled = enabled)
        Text(label, style = MaterialTheme.typography.bodyLarge)
    }
}
