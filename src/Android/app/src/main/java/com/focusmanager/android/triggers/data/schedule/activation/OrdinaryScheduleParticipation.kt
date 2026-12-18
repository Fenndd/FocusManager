package com.focusmanager.android.triggers.data.schedule.activation

import java.time.DateTimeException
import java.time.Instant

/**
 * This is a reason on an ordinary session, not a second enforcement owner. Never translate this
 * key into a new session, a manual timer identity, or a request to start a service.
 */
internal data class OrdinaryScheduleParticipationKey(
    val profileId: String,
    val sessionId: String,
    val profileRevision: Long,
    val definitionRevision: Long,
    val occurrenceStartUtc: Instant,
) {
    fun opportunity() = VisibleScheduleOpportunity(profileId, definitionRevision, occurrenceStartUtc)
}

internal sealed interface ScheduleParticipationIntent {
    /** Original internal S102 transaction contract, also exercised by its synthetic fixtures. */
    data object ReconcileOrOpenCurrent : ScheduleParticipationIntent
    data class AdmitExact(val start: Instant) : ScheduleParticipationIntent
    data class MaintainExact(val start: Instant) : ScheduleParticipationIntent

    fun canOpen(): Boolean = this !is MaintainExact

    fun accepts(startUtc: String): Boolean = when (this) {
        ReconcileOrOpenCurrent -> true
        is AdmitExact -> start.toString() == startUtc
        is MaintainExact -> start.toString() == startUtc
    }
}

/** Room invalidation projection; notably excludes checkpoint progress. */
internal data class OrdinaryParticipationIdentity(
    val profileId: String,
    val sessionId: String,
    val profileRevision: Long,
    val definitionRevision: Long,
    val occurrenceStartUtc: String,
) {
    fun keyOrNull(): OrdinaryScheduleParticipationKey? {
        val start = try { Instant.parse(occurrenceStartUtc) } catch (_: DateTimeException) { return null }
        if (start.toString() != occurrenceStartUtc || profileId.isEmpty() || sessionId.isEmpty() ||
            definitionRevision < 1L || profileRevision < definitionRevision
        ) return null
        return OrdinaryScheduleParticipationKey(profileId, sessionId, profileRevision, definitionRevision, start)
    }
}
