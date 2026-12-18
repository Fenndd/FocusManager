package com.focusmanager.android.notifications

import com.focusmanager.android.notifications.OwnBlockedNoticeChannelState.ABSENT
import com.focusmanager.android.notifications.OwnBlockedNoticeChannelState.DISABLED
import com.focusmanager.android.notifications.OwnBlockedNoticeChannelState.ENABLED
import com.focusmanager.android.notifications.OwnBlockedNoticeChannelState.UNKNOWN
import com.focusmanager.android.notifications.OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION
import com.focusmanager.android.notifications.OwnNoticePortReceipt.OUTCOME_UNKNOWN
import com.focusmanager.android.notifications.OwnNoticePortReceipt.REJECTED
import com.focusmanager.android.notifications.OwnNoticePortReceipt.UNAVAILABLE
import java.util.concurrent.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertThrows
import org.junit.Test

class AndroidOwnBlockedNoticePortTest {
    @Test
    fun api26And32IgnoreRuntimeGrantButRespectAppAndChannel() {
        for (api in listOf(26, 32)) {
            val fake = FakePlatform(permission = false)
            assertEquals(ACCEPTED_FOR_SUBMISSION, AndroidOwnBlockedNoticePort(api, fake).offer(text))
            assertEquals(listOf("app", "channel", "submit"), fake.calls)
            assertEquals(listOf(text), fake.submissions)
        }
    }

    @Test
    fun unsupportedApiAndDeniedOrUnknownRuntimeGrantDoNotTouchThePlatformRoute() {
        val unsupported = FakePlatform()
        assertEquals(UNAVAILABLE, AndroidOwnBlockedNoticePort(25, unsupported).offer(text))
        assertEquals(emptyList<String>(), unsupported.calls)
        for (api in listOf(33, 36)) {
            for ((permission, expected) in listOf(false to REJECTED, null to UNAVAILABLE)) {
                val fake = FakePlatform(permission = permission, channel = ABSENT)
                assertEquals(expected, AndroidOwnBlockedNoticePort(api, fake).offer(text))
                assertEquals(listOf("permission"), fake.calls)
            }
        }
    }

    @Test
    fun deniedOrUnreadableAppVisibilityDoesNotLookUpOrCreateTheChannel() {
        for ((visibility, expected) in listOf(false to REJECTED, null to UNAVAILABLE)) {
            val fake = FakePlatform(appEnabled = visibility, channel = ABSENT)
            assertEquals(expected, AndroidOwnBlockedNoticePort(36, fake).offer(text))
            assertEquals(listOf("permission", "app"), fake.calls)
        }
    }

    @Test
    fun disabledOrUnknownExistingChannelIsNeverRecreated() {
        for ((state, expected) in listOf(DISABLED to REJECTED, UNKNOWN to UNAVAILABLE)) {
            val fake = FakePlatform(channel = state)
            assertEquals(expected, AndroidOwnBlockedNoticePort(33, fake).offer(text))
            assertEquals(listOf("permission", "app", "channel"), fake.calls)
        }
    }

    @Test
    fun routeObservationDoesNotCreateSubmitOrReadPastAnUnavailableGrant() {
        for ((channel, expected) in listOf(
            ABSENT to OwnNoticeRouteObservation.READY, ENABLED to OwnNoticeRouteObservation.READY,
            DISABLED to OwnNoticeRouteObservation.UNAVAILABLE, UNKNOWN to OwnNoticeRouteObservation.UNAVAILABLE,
        )) {
            val fake = FakePlatform(channel = channel)
            assertEquals(expected, AndroidOwnBlockedNoticePort(36, fake).observeRoute())
            assertEquals(listOf("permission", "app", "channel"), fake.calls)
        }
        val denied = FakePlatform(permission = false, channel = ABSENT)
        assertEquals(OwnNoticeRouteObservation.UNAVAILABLE, AndroidOwnBlockedNoticePort(33, denied).observeRoute())
        assertEquals(listOf("permission"), denied.calls)
        val failedRead = FakePlatform(failChannelRead = IllegalStateException("synthetic read failure"))
        assertEquals(OwnNoticeRouteObservation.UNAVAILABLE, AndroidOwnBlockedNoticePort(26, failedRead).observeRoute())
        assertEquals(listOf("app", "channel"), failedRead.calls)
    }

    @Test
    fun absentChannelIsCreatedOnceAndConfirmedBeforeOneSubmission() {
        val fake = FakePlatform(channel = ABSENT)
        assertEquals(ACCEPTED_FOR_SUBMISSION, AndroidOwnBlockedNoticePort(33, fake).offer(text))
        assertEquals(
            listOf("permission", "app", "channel", "create", "permission", "app", "channel", "submit"),
            fake.calls,
        )
        assertEquals(listOf(text), fake.submissions)
    }

    @Test
    fun newlyBlockedOrStillAbsentChannelAndRevokedGrantStopWithoutFallback() {
        for ((state, expected) in listOf(DISABLED to REJECTED, ABSENT to UNAVAILABLE, UNKNOWN to UNAVAILABLE)) {
            val fake = FakePlatform(channel = ABSENT, onCreate = { channel = state })
            assertEquals(expected, AndroidOwnBlockedNoticePort(36, fake).offer(text))
            assertEquals(listOf("permission", "app", "channel", "create", "permission", "app", "channel"), fake.calls)
            assertEquals(emptyList<BlockedNoticeText>(), fake.submissions)
        }

        val revoked = FakePlatform(channel = ABSENT, onCreate = { permission = false })
        assertEquals(REJECTED, AndroidOwnBlockedNoticePort(36, revoked).offer(text))
        assertEquals(listOf("permission", "app", "channel", "create", "permission"), revoked.calls)
    }

    @Test
    fun failedReadOrCreateIsUnavailableAndFailedSubmissionIsNeverRetried() {
        val badRead = FakePlatform(failChannelRead = IllegalStateException("synthetic read failure"))
        assertEquals(UNAVAILABLE, AndroidOwnBlockedNoticePort(36, badRead).offer(text))
        assertEquals(listOf("permission", "app", "channel"), badRead.calls)

        val badCreate = FakePlatform(channel = ABSENT, onCreate = { throw SecurityException("synthetic creation failure") })
        assertEquals(UNAVAILABLE, AndroidOwnBlockedNoticePort(36, badCreate).offer(text))
        assertEquals(listOf("permission", "app", "channel", "create"), badCreate.calls)

        for ((failure, expected) in listOf(
            SecurityException("synthetic denied submission") to REJECTED,
            IllegalStateException("synthetic uncertain submission") to OUTCOME_UNKNOWN,
        )) {
            val fake = FakePlatform(failSubmission = failure)
            assertEquals(expected, AndroidOwnBlockedNoticePort(36, fake).offer(text))
            assertEquals(listOf("permission", "app", "channel", "submit"), fake.calls)
            assertEquals(listOf(text), fake.submissions)
        }
    }

    @Test
    fun cancellationEscapesAndDoesNotTriggerAnotherReadOrSubmission() {
        val cancelled = CancellationException("synthetic cancellation")
        val fake = FakePlatform(failSubmission = cancelled)
        val caught = assertThrows(CancellationException::class.java) {
            AndroidOwnBlockedNoticePort(36, fake).offer(text)
        }
        assertSame(cancelled, caught)
        assertEquals(listOf("permission", "app", "channel", "submit"), fake.calls)
    }

    private class FakePlatform(
        var permission: Boolean? = true,
        private val appEnabled: Boolean? = true,
        var channel: OwnBlockedNoticeChannelState = ENABLED,
        private val onCreate: FakePlatform.() -> Unit = { this.channel = ENABLED },
        private val failChannelRead: RuntimeException? = null,
        private val failSubmission: RuntimeException? = null,
    ) : OwnBlockedNoticePlatform {
        val calls = mutableListOf<String>()
        val submissions = mutableListOf<BlockedNoticeText>()

        override fun postNotificationsGranted() = permission.also { calls += "permission" }
        override fun appNotificationsEnabled() = appEnabled.also { calls += "app" }
        override fun channelState(): OwnBlockedNoticeChannelState {
            calls += "channel"
            failChannelRead?.let { throw it }
            return channel
        }

        override fun createChannel() {
            calls += "create"
            onCreate()
        }

        override fun submitNotice(text: BlockedNoticeText): OwnNoticePortReceipt {
            calls += "submit"
            submissions += text
            failSubmission?.let { throw it }
            return ACCEPTED_FOR_SUBMISSION
        }
    }

    private val text = BlockedNoticeText.WEBSITE_RULE_DENIAL
}
