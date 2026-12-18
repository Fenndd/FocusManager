package com.focusmanager.android.notifications

import androidx.annotation.MainThread
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R

/** An in-process UI request token; results must refer to the same instance. */
internal class BlockedNoticeSaveIntent(val enabled: Boolean)

internal sealed interface BlockedNoticeControlSnapshot {
    data class Observed(val choice: BlockedNoticeSetting) : BlockedNoticeControlSnapshot
    data class Saving(val intent: BlockedNoticeSaveIntent, val previous: BlockedNoticeSetting?) :
        BlockedNoticeControlSnapshot
    data class SaveUnconfirmed(val requestedEnabled: Boolean) : BlockedNoticeControlSnapshot
}

/**
 * Caller-owned detached E8 control, with one outstanding explicit request at a time.
 * Call on the main thread. The caller supplies the initial observation and returns a matched
 * save result; this holder performs no I/O and never retries a write. No runtime owner is wired.
 */
internal class BlockedNoticeSettingControlState(initialChoice: BlockedNoticeSetting) {
    var snapshot: BlockedNoticeControlSnapshot by mutableStateOf<BlockedNoticeControlSnapshot>(BlockedNoticeControlSnapshot.Observed(initialChoice))
        private set

    @MainThread
    fun requestSave(enabled: Boolean): BlockedNoticeSaveIntent? {
        val previous = when (val current = snapshot) {
            is BlockedNoticeControlSnapshot.Observed -> {
                val checked = current.choice.enabled ?: return null
                if (checked == enabled) return null
                current.choice
            }
            is BlockedNoticeControlSnapshot.SaveUnconfirmed -> {
                if (enabled != current.requestedEnabled) return null
                null
            }
            is BlockedNoticeControlSnapshot.Saving -> return null
        }
        // Close the intent gate before a callback, even if another tap uses an old composition.
        return BlockedNoticeSaveIntent(enabled).also {
            snapshot = BlockedNoticeControlSnapshot.Saving(it, previous)
        }
    }

    @MainThread
    fun completeSave(intent: BlockedNoticeSaveIntent, result: BlockedNoticeSaveResult) {
        val pending = snapshot as? BlockedNoticeControlSnapshot.Saving ?: return
        if (intent !== pending.intent) return
        snapshot = when (result) {
            BlockedNoticeSaveResult.SAVED -> BlockedNoticeControlSnapshot.Observed(
                if (intent.enabled) BlockedNoticeSetting.ENABLED else BlockedNoticeSetting.DISABLED,
            )
            BlockedNoticeSaveResult.UNAVAILABLE -> BlockedNoticeControlSnapshot.SaveUnconfirmed(intent.enabled)
        }
    }
}

internal data class BlockedNoticeControlPresentation(
    @StringRes val status: Int,
    val checked: Boolean? = null,
    val editable: Boolean = false,
    val retryEnabled: Boolean? = null,
)

internal fun BlockedNoticeControlSnapshot.toPresentation(): BlockedNoticeControlPresentation = when (this) {
    is BlockedNoticeControlSnapshot.Observed -> when (choice) {
        BlockedNoticeSetting.NO_SAVED_CHOICE ->
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_default_on, true, true)
        BlockedNoticeSetting.ENABLED ->
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_enabled, true, true)
        BlockedNoticeSetting.DISABLED ->
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_disabled, false, true)
        BlockedNoticeSetting.UNAVAILABLE ->
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_unavailable)
    }
    is BlockedNoticeControlSnapshot.Saving ->
        BlockedNoticeControlPresentation(R.string.blocked_notice_control_saving, previous?.enabled)
    is BlockedNoticeControlSnapshot.SaveUnconfirmed ->
        BlockedNoticeControlPresentation(R.string.blocked_notice_control_save_unconfirmed, retryEnabled = requestedEnabled)
}

@Composable
internal fun OwnBlockedNoticeSettings(runtime: OwnBlockedNoticeRuntime) {
    LaunchedEffect(runtime) { runtime.loadOnce() }
    BlockedNoticeSettingControl(runtime.control, runtime::save)
}

@Composable
internal fun BlockedNoticeSettingControl(
    state: BlockedNoticeSettingControlState,
    onSave: (BlockedNoticeSaveIntent) -> Unit,
    modifier: Modifier = Modifier,
) {
    val presentation = state.snapshot.toPresentation()
    fun request(enabled: Boolean) {
        state.requestSave(enabled)?.let(onSave)
    }
    Column(modifier = modifier, verticalArrangement = Arrangement.spacedBy(8.dp)) {
        val checked = presentation.checked
        if (checked == null) {
            BlockedNoticeControlLabels(presentation.status)
        } else {
            Row(
                modifier = Modifier.fillMaxWidth().toggleable(
                    value = checked,
                    enabled = presentation.editable,
                    role = Role.Switch,
                    onValueChange = ::request,
                ),
                horizontalArrangement = Arrangement.spacedBy(12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                BlockedNoticeControlLabels(presentation.status, Modifier.weight(1f))
                Switch(checked = checked, onCheckedChange = null, enabled = presentation.editable)
            }
        }
        presentation.retryEnabled?.let { enabled ->
            Button(onClick = { request(enabled) }) {
                Text(
                    stringResource(
                        if (enabled) R.string.blocked_notice_control_retry_on
                        else R.string.blocked_notice_control_retry_off,
                    ),
                )
            }
        }
    }
}

@Composable
private fun BlockedNoticeControlLabels(@StringRes status: Int, modifier: Modifier = Modifier) {
    Column(modifier = modifier, verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(
            stringResource(R.string.blocked_notice_control_title),
            style = MaterialTheme.typography.titleMedium,
        )
        Text(
            stringResource(status),
            modifier = Modifier.semantics { liveRegion = LiveRegionMode.Polite },
            style = MaterialTheme.typography.bodyMedium,
        )
    }
}
