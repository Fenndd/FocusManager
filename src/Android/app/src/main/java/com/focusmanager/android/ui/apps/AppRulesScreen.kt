package com.focusmanager.android.ui.apps

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import com.focusmanager.android.apps.AppListMode

/**
 * Localized application list editor (T110): list mode, selected packages, read-only state while the
 * session is active (SM-005/B1) and truthful enforcement readiness. Enforcement belongs to T111.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AppRulesScreen(
    state: AppRulesUiState,
    onOpenPicker: () -> Unit,
    onRemovePackage: (String) -> Unit,
    onModeSelected: (AppListMode) -> Unit,
    onOpenDefaultExceptions: () -> Unit,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
) {
    BackHandler(onBack = onBack)
    val editable = state.isLoaded && !state.isReadOnly

    Scaffold(
        modifier = modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = { Text(text = stringResource(R.string.apps_screen_title)) },
                navigationIcon = {
                    IconButton(onClick = onBack, modifier = Modifier.testTag("apps_back")) {
                        Icon(
                            imageVector = Icons.AutoMirrored.Filled.ArrowBack,
                            contentDescription = stringResource(R.string.navigation_back),
                        )
                    }
                },
            )
        },
    ) { innerPadding ->
        LazyColumn(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .padding(horizontal = 20.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            item {
                NoticeCard(
                    title = stringResource(R.string.apps_readiness_title),
                    body = stringResource(R.string.apps_readiness_not_available),
                    containerColor = MaterialTheme.colorScheme.surfaceVariant,
                    tag = "apps_readiness",
                )
            }

            if (state.isReadOnly) {
                item {
                    NoticeCard(
                        title = stringResource(R.string.apps_read_only_title),
                        body = stringResource(R.string.apps_read_only_body),
                        containerColor = MaterialTheme.colorScheme.secondaryContainer,
                        tag = "apps_read_only",
                    )
                }
            }

            item {
                Text(
                    text = stringResource(R.string.apps_mode_title),
                    style = MaterialTheme.typography.titleMedium,
                )
                Column(modifier = Modifier.selectableGroup()) {
                    ModeOption(
                        selected = state.mode == AppListMode.ALLOWLIST,
                        enabled = editable,
                        label = stringResource(R.string.apps_mode_allowlist),
                        description = stringResource(R.string.apps_mode_allowlist_description),
                        tag = "apps_mode_allowlist",
                        onSelect = { onModeSelected(AppListMode.ALLOWLIST) },
                    )
                    ModeOption(
                        selected = state.mode == AppListMode.BLOCKLIST,
                        enabled = editable,
                        label = stringResource(R.string.apps_mode_blocklist),
                        description = stringResource(R.string.apps_mode_blocklist_description),
                        tag = "apps_mode_blocklist",
                        onSelect = { onModeSelected(AppListMode.BLOCKLIST) },
                    )
                }
            }

            item {
                Button(
                    onClick = onOpenPicker,
                    enabled = editable,
                    modifier = Modifier
                        .fillMaxWidth()
                        .testTag("apps_add"),
                ) {
                    Text(text = stringResource(R.string.apps_add_button))
                }
            }

            item {
                OutlinedButton(
                    onClick = onOpenDefaultExceptions,
                    modifier = Modifier
                        .fillMaxWidth()
                        .testTag("apps_open_exceptions"),
                ) {
                    Text(text = stringResource(R.string.apps_open_exceptions))
                }
            }

            state.feedback?.let { feedback ->
                item {
                    Text(
                        text = feedbackText(feedback, state.feedbackPackage),
                        color = if (feedback == AppRuleFeedback.ADDED) {
                            Color.Unspecified
                        } else {
                            MaterialTheme.colorScheme.error
                        },
                        style = MaterialTheme.typography.bodyMedium,
                        modifier = Modifier.testTag("apps_feedback"),
                    )
                }
            }

            if (state.showEmptyListWarning) {
                item {
                    NoticeCard(
                        title = stringResource(R.string.apps_empty_title),
                        body = stringResource(R.string.apps_empty_warning),
                        containerColor = MaterialTheme.colorScheme.tertiaryContainer,
                        tag = "apps_empty_warning",
                    )
                }
            } else {
                item {
                    Text(
                        text = stringResource(R.string.apps_list_title, state.entries.size),
                        style = MaterialTheme.typography.titleMedium,
                    )
                }
                items(state.entries, key = { it.packageName }) { entry ->
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .testTag("apps_entry_${entry.packageName}"),
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(12.dp),
                    ) {
                        AppIcon(icon = entry.icon)
                        Column(modifier = Modifier.weight(1f)) {
                            Text(
                                text = entry.label ?: stringResource(R.string.apps_unavailable_label),
                                style = MaterialTheme.typography.bodyLarge,
                            )
                            Text(
                                text = entry.packageName,
                                style = MaterialTheme.typography.bodySmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                            )
                        }
                        IconButton(
                            onClick = { onRemovePackage(entry.packageName) },
                            enabled = editable,
                        ) {
                            Icon(
                                imageVector = Icons.Filled.Delete,
                                contentDescription = stringResource(
                                    R.string.apps_remove_description,
                                    entry.label ?: entry.packageName,
                                ),
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
internal fun feedbackText(feedback: AppRuleFeedback, packageName: String?): String =
    when (feedback) {
        AppRuleFeedback.ADDED -> stringResource(R.string.apps_feedback_added, packageName.orEmpty())
        AppRuleFeedback.INVALID -> stringResource(R.string.apps_feedback_invalid)
        AppRuleFeedback.NOT_INSTALLED -> stringResource(R.string.apps_feedback_not_installed, packageName.orEmpty())
        AppRuleFeedback.DUPLICATE -> stringResource(R.string.apps_feedback_duplicate, packageName.orEmpty())
        AppRuleFeedback.REJECTED_ACTIVE -> stringResource(R.string.apps_feedback_rejected_active)
    }

@Composable
private fun ModeOption(
    selected: Boolean,
    enabled: Boolean,
    label: String,
    description: String,
    tag: String,
    onSelect: () -> Unit,
) {
    Row(
        modifier = Modifier
            .fillMaxWidth()
            .selectable(selected = selected, enabled = enabled, role = Role.RadioButton, onClick = onSelect)
            .padding(vertical = 4.dp)
            .testTag(tag),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        RadioButton(selected = selected, onClick = null, enabled = enabled)
        Column(modifier = Modifier.padding(start = 12.dp)) {
            Text(text = label, style = MaterialTheme.typography.bodyLarge)
            Text(
                text = description,
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
    }
}
