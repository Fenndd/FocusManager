package com.focusmanager.android.notifications

import java.util.UUID

internal enum class BlockedNoticeKind { APPLICATION, WEBSITE, CONTENT }

internal data class BlockedNoticeTarget(
    val kind: BlockedNoticeKind,
    /** Stable opaque identity of the target, never an attempt ID, label, address or message. */
    val id: UUID,
)

internal enum class NoticeDecision {
    EMIT_CANDIDATE,
    REPEAT_SUPPRESSED,
    NOT_ENABLED,
    NOTICE_SETTING_UNAVAILABLE,
    NO_ACTIVE_SESSION,
    SESSION_STATE_UNAVAILABLE,
    UNIDENTIFIED_TARGET,
    CLOCK_UNAVAILABLE,
    CAPACITY_REACHED,
}

/**
 * NTF-002 for FocusManager's own notice/log candidates. No producer, delivery, persistence,
 * third-party messages, statistics or enforcement. Each instance holds one in-memory time domain.
 */
internal class BlockedNoticeDeduplicator(private val capacity: Int = MAX_TRACKED_TARGETS) {
    private val lastAdmitted = mutableMapOf<BlockedNoticeTarget, Long>()
    private var lastObservedMs: Long? = null

    init {
        require(capacity in 1..MAX_TRACKED_TARGETS)
    }

    /**
     * Requires positive evidence for the active session and the notice toggle, plus a validated
     * target and monotonic sample. A future caller must provide one trusted monotonic time domain
     * per instance; this gate cannot detect forward discontinuities. Admission starts the window,
     * but does not acknowledge OS delivery.
     */
    @Synchronized
    fun evaluate(
        target: BlockedNoticeTarget?,
        noticesEnabled: Boolean?,
        activeSession: Boolean?,
        elapsedRealtimeMs: Long?,
    ): NoticeDecision {
        if (noticesEnabled == null) return NoticeDecision.NOTICE_SETTING_UNAVAILABLE
        if (!noticesEnabled) return NoticeDecision.NOT_ENABLED
        if (activeSession == null) return NoticeDecision.SESSION_STATE_UNAVAILABLE
        if (!activeSession) return NoticeDecision.NO_ACTIVE_SESSION
        if (target == null || target.id == UNIDENTIFIED_ID) return NoticeDecision.UNIDENTIFIED_TARGET

        val now = elapsedRealtimeMs ?: return NoticeDecision.CLOCK_UNAVAILABLE
        val lastObserved = lastObservedMs
        if (now < 0 || (lastObserved != null && now < lastObserved)) {
            return NoticeDecision.CLOCK_UNAVAILABLE
        }
        lastObservedMs = now

        // Every stored time is nonnegative and <= now. Subtraction is safe even at Long.MAX_VALUE.
        lastAdmitted.entries.removeAll { now - it.value >= REPEAT_WINDOW_MS }
        if (target in lastAdmitted) return NoticeDecision.REPEAT_SUPPRESSED

        // Keep live repeat keys; evicting one would let a repeat through before its window closed.
        if (lastAdmitted.size >= capacity) return NoticeDecision.CAPACITY_REACHED
        lastAdmitted[target] = now
        return NoticeDecision.EMIT_CANDIDATE
    }

    private companion object {
        const val REPEAT_WINDOW_MS = 2_000L
        const val MAX_TRACKED_TARGETS = 256
        val UNIDENTIFIED_ID = UUID(0, 0)
    }
}
