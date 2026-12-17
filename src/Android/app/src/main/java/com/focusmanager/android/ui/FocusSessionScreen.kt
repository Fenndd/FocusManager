package com.focusmanager.android.ui

import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import com.focusmanager.android.ui.blocking.AppDetectionPanel
import com.focusmanager.android.ui.blocking.AppDetectionSummary
import java.text.DateFormat
import java.util.Date

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun FocusSessionScreen(
    state: FocusSessionUiState,
    onToggleSession: (Boolean) -> Unit,
    onOpenWebsiteRules: () -> Unit,
    onOpenApps: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val toggleDescription = stringResource(R.string.session_toggle_description)
    val formattedTime = remember(state.updatedAtEpochMs) {
        if (state.updatedAtEpochMs > 0L) {
            DateFormat.getDateTimeInstance(DateFormat.SHORT, DateFormat.MEDIUM)
                .format(Date(state.updatedAtEpochMs))
        } else {
            null
        }
    }

    Scaffold(
        modifier = modifier.fillMaxSize(),
        topBar = {
            TopAppBar(
                title = {
                    Text(text = stringResource(R.string.app_name))
                },
            )
        },
    ) { innerPadding ->
        Column(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding)
                .verticalScroll(rememberScrollState())
                .padding(horizontal = 20.dp, vertical = 16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Text(
                text = stringResource(R.string.session_screen_title),
                style = MaterialTheme.typography.headlineSmall,
            )
            Text(
                text = stringResource(R.string.session_screen_subtitle),
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            Card(
                modifier = Modifier.fillMaxWidth(),
                colors = CardDefaults.cardColors(
                    containerColor = if (state.isSessionActive) {
                        MaterialTheme.colorScheme.primaryContainer
                    } else {
                        MaterialTheme.colorScheme.surfaceVariant
                    },
                ),
            ) {
                Column(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(16.dp),
                    verticalArrangement = Arrangement.spacedBy(12.dp),
                ) {
                    Row(
                        modifier = Modifier.fillMaxWidth(),
                        horizontalArrangement = Arrangement.SpaceBetween,
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        Text(
                            text = stringResource(R.string.session_toggle_label),
                            style = MaterialTheme.typography.titleMedium,
                            modifier = Modifier.weight(1f),
                        )
                        Switch(
                            checked = state.isSessionActive,
                            onCheckedChange = onToggleSession,
                            enabled = state.isLoaded,
                            modifier = Modifier
                                .testTag("session_switch")
                                .semantics {
                                    contentDescription = toggleDescription
                                },
                        )
                    }

                    Text(
                        text = stringResource(
                            if (state.isSessionActive) {
                                R.string.session_status_active
                            } else {
                                R.string.session_status_inactive
                            },
                        ),
                        style = MaterialTheme.typography.titleSmall,
                    )

                    Text(
                        text = stringResource(
                            if (state.isSessionActive) {
                                R.string.session_service_active_note
                            } else {
                                R.string.session_service_inactive_note
                            },
                        ),
                        style = MaterialTheme.typography.bodySmall,
                    )

                    Spacer(modifier = Modifier.height(4.dp))

                    Text(
                        text = if (formattedTime != null) {
                            stringResource(R.string.session_last_updated, formattedTime)
                        } else {
                            stringResource(R.string.session_never_updated)
                        },
                        style = MaterialTheme.typography.labelMedium,
                    )
                }
            }

            AppDetectionSummary(state.isSessionActive)

            OutlinedButton(
                onClick = onOpenApps,
                modifier = Modifier
                    .fillMaxWidth()
                    .testTag("open_apps"),
            ) {
                Text(text = stringResource(R.string.session_open_apps))
            }

            OutlinedButton(
                onClick = onOpenWebsiteRules,
                modifier = Modifier
                    .fillMaxWidth()
                    .testTag("open_website_rules"),
            ) {
                Text(text = stringResource(R.string.session_open_sites))
            }

            AppDetectionPanel()
        }
    }
}
