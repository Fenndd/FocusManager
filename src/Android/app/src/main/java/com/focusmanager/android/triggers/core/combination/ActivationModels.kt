package com.focusmanager.android.triggers.core.combination

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel

/** Declaration order is the fixed tie-break priority when more than one reason starts a session. */
enum class TriggerKind { MANUAL, SCHEDULE, NETWORK_OR_LOCATION, TIME_LIMIT, LAUNCH_LIMIT, AUTO_START }

enum class ActivationState { ACTIVE, INACTIVE, UNAVAILABLE }

enum class ActivationReason {
    UNSPECIFIED, MANUAL_SESSION, SCHEDULE_WINDOW_OPEN, SCHEDULE_CLOSED, SCHEDULE_ALREADY_RAN,
    NETWORK_MATCHED, NETWORK_NOT_MATCHING, NETWORK_GRACE_HOLD, NETWORK_PERMISSION_MISSING,
    NETWORK_OBSERVATION_LOST, NETWORK_NAME_UNREADABLE, NETWORK_NOT_SUPPORTED, NETWORK_GRACE_EXPIRED,
    TIME_LIMIT_EXHAUSTED, LAUNCH_LIMIT_REACHED,
}

enum class ActivationEffect { PROFILE_SESSION, TARGET_BLOCK }

/** A missing observation is not a confirmed departure or new activation. */
data class ActivationReport(
    val sourceId: String,
    val kind: TriggerKind,
    val profileId: String,
    val state: ActivationState,
    val reason: ActivationReason = ActivationReason.UNSPECIFIED,
    val occurrenceId: String? = null,
    val remainingMillis: Long? = null,
    val effect: ActivationEffect = ActivationEffect.PROFILE_SESSION,
)

data class SourceDescriptor(val sourceId: String, val kind: TriggerKind)

data class ProfileTriggerConfiguration(
    val profileId: String,
    val revision: String,
    val sources: List<SourceDescriptor>,
    val protection: ProfileProtectionLevel,
)

enum class ConfigurationResult { APPLIED, UNCHANGED, REJECTED_ACTIVE_PROFILE }

enum class EndByUserResult { ENDED, NO_ACTIVE_SESSION, UNKNOWN_PROFILE }

data class SessionReason(
    val sourceId: String,
    val kind: TriggerKind,
    val occurrenceId: String?,
    val remainingMillis: Long?,
)

data class SessionStartRequest(
    val profileId: String,
    val sessionId: String,
    val kind: TriggerKind,
    val reasons: List<SessionReason>,
    val remainingMillis: Long?,
)

enum class SessionEndReason { ALL_REASONS_CLEARED, ENDED_BY_USER }

data class SessionEndRequest(val profileId: String, val sessionId: String, val reason: SessionEndReason)

/**
 * Only a platform adopter may provide real effects. Complete normally after an authorized,
 * committed start/end; throw if rejected, including a strict start lacking its required
 * authorization. Calls are serialized, so implementations must not re-enter the combiner.
 */
interface SessionActivator {
    suspend fun start(request: SessionStartRequest)
    suspend fun end(request: SessionEndRequest)
}

data class ProfileActivationState(
    val profileId: String,
    val sessionId: String?,
    val kind: TriggerKind?,
    val reasons: List<SessionReason>,
    val suppressedSources: List<String>,
    val unavailableSources: List<String>,
    val remainingMillis: Long?,
)

data class ReportBatchResult(val profiles: List<ProfileActivationState>, val ignored: Int)
