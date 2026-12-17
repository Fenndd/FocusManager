package com.focusmanager.android.ui.sites

import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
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
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material.icons.filled.Delete
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import com.focusmanager.android.sites.SiteListMode

/**
 * Localized website rule editor (T112): list mode, SITE-003 input, SM-006 empty-list warning,
 * read-only state while the session is active (SM-005/B1) and truthful enforcement readiness.
 * There is intentionally no VPN control or filtering-method selector (owner decision D3).
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun SiteRulesScreen(
    state: SiteRulesUiState,
    onAddPattern: (input: String, onAdded: () -> Unit) -> Unit,
    onRemovePattern: (String) -> Unit,
    onModeSelected: (SiteListMode) -> Unit,
    onInputChanged: () -> Unit,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
    showModeSelector: Boolean = true,
    actionPending: Boolean = false,
    feedbackOverride: String? = null,
    @StringRes emptyWarning: Int = R.string.sites_empty_warning,
) {
    BackHandler(onBack = onBack)
    var input by rememberSaveable { mutableStateOf("") }
    val editable = state.isLoaded && !state.isReadOnly && !actionPending
    val submit = { if (editable) onAddPattern(input) { input = "" } }

    Scaffold(
        modifier = modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = { Text(text = stringResource(R.string.sites_screen_title)) },
                navigationIcon = {
                    IconButton(onClick = onBack, modifier = Modifier.testTag("sites_back")) {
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
                    title = stringResource(R.string.sites_readiness_title),
                    body = stringResource(R.string.sites_readiness_not_available),
                    containerColor = MaterialTheme.colorScheme.surfaceVariant,
                    tag = "sites_readiness",
                )
            }

            if (state.isReadOnly) {
                item {
                    NoticeCard(
                        title = stringResource(R.string.sites_read_only_title),
                        body = stringResource(R.string.sites_read_only_body),
                        containerColor = MaterialTheme.colorScheme.secondaryContainer,
                        tag = "sites_read_only",
                    )
                }
            }

            if (showModeSelector) {
                item {
                    Text(
                        text = stringResource(R.string.sites_mode_title),
                        style = MaterialTheme.typography.titleMedium,
                    )
                    Column(modifier = Modifier.selectableGroup()) {
                        ModeOption(
                            selected = state.mode == SiteListMode.ALLOWLIST,
                            enabled = editable,
                            label = stringResource(R.string.sites_mode_allowlist),
                            description = stringResource(R.string.sites_mode_allowlist_description),
                            tag = "sites_mode_allowlist",
                            onSelect = { onModeSelected(SiteListMode.ALLOWLIST) },
                        )
                        ModeOption(
                            selected = state.mode == SiteListMode.BLOCKLIST,
                            enabled = editable,
                            label = stringResource(R.string.sites_mode_blocklist),
                            description = stringResource(R.string.sites_mode_blocklist_description),
                            tag = "sites_mode_blocklist",
                            onSelect = { onModeSelected(SiteListMode.BLOCKLIST) },
                        )
                    }
                }
            }

            item {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    OutlinedTextField(
                        value = input,
                        onValueChange = {
                            input = it
                            onInputChanged()
                        },
                        enabled = editable,
                        singleLine = true,
                        label = { Text(text = stringResource(R.string.sites_input_label)) },
                        supportingText = { Text(text = stringResource(R.string.sites_input_hint)) },
                        keyboardOptions = KeyboardOptions(
                            keyboardType = KeyboardType.Uri,
                            imeAction = ImeAction.Done,
                        ),
                        keyboardActions = KeyboardActions(onDone = { submit() }),
                        modifier = Modifier
                            .weight(1f)
                            .testTag("sites_input"),
                    )
                    Button(
                        onClick = submit,
                        enabled = editable && input.isNotBlank(),
                        modifier = Modifier.testTag("sites_add"),
                    ) {
                        Text(text = stringResource(R.string.sites_add_button))
                    }
                }
            }

            if (feedbackOverride != null) {
                item { Text(feedbackOverride, color = MaterialTheme.colorScheme.error) }
            } else state.feedback?.let { feedback ->
                item {
                    val isError = feedback != SiteRuleFeedback.ADDED
                    Text(
                        text = feedbackText(feedback, state.feedbackPattern),
                        color = if (isError) MaterialTheme.colorScheme.error else Color.Unspecified,
                        style = MaterialTheme.typography.bodyMedium,
                        modifier = Modifier.testTag("sites_feedback"),
                    )
                }
            }

            if (state.showEmptyListWarning) {
                item {
                    NoticeCard(
                        title = stringResource(R.string.sites_empty_title),
                        body = stringResource(emptyWarning),
                        containerColor = MaterialTheme.colorScheme.tertiaryContainer,
                        tag = "sites_empty_warning",
                    )
                }
            } else {
                item {
                    Text(
                        text = stringResource(R.string.sites_list_title, state.patterns.size),
                        style = MaterialTheme.typography.titleMedium,
                    )
                }
                items(state.patterns, key = { it }) { pattern ->
                    Row(
                        modifier = Modifier
                            .fillMaxWidth()
                            .testTag("sites_pattern_$pattern"),
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        Text(
                            text = pattern,
                            style = MaterialTheme.typography.bodyLarge,
                            modifier = Modifier.weight(1f),
                        )
                        IconButton(
                            onClick = { onRemovePattern(pattern) },
                            enabled = editable,
                        ) {
                            Icon(
                                imageVector = Icons.Filled.Delete,
                                contentDescription = stringResource(R.string.sites_remove_description, pattern),
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun feedbackText(feedback: SiteRuleFeedback, pattern: String?): String =
    when (feedback) {
        SiteRuleFeedback.ADDED -> stringResource(R.string.sites_feedback_added, pattern.orEmpty())
        SiteRuleFeedback.INVALID -> stringResource(R.string.sites_feedback_invalid)
        SiteRuleFeedback.DUPLICATE -> stringResource(R.string.sites_feedback_duplicate, pattern.orEmpty())
        SiteRuleFeedback.REJECTED_ACTIVE -> stringResource(R.string.sites_feedback_rejected_active)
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

@Composable
private fun NoticeCard(
    title: String,
    body: String,
    containerColor: Color,
    tag: String,
) {
    Card(
        modifier = Modifier
            .fillMaxWidth()
            .testTag(tag),
        colors = CardDefaults.cardColors(containerColor = containerColor),
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            Text(text = title, style = MaterialTheme.typography.titleSmall)
            Text(text = body, style = MaterialTheme.typography.bodySmall)
        }
    }
}
