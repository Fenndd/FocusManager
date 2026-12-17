package com.focusmanager.android.notifications

import com.focusmanager.android.notifications.BlockedNoticeSetting.DISABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.ENABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.NO_SAVED_CHOICE
import com.focusmanager.android.notifications.BlockedNoticeSetting.UNAVAILABLE as SETTING_UNAVAILABLE
import com.focusmanager.android.notifications.OwnNoticeHandoffResult.NoConfirmedBlock
import com.focusmanager.android.notifications.OwnNoticeHandoffResult.NotRoutable
import com.focusmanager.android.notifications.OwnNoticeHandoffResult.PortOutcome
import com.focusmanager.android.notifications.OwnNoticeHandoffResult.Withheld
import com.focusmanager.android.notifications.OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION
import com.focusmanager.android.notifications.OwnNoticePortReceipt.OUTCOME_UNKNOWN
import java.io.IOException
import java.util.UUID
import java.util.concurrent.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.assertThrows
import org.junit.Test

class OwnBlockedNoticeHandoffTest {
    @Test
    fun onlyAValidatedOwnCandidateOffersItsTypedCopyToTheDedicatedPort() {
        val requests = mutableListOf<BlockedNoticeText>()
        val handoff = recorder(requests)
        val example = block(21, OwnBlockedReason.APP_OUTSIDE_ALLOWLIST)
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(example, 0))
        assertEquals(listOf(BlockedNoticeText.APP_OUTSIDE_ALLOWLIST), requests)
    }

    @Test
    fun unsupportedAndUnavailableRouteNeverInvokeThePortOrConsumeAdmission() {
        val requests = mutableListOf<BlockedNoticeText>()
        val handoff = recorder(requests)
        val example = block()
        for (observation in listOf(OwnNoticeRouteObservation.UNSUPPORTED, OwnNoticeRouteObservation.UNAVAILABLE)) {
            assertEquals(NotRoutable(observation), handoff.at(example, Long.MAX_VALUE, route = observation))
        }
        assertEquals(emptyList<BlockedNoticeText>(), requests)
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(example, 0))

        assertEquals(
            NotRoutable(OwnNoticeRouteObservation.UNAVAILABLE),
            handoff.at(example, Long.MAX_VALUE, route = OwnNoticeRouteObservation.UNAVAILABLE),
        )
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(example, 1_999))
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(example, 2_000))
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST, BlockedNoticeText.APP_ON_BLOCKLIST), requests)
    }

    @Test
    fun noEvidenceOptOutUnknownSessionInvalidIdentityAndBadClockProduceNoOffer() {
        val requests = mutableListOf<BlockedNoticeText>()
        val handoff = recorder(requests)
        val example = block()
        assertEquals(NoConfirmedBlock, handoff.at(null, Long.MAX_VALUE))
        assertEquals(Withheld(NoticeDecision.NOT_ENABLED), handoff.at(example, Long.MAX_VALUE, setting = DISABLED))
        assertEquals(
            Withheld(NoticeDecision.NOTICE_SETTING_UNAVAILABLE),
            handoff.at(example, Long.MAX_VALUE, setting = SETTING_UNAVAILABLE),
        )
        assertEquals(
            Withheld(NoticeDecision.NO_ACTIVE_SESSION),
            handoff.at(example, Long.MAX_VALUE, session = false),
        )
        assertEquals(
            Withheld(NoticeDecision.SESSION_STATE_UNAVAILABLE),
            handoff.at(example, Long.MAX_VALUE, session = null),
        )
        assertEquals(Withheld(NoticeDecision.UNIDENTIFIED_TARGET), handoff.at(block(0), Long.MAX_VALUE))
        assertEquals(Withheld(NoticeDecision.CLOCK_UNAVAILABLE), handoff.at(example, null))
        assertEquals(Withheld(NoticeDecision.CLOCK_UNAVAILABLE), handoff.at(example, -1))
        assertEquals(emptyList<BlockedNoticeText>(), requests)
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(example, 0, setting = ENABLED))
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), requests)
    }

    @Test
    fun repeatUsesTheExistingNonSlidingWindowAndKindDespiteChangingReason() {
        val requests = mutableListOf<BlockedNoticeText>()
        val handoff = recorder(requests)
        val example = block()
        val anotherReason = block(reason = OwnBlockedReason.APP_OUTSIDE_ALLOWLIST)
        val sameIdDifferentKind = block(reason = OwnBlockedReason.WEBSITE_RULE_DENIAL)

        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(example, 0))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(anotherReason, 1))
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(sameIdDifferentKind, 1))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(anotherReason, 1_999))
        assertEquals(PortOutcome(ACCEPTED_FOR_SUBMISSION), handoff.at(anotherReason, 2_000))
        assertEquals(
            listOf(
                BlockedNoticeText.APP_ON_BLOCKLIST,
                BlockedNoticeText.WEBSITE_RULE_DENIAL,
                BlockedNoticeText.APP_OUTSIDE_ALLOWLIST,
            ),
            requests,
        )
    }

    @Test
    fun allPortReceiptsStayDistinctFromGateAndNeverCauseAnotherOfferWithinWindow() {
        for (receipt in OwnNoticePortReceipt.entries) {
            var offers = 0
            val handoff = OwnBlockedNoticeHandoff {
                offers += 1
                receipt
            }
            val example = block()

            assertEquals(PortOutcome(receipt), handoff.at(example, 0))
            assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(example, 1_999))
            assertEquals(1, offers)
            assertEquals(PortOutcome(receipt), handoff.at(example, 2_000))
            assertEquals(2, offers)
        }
    }

    @Test
    fun thrownPortFailureStaysUnknownAndDoesNotTriggerFallbackOrRepeat() {
        var offers = 0
        val handoff = OwnBlockedNoticeHandoff {
            offers += 1
            throw IOException("synthetic submission failure")
        }
        val example = block()
        assertEquals(PortOutcome(OUTCOME_UNKNOWN), handoff.at(example, 0))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(example, 1))
        assertEquals(1, offers)
        assertEquals(PortOutcome(OUTCOME_UNKNOWN), handoff.at(example, 2_000))
        assertEquals(2, offers)
    }

    @Test
    fun cancellationPropagatesWithoutRetryOrAdmissionRollback() {
        val cancel = CancellationException("synthetic cancellation")
        var offers = 0
        val handoff = OwnBlockedNoticeHandoff {
            offers += 1
            throw cancel
        }
        val example = block()
        assertSame(cancel, assertThrows(CancellationException::class.java) { handoff.at(example, 0) })
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(example, 1))
        assertEquals(1, offers)
    }

    @Test
    fun interruptedSubmissionPropagatesWithoutRetryOrAdmissionRollback() {
        val interrupted = InterruptedException("synthetic interruption")
        var offers = 0
        val handoff = OwnBlockedNoticeHandoff {
            offers += 1
            throw interrupted
        }
        val example = block()
        assertSame(interrupted, assertThrows(InterruptedException::class.java) { handoff.at(example, 0) })
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), handoff.at(example, 1))
        assertEquals(1, offers)
    }

    private fun recorder(requests: MutableList<BlockedNoticeText>) = OwnBlockedNoticeHandoff { text ->
        requests += text
        ACCEPTED_FOR_SUBMISSION
    }

    private fun OwnBlockedNoticeHandoff.at(
        evidence: OwnBlockEvidence?,
        elapsedRealtimeMs: Long?,
        setting: BlockedNoticeSetting = NO_SAVED_CHOICE,
        session: Boolean? = true,
        route: OwnNoticeRouteObservation = OwnNoticeRouteObservation.READY,
    ) = consider(evidence, setting, session, elapsedRealtimeMs, route)

    private fun block(id: Long = 1, reason: OwnBlockedReason = OwnBlockedReason.APP_ON_BLOCKLIST) =
        OwnBlockEvidence(UUID(0, id), reason)
}
