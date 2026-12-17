package com.focusmanager.android.notifications

import com.focusmanager.android.notifications.BlockedNoticePresentation.Candidate
import com.focusmanager.android.notifications.BlockedNoticePresentation.NoConfirmedBlock
import com.focusmanager.android.notifications.BlockedNoticePresentation.Withheld
import java.util.UUID
import org.junit.Assert.assertEquals
import org.junit.Test

class BlockedNoticePresenterTest {
    @Test
    fun eachConfirmedReasonProducesCategoryAndExplanationOnly() {
        val mappings = mapOf(
            OwnBlockedReason.APP_ON_BLOCKLIST to BlockedNoticeText.APP_ON_BLOCKLIST,
            OwnBlockedReason.APP_OUTSIDE_ALLOWLIST to BlockedNoticeText.APP_OUTSIDE_ALLOWLIST,
            OwnBlockedReason.WEBSITE_RULE_DENIAL to BlockedNoticeText.WEBSITE_RULE_DENIAL,
            OwnBlockedReason.CONTENT_KEYWORD_MATCH to BlockedNoticeText.CONTENT_KEYWORD_MATCH,
            OwnBlockedReason.CONTENT_SECTION_MATCH to BlockedNoticeText.CONTENT_SECTION_MATCH,
        )
        assertEquals(OwnBlockedReason.entries.toSet(), mappings.keys)
        val presenter = BlockedNoticePresenter()
        mappings.entries.forEachIndexed { index, (reason, text) ->
            assertEquals(Candidate(text), presenter.evaluate(evidence(index + 1L, reason), 0))
        }
    }

    @Test
    fun knownAbsentChoiceAndExplicitOnAdmitButExplicitOffAndFailedReadAreDistinct() {
        val presenter = BlockedNoticePresenter()
        val block = evidence(1)
        assertEquals(
            Withheld(NoticeDecision.NOT_ENABLED),
            presenter.evaluate(block, Long.MAX_VALUE, BlockedNoticeSetting.DISABLED),
        )
        assertEquals(
            Withheld(NoticeDecision.NOTICE_SETTING_UNAVAILABLE),
            presenter.evaluate(block, Long.MAX_VALUE, BlockedNoticeSetting.UNAVAILABLE),
        )
        assertEquals(
            Candidate(BlockedNoticeText.APP_ON_BLOCKLIST),
            presenter.evaluate(block, 0, BlockedNoticeSetting.NO_SAVED_CHOICE),
        )
        assertEquals(
            Withheld(NoticeDecision.REPEAT_SUPPRESSED),
            presenter.evaluate(block, 1_999, BlockedNoticeSetting.ENABLED),
        )
        assertEquals(
            Candidate(BlockedNoticeText.APP_ON_BLOCKLIST),
            presenter.evaluate(block, 2_000, BlockedNoticeSetting.ENABLED),
        )
    }

    @Test
    fun absentEvidenceAndInactiveOrUnreadableSessionsDoNotConsumeGateState() {
        val presenter = BlockedNoticePresenter(BlockedNoticeDeduplicator(capacity = 1))
        val block = evidence(1)
        assertEquals(NoConfirmedBlock, presenter.evaluate(null, Long.MAX_VALUE))
        assertEquals(
            Withheld(NoticeDecision.NO_ACTIVE_SESSION),
            presenter.evaluate(block, Long.MAX_VALUE, activeSession = false),
        )
        assertEquals(
            Withheld(NoticeDecision.SESSION_STATE_UNAVAILABLE),
            presenter.evaluate(block, Long.MAX_VALUE, activeSession = null),
        )
        val expected = Candidate(BlockedNoticeText.APP_ON_BLOCKLIST)
        assertEquals(expected, presenter.evaluate(block, 0))
        assertEquals(NoConfirmedBlock, presenter.evaluate(null, Long.MAX_VALUE))
        assertEquals(expected, presenter.evaluate(block, 2_000))
    }

    @Test
    fun aChangedReasonDoesNotBypassTheRepeatWindowAndKindSeparatesTheSameId() {
        val presenter = BlockedNoticePresenter()
        val block = evidence(1, OwnBlockedReason.APP_ON_BLOCKLIST)
        val differentReason = evidence(1, OwnBlockedReason.APP_OUTSIDE_ALLOWLIST)
        val anotherKind = evidence(1, OwnBlockedReason.WEBSITE_RULE_DENIAL)
        val content = evidence(1, OwnBlockedReason.CONTENT_KEYWORD_MATCH)
        val section = evidence(1, OwnBlockedReason.CONTENT_SECTION_MATCH)

        assertEquals(Candidate(BlockedNoticeText.APP_ON_BLOCKLIST), presenter.evaluate(block, 0))
        assertEquals(Candidate(BlockedNoticeText.CONTENT_KEYWORD_MATCH), presenter.evaluate(content, 0))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), presenter.evaluate(differentReason, 1))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), presenter.evaluate(section, 1))
        assertEquals(Candidate(BlockedNoticeText.WEBSITE_RULE_DENIAL), presenter.evaluate(anotherKind, 1))
        assertEquals(Withheld(NoticeDecision.REPEAT_SUPPRESSED), presenter.evaluate(differentReason, 1_999))
        assertEquals(Candidate(BlockedNoticeText.APP_OUTSIDE_ALLOWLIST), presenter.evaluate(differentReason, 2_000))
        assertEquals(Candidate(BlockedNoticeText.CONTENT_SECTION_MATCH), presenter.evaluate(section, 2_000))
    }

    @Test
    fun unavailableClockInvalidTargetAndFullGateDoNotProduceCopy() {
        val presenter = BlockedNoticePresenter(BlockedNoticeDeduplicator(capacity = 1))
        val valid = evidence(1)
        val other = evidence(2)
        assertEquals(Withheld(NoticeDecision.UNIDENTIFIED_TARGET), presenter.evaluate(evidence(0), Long.MAX_VALUE))
        assertEquals(Withheld(NoticeDecision.CLOCK_UNAVAILABLE), presenter.evaluate(valid, null))
        assertEquals(Withheld(NoticeDecision.CLOCK_UNAVAILABLE), presenter.evaluate(valid, -1))
        assertEquals(Candidate(BlockedNoticeText.APP_ON_BLOCKLIST), presenter.evaluate(valid, 1))
        assertEquals(Withheld(NoticeDecision.CAPACITY_REACHED), presenter.evaluate(other, 2_000))
        assertEquals(Withheld(NoticeDecision.CLOCK_UNAVAILABLE), presenter.evaluate(other, 1_999))
        assertEquals(Candidate(BlockedNoticeText.APP_ON_BLOCKLIST), presenter.evaluate(other, 2_001))
    }

    private fun BlockedNoticePresenter.evaluate(
        evidence: OwnBlockEvidence?,
        time: Long?,
        setting: BlockedNoticeSetting = BlockedNoticeSetting.NO_SAVED_CHOICE,
        activeSession: Boolean? = true,
    ) = evaluate(evidence, setting, activeSession, time)

    private fun evidence(id: Long, reason: OwnBlockedReason = OwnBlockedReason.APP_ON_BLOCKLIST) =
        OwnBlockEvidence(UUID(0, id), reason)
}
