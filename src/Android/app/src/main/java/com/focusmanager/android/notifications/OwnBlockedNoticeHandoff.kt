package com.focusmanager.android.notifications

import java.util.concurrent.CancellationException

/** Supplied by a synthetic caller. This is not permission, channel creation or an OS probe. */
internal enum class OwnNoticeRouteObservation { READY, UNSUPPORTED, UNAVAILABLE }

/** A fake port's submission outcome only. None of these values reports OS delivery. */
internal enum class OwnNoticePortReceipt {
    ACCEPTED_FOR_SUBMISSION,
    REJECTED,
    UNAVAILABLE,
    DUPLICATE,
    OUTCOME_UNKNOWN,
}

/**
 * Dedicated FocusManager blocking-notice port. No alternative route (foreground service or
 * CNT-003). Its argument cannot carry target identity, recipient, action or third-party content.
 */
internal fun interface OwnBlockedNoticePort {
    fun offer(text: BlockedNoticeText): OwnNoticePortReceipt
}

internal sealed interface OwnNoticeHandoffResult {
    data class NotRoutable(val observation: OwnNoticeRouteObservation) : OwnNoticeHandoffResult
    data object NoConfirmedBlock : OwnNoticeHandoffResult
    data class Withheld(val decision: NoticeDecision) : OwnNoticeHandoffResult
    data class PortOutcome(val receipt: OwnNoticePortReceipt) : OwnNoticeHandoffResult
}

/** Synthetic isolated handoff. No runtime owner or Android notifications API is wired. */
internal class OwnBlockedNoticeHandoff(
    private val presenter: BlockedNoticePresenter = BlockedNoticePresenter(),
    private val port: OwnBlockedNoticePort,
) {
    fun consider(
        evidence: OwnBlockEvidence?,
        setting: BlockedNoticeSetting,
        activeSession: Boolean?,
        elapsedRealtimeMs: Long?,
        route: OwnNoticeRouteObservation,
    ): OwnNoticeHandoffResult {
        // With no confirmed path, do not consume an admission or change the gate's clock.
        if (route != OwnNoticeRouteObservation.READY) return OwnNoticeHandoffResult.NotRoutable(route)
        return when (val presentation = presenter.evaluate(evidence, setting, activeSession, elapsedRealtimeMs)) {
            BlockedNoticePresentation.NoConfirmedBlock -> OwnNoticeHandoffResult.NoConfirmedBlock
            is BlockedNoticePresentation.Withheld -> OwnNoticeHandoffResult.Withheld(presentation.decision)
            is BlockedNoticePresentation.Candidate -> offer(presentation.text)
        }
    }

    private fun offer(text: BlockedNoticeText): OwnNoticeHandoffResult.PortOutcome {
        val receipt = try {
            port.offer(text)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (interrupted: InterruptedException) {
            throw interrupted
        } catch (_: Exception) {
            OwnNoticePortReceipt.OUTCOME_UNKNOWN
        }
        // Admission already governs NTF-002. The port's answer cannot reset or retry the gate.
        return OwnNoticeHandoffResult.PortOutcome(receipt)
    }
}
