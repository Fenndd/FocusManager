package com.focusmanager.android.notifications

import com.focusmanager.android.R
import com.focusmanager.android.notifications.BlockedNoticeSaveResult.SAVED
import com.focusmanager.android.notifications.BlockedNoticeSaveResult.UNAVAILABLE as SAVE_UNAVAILABLE
import com.focusmanager.android.notifications.BlockedNoticeSetting.DISABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.ENABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.NO_SAVED_CHOICE
import com.focusmanager.android.notifications.BlockedNoticeSetting.UNAVAILABLE
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotSame
import org.junit.Assert.assertNull
import org.junit.Test

class BlockedNoticeSettingControlTest {
    @Test
    fun confirmedDefaultAndExplicitChoicesHaveDistinctCopyAndAccurateSwitches() {
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_default_on, true, true),
            BlockedNoticeSettingControlState(NO_SAVED_CHOICE).presentation(),
        )
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_enabled, true, true),
            BlockedNoticeSettingControlState(ENABLED).presentation(),
        )
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_disabled, false, true),
            BlockedNoticeSettingControlState(DISABLED).presentation(),
        )
    }

    @Test
    fun unavailableObservationIsNeitherOffNorDefaultAndOffersNoWrite() {
        val state = BlockedNoticeSettingControlState(UNAVAILABLE)
        assertEquals(BlockedNoticeControlPresentation(R.string.blocked_notice_control_unavailable, retryRead = true), state.presentation())
        assertNull(state.requestSave(true))
        assertNull(state.requestSave(false))
    }

    @Test
    fun pendingRetainsPriorChoiceAndRejectsDuplicateOrDifferentRequests() {
        val state = BlockedNoticeSettingControlState(NO_SAVED_CHOICE)
        assertNull(state.requestSave(true))
        val intent = checkNotNull(state.requestSave(false))
        assertEquals(false, intent.enabled)
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_saving, checked = true),
            state.presentation(),
        )
        assertNull(state.requestSave(false))
        assertNull(state.requestSave(true))
        state.completeSave(BlockedNoticeSaveIntent(false), SAVED)
        assertEquals(R.string.blocked_notice_control_saving, state.presentation().status)

        state.completeSave(intent, SAVED)
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_disabled, false, true),
            state.presentation(),
        )
        state.completeSave(intent, SAVE_UNAVAILABLE)
        assertEquals(R.string.blocked_notice_control_disabled, state.presentation().status)
    }

    @Test
    fun indeterminateOptOutHidesOldCheckAndRetryDoesNotReuseReceipt() {
        val state = BlockedNoticeSettingControlState(ENABLED)
        val first = checkNotNull(state.requestSave(false))
        state.completeSave(first, SAVE_UNAVAILABLE)
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_save_unconfirmed, retryEnabled = false),
            state.presentation(),
        )
        assertNull(state.requestSave(true))

        val retry = checkNotNull(state.requestSave(false))
        assertNotSame(first, retry)
        assertEquals(BlockedNoticeControlPresentation(R.string.blocked_notice_control_saving), state.presentation())
        state.completeSave(first, SAVED)
        assertEquals(BlockedNoticeControlPresentation(R.string.blocked_notice_control_saving), state.presentation())
        assertNull(state.requestSave(false))

        state.completeSave(retry, SAVED)
        assertEquals(R.string.blocked_notice_control_disabled, state.presentation().status)
    }

    @Test
    fun anUnconfirmedEnableNeverLooksEnabledEvenAcrossFailedRetries() {
        val state = BlockedNoticeSettingControlState(DISABLED)
        val first = checkNotNull(state.requestSave(true))
        assertEquals(false, state.presentation().checked)
        state.completeSave(first, SAVE_UNAVAILABLE)

        val failed = BlockedNoticeControlPresentation(
            R.string.blocked_notice_control_save_unconfirmed, retryEnabled = true,
        )
        assertEquals(failed, state.presentation())
        val retry = checkNotNull(state.requestSave(true))
        state.completeSave(retry, SAVE_UNAVAILABLE)
        assertEquals(failed, state.presentation())

        val anotherRetry = checkNotNull(state.requestSave(true))
        state.completeSave(anotherRetry, SAVED)
        assertEquals(
            BlockedNoticeControlPresentation(R.string.blocked_notice_control_enabled, true, true),
            state.presentation(),
        )
    }

    private fun BlockedNoticeSettingControlState.presentation() = snapshot.toPresentation()
}
