package com.focusmanager.android.notifications

import androidx.annotation.StringRes
import com.focusmanager.android.R
import java.util.UUID

/** Resolve a known absent preference differently from a failed or indeterminate read (E8). */
internal enum class BlockedNoticeSetting(val enabled: Boolean?) {
    NO_SAVED_CHOICE(true),
    ENABLED(true),
    DISABLED(false),
    UNAVAILABLE(null),
}

/** The kind used by NTF-002 follows from the proven reason, not a caller-supplied label. */
internal enum class OwnBlockedReason(val kind: BlockedNoticeKind) {
    APP_ON_BLOCKLIST(BlockedNoticeKind.APPLICATION),
    APP_OUTSIDE_ALLOWLIST(BlockedNoticeKind.APPLICATION),
    WEBSITE_RULE_DENIAL(BlockedNoticeKind.WEBSITE),
    CONTENT_KEYWORD_MATCH(BlockedNoticeKind.CONTENT),
    CONTENT_SECTION_MATCH(BlockedNoticeKind.CONTENT),
}

/**
 * Supply evidence only for a confirmed FocusManager block with a stable opaque target ID.
 * No acquisition, confirmation, or translation of platform events happens at this boundary.
 */
internal data class OwnBlockEvidence(val opaqueTargetId: UUID, val reason: OwnBlockedReason)

internal enum class BlockedNoticeText(
    @StringRes val title: Int,
    @StringRes val explanation: Int,
) {
    APP_ON_BLOCKLIST(R.string.blocked_notice_app_title, R.string.blocked_notice_app_blocklist),
    APP_OUTSIDE_ALLOWLIST(R.string.blocked_notice_app_title, R.string.blocked_notice_app_allowlist),
    WEBSITE_RULE_DENIAL(R.string.blocked_notice_website_title, R.string.blocked_notice_website_rule),
    CONTENT_KEYWORD_MATCH(R.string.blocked_notice_content_title, R.string.blocked_notice_content_keyword),
    CONTENT_SECTION_MATCH(R.string.blocked_notice_section_title, R.string.blocked_notice_content_section),
}

internal sealed interface BlockedNoticePresentation {
    data object NoConfirmedBlock : BlockedNoticePresentation
    data class Withheld(val decision: NoticeDecision) : BlockedNoticePresentation

    /** Category and reason only; no target identity or formatting arguments. Not a delivery receipt. */
    data class Candidate(val text: BlockedNoticeText) : BlockedNoticePresentation
}

/** NTF-001 copy for NTF-002 admissions. This has no caller in the Android runtime. */
internal class BlockedNoticePresenter(
    private val gate: BlockedNoticeDeduplicator = BlockedNoticeDeduplicator(),
) {
    fun evaluate(
        evidence: OwnBlockEvidence?,
        setting: BlockedNoticeSetting,
        activeSession: Boolean?,
        elapsedRealtimeMs: Long?,
    ): BlockedNoticePresentation {
        if (evidence == null) return BlockedNoticePresentation.NoConfirmedBlock

        val reason = evidence.reason
        val decision = gate.evaluate(
            BlockedNoticeTarget(reason.kind, evidence.opaqueTargetId),
            setting.enabled,
            activeSession,
            elapsedRealtimeMs,
        )
        if (decision != NoticeDecision.EMIT_CANDIDATE) {
            return BlockedNoticePresentation.Withheld(decision)
        }
        val text = when (reason) {
            OwnBlockedReason.APP_ON_BLOCKLIST -> BlockedNoticeText.APP_ON_BLOCKLIST
            OwnBlockedReason.APP_OUTSIDE_ALLOWLIST -> BlockedNoticeText.APP_OUTSIDE_ALLOWLIST
            OwnBlockedReason.WEBSITE_RULE_DENIAL -> BlockedNoticeText.WEBSITE_RULE_DENIAL
            OwnBlockedReason.CONTENT_KEYWORD_MATCH -> BlockedNoticeText.CONTENT_KEYWORD_MATCH
            OwnBlockedReason.CONTENT_SECTION_MATCH -> BlockedNoticeText.CONTENT_SECTION_MATCH
        }
        return BlockedNoticePresentation.Candidate(text)
    }
}
