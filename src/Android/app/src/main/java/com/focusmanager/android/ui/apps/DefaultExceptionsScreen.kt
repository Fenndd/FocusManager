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
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.ArrowBack
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import com.focusmanager.android.apps.DefaultFunction
import com.focusmanager.android.apps.ProtectedReason

/**
 * Dedicated Default Exceptions view (APP-005, APP-007, L6). Protected System Components are shown in
 * their own section with no controls; only ordinary defaults can be removed or re-enabled.
 */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun DefaultExceptionsScreen(
    state: DefaultExceptionsUiState,
    onSetRemoved: (DefaultFunction, Boolean) -> Unit,
    onBack: () -> Unit,
    modifier: Modifier = Modifier,
) {
    BackHandler(onBack = onBack)
    val editable = state.isLoaded && !state.isReadOnly

    Scaffold(
        modifier = modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = { Text(text = stringResource(R.string.exceptions_screen_title)) },
                navigationIcon = {
                    IconButton(onClick = onBack, modifier = Modifier.testTag("exceptions_back")) {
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
            if (state.isReadOnly) {
                item {
                    NoticeCard(
                        title = stringResource(R.string.apps_read_only_title),
                        body = stringResource(R.string.exceptions_read_only_body),
                        containerColor = MaterialTheme.colorScheme.secondaryContainer,
                        tag = "exceptions_read_only",
                    )
                }
            }

            item {
                Text(
                    text = stringResource(R.string.exceptions_protected_title),
                    style = MaterialTheme.typography.titleMedium,
                    modifier = Modifier.testTag("exceptions_protected_header"),
                )
                Text(
                    text = stringResource(R.string.exceptions_protected_body),
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            items(state.protectedEntries, key = { "protected_" + it.component.packageName }) { entry ->
                Column(
                    modifier = Modifier
                        .fillMaxWidth()
                        .testTag("protected_${entry.component.packageName}"),
                ) {
                    Text(
                        text = entry.label ?: entry.component.packageName,
                        style = MaterialTheme.typography.bodyLarge,
                    )
                    Text(
                        text = stringResource(R.string.exceptions_package_id, entry.component.packageName),
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                    Text(
                        text = entry.component.reasons.map { reasonText(it) }.joinToString(),
                        style = MaterialTheme.typography.bodySmall,
                    )
                }
            }

            item {
                Text(
                    text = stringResource(R.string.exceptions_default_title),
                    style = MaterialTheme.typography.titleMedium,
                    modifier = Modifier.testTag("exceptions_default_header"),
                )
                Text(
                    text = stringResource(R.string.exceptions_default_body),
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
            if (state.isLoaded && state.defaultEntries.isEmpty()) {
                item {
                    Text(
                        text = stringResource(R.string.exceptions_default_empty),
                        style = MaterialTheme.typography.bodyMedium,
                        modifier = Modifier.testTag("exceptions_default_empty"),
                    )
                }
            }
            items(state.defaultEntries, key = { "default_" + it.exception.function.storageKey }) { entry ->
                val function = entry.exception.function
                val functionName = functionText(function)
                val toggleDescription = stringResource(R.string.exceptions_toggle_description, functionName)
                Row(
                    modifier = Modifier
                        .fillMaxWidth()
                        .testTag("default_${function.storageKey}"),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                ) {
                    Column(modifier = Modifier.weight(1f)) {
                        Text(text = functionName, style = MaterialTheme.typography.bodyLarge)
                        Text(
                            text = entry.label ?: entry.exception.packageName,
                            style = MaterialTheme.typography.bodyMedium,
                        )
                        Text(
                            text = stringResource(R.string.exceptions_package_id, entry.exception.packageName),
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                        Text(
                            text = stringResource(
                                if (entry.exception.isEnabled) {
                                    R.string.exceptions_state_enabled
                                } else {
                                    R.string.exceptions_state_removed
                                },
                            ),
                            style = MaterialTheme.typography.labelMedium,
                            modifier = Modifier.testTag("default_state_${function.storageKey}"),
                        )
                    }
                    Switch(
                        checked = entry.exception.isEnabled,
                        onCheckedChange = { enabled -> onSetRemoved(function, !enabled) },
                        enabled = editable,
                        modifier = Modifier
                            .testTag("default_switch_${function.storageKey}")
                            .semantics { contentDescription = toggleDescription },
                    )
                }
            }

            if (state.rejectedActive) {
                item {
                    Text(
                        text = stringResource(R.string.apps_feedback_rejected_active),
                        color = MaterialTheme.colorScheme.error,
                        style = MaterialTheme.typography.bodyMedium,
                        modifier = Modifier.testTag("exceptions_feedback"),
                    )
                }
            }
        }
    }
}

@Composable
private fun functionText(function: DefaultFunction): String =
    stringResource(
        when (function) {
            DefaultFunction.CONTACTS -> R.string.exceptions_function_contacts
            DefaultFunction.MESSAGES -> R.string.exceptions_function_messages
            DefaultFunction.CLOCK -> R.string.exceptions_function_clock
            DefaultFunction.CALCULATOR -> R.string.exceptions_function_calculator
        },
    )

@Composable
private fun reasonText(reason: ProtectedReason): String =
    stringResource(
        when (reason) {
            ProtectedReason.FOCUSMANAGER -> R.string.exceptions_reason_focusmanager
            ProtectedReason.LAUNCHER -> R.string.exceptions_reason_launcher
            ProtectedReason.SYSTEM_UI -> R.string.exceptions_reason_system_ui
            ProtectedReason.DIALER -> R.string.exceptions_reason_dialer
            ProtectedReason.EMERGENCY_DIALER -> R.string.exceptions_reason_emergency
            ProtectedReason.KEYBOARD -> R.string.exceptions_reason_keyboard
        },
    )
