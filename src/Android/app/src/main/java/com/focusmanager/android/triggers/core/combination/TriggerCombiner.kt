package com.focusmanager.android.triggers.core.combination

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import java.util.UUID
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** TRG-006. Combines reports only; the injected port owns any real session lifecycle. */
class TriggerCombiner(
    private val sessions: SessionActivator,
    private val newSessionId: () -> String = { UUID.randomUUID().toString() },
) {
    private val gate = Mutex()
    private val profiles = mutableMapOf<String, Profile>()

    suspend fun configure(input: ProfileTriggerConfiguration): ConfigurationResult {
        require(input.profileId.isNotEmpty())
        val sources = input.sources.sortedBy(SourceDescriptor::sourceId)
        require(sources.all { it.sourceId.isNotEmpty() })
        require(sources.distinctBy(SourceDescriptor::sourceId).size == sources.size)
        val configuration = input.copy(sources = sources)
        return gate.withLock {
            val profile = profiles[configuration.profileId]
            when {
                profile == null -> {
                    profiles[configuration.profileId] = Profile(configuration)
                    ConfigurationResult.APPLIED
                }
                profile.configuration == configuration -> ConfigurationResult.UNCHANGED
                profile.sessionId != null -> ConfigurationResult.REJECTED_ACTIVE_PROFILE
                else -> {
                    profile.replace(configuration)
                    ConfigurationResult.APPLIED
                }
            }
        }
    }

    suspend fun removeProfile(profileId: String): ConfigurationResult {
        require(profileId.isNotEmpty())
        return gate.withLock {
            val profile = profiles[profileId]
            when {
                profile == null -> ConfigurationResult.UNCHANGED
                profile.sessionId != null -> ConfigurationResult.REJECTED_ACTIVE_PROFILE
                else -> {
                    profiles.remove(profileId)
                    ConfigurationResult.APPLIED
                }
            }
        }
    }

    suspend fun report(report: ActivationReport) = reportBatch(listOf(report))

    suspend fun reportBatch(input: List<ActivationReport>): ReportBatchResult {
        val reports = input.toList()
        require(reports.distinctBy { it.profileId to it.sourceId }.size == reports.size) {
            "One batch must not contain multiple reports from the same source"
        }
        return gate.withLock {
            val touched = sortedSetOf<String>()
            var ignored = 0
            for (report in reports) {
                // Q1: budget and launch reports affect targets, even if an old input says session.
                if (report.effect == ActivationEffect.PROFILE_SESSION &&
                    report.kind !in targetOnlyKinds &&
                    profiles[report.profileId]?.apply(report) == true
                ) {
                    touched += report.profileId
                } else {
                    ignored++
                }
            }
            ReportBatchResult(touched.map { id ->
                val profile = profiles.getValue(id)
                decide(profile)
                profile.snapshot()
            }, ignored)
        }
    }

    /** Call only after the caller's applicable early-exit or emergency authorization succeeds. */
    suspend fun endByUser(profileId: String): EndByUserResult {
        require(profileId.isNotEmpty())
        return gate.withLock {
            val profile = profiles[profileId] ?: return@withLock EndByUserResult.UNKNOWN_PROFILE
            val session = profile.sessionId ?: return@withLock EndByUserResult.NO_ACTIVE_SESSION
            sessions.end(SessionEndRequest(profileId, session, SessionEndReason.ENDED_BY_USER))
            profile.suppressAfterUserEnd()
            EndByUserResult.ENDED
        }
    }

    /** Adopt a session without inferring new reasons or asking the runtime to start it again. */
    suspend fun restore(profileId: String, sessionId: String, kind: TriggerKind): Boolean {
        require(profileId.isNotEmpty() && sessionId.isNotEmpty())
        return gate.withLock {
            val profile = profiles[profileId]
            if (profile == null || profile.sessionId != null) return@withLock false
            profile.sessionId = sessionId
            profile.kind = kind
            true
        }
    }

    suspend fun reconcile(profileId: String): ProfileActivationState? = gate.withLock {
        val profile = profiles[profileId] ?: return@withLock null
        decide(profile)
        profile.snapshot()
    }

    suspend fun state(profileId: String): ProfileActivationState? = gate.withLock { profiles[profileId]?.snapshot() }

    private suspend fun decide(profile: Profile) {
        val reasons = profile.contributingReasons()
        val existing = profile.sessionId
        if (existing == null && reasons.isNotEmpty()) {
            val request = SessionStartRequest(
                profile.configuration.profileId, newSessionId(), reasons.first().kind, reasons, longest(reasons),
            )
            // After a failed start reasons remain but no source acquired ownership of a session.
            sessions.start(request)
            profile.sessionId = request.sessionId
            profile.kind = request.kind
            profile.markVerifiedNetworkReasons()
        } else if (existing != null && reasons.isEmpty()) {
            sessions.end(SessionEndRequest(profile.configuration.profileId, existing, SessionEndReason.ALL_REASONS_CLEARED))
            profile.close()
        } else if (existing != null) {
            profile.markVerifiedNetworkReasons()
        }
    }

    private class Source(val descriptor: SourceDescriptor) {
        val isNetwork: Boolean get() = descriptor.kind == TriggerKind.NETWORK_OR_LOCATION
        var state = ActivationState.INACTIVE
        var definitiveActive = false
        var ownsNetworkReason = false
        var grace = false
        var occurrence: String? = null
        var remaining: Long? = null
        var suppressed = false
        var suppressedOccurrence: String? = null

        fun clearReason(next: ActivationState) {
            state = next
            definitiveActive = false
            ownsNetworkReason = false
            grace = false
            occurrence = null
            remaining = null
            unsuppress()
        }

        fun unsuppress() {
            suppressed = false
            suppressedOccurrence = null
        }

        fun tightenGrace(report: ActivationReport) {
            val bound = remaining
            val proposed = report.remainingMillis
            if (bound != null && proposed != null && proposed > 0 && proposed < bound) remaining = proposed
        }
    }

    private class Profile(var configuration: ProfileTriggerConfiguration) {
        private var sources = configuration.sources.associate { it.sourceId to Source(it) }
        var sessionId: String? = null
        var kind: TriggerKind? = null

        fun replace(next: ProfileTriggerConfiguration) {
            sources = next.sources.associate { item ->
                item.sourceId to (sources[item.sourceId]?.takeIf { it.descriptor == item } ?: Source(item))
            }
            configuration = next
        }

        fun apply(report: ActivationReport): Boolean {
            val source = sources[report.sourceId] ?: return false
            if (source.descriptor.kind != report.kind) return false

            if (source.isNetwork && report.state == ActivationState.ACTIVE &&
                report.reason == ActivationReason.NETWORK_GRACE_HOLD
            ) {
                if (!source.definitiveActive || source.occurrence != report.occurrenceId) return false
                source.state = ActivationState.ACTIVE
                if (source.grace) source.tightenGrace(report) else {
                    source.grace = true
                    source.remaining = report.remainingMillis
                }
                return true
            }

            when (report.state) {
                ActivationState.INACTIVE -> source.clearReason(report.state)
                ActivationState.ACTIVE -> {
                    if (source.suppressed && source.suppressedOccurrence != report.occurrenceId) source.unsuppress()
                    source.state = ActivationState.ACTIVE
                    source.grace = false
                    source.definitiveActive = true
                    source.occurrence = report.occurrenceId
                    source.remaining = report.remainingMillis
                }
                ActivationState.UNAVAILABLE -> {
                    if (source.isNetwork && report.reason == ActivationReason.NETWORK_GRACE_EXPIRED) {
                        source.clearReason(report.state)
                    } else {
                        source.state = ActivationState.UNAVAILABLE
                        if (source.isNetwork) {
                            // Missing lineage is not a different lineage. A conflicting explicit epoch
                            // cannot retain ownership of the old session reason.
                            if (source.occurrence != null && report.occurrenceId != null &&
                                source.occurrence != report.occurrenceId
                            ) {
                                source.ownsNetworkReason = false
                                source.definitiveActive = false
                                source.grace = false
                                source.remaining = null
                            } else if (source.grace && source.occurrence == report.occurrenceId) {
                                source.tightenGrace(report)
                            }
                        }
                    }
                }
            }

            return true
        }

        fun close() {
            sessionId = null
            kind = null
            sources.values.forEach { it.ownsNetworkReason = false }
        }

        fun suppressAfterUserEnd() {
            for (source in sources.values) {
                if (source.descriptor.kind == TriggerKind.MANUAL) {
                    source.clearReason(ActivationState.INACTIVE)
                } else if (source.state == ActivationState.ACTIVE ||
                    (source.state == ActivationState.UNAVAILABLE && source.definitiveActive)
                ) {
                    source.suppressed = true
                    source.suppressedOccurrence = source.occurrence
                }
            }
            close()
        }

        fun markVerifiedNetworkReasons() {
            sources.values.filter {
                it.isNetwork && it.state == ActivationState.ACTIVE && !it.suppressed && !it.grace
            }.forEach { it.ownsNetworkReason = true }
        }

        fun contributingReasons(): List<SessionReason> = ordered { source ->
            !source.suppressed && when (source.state) {
                ActivationState.ACTIVE -> !source.grace || sessionId != null && source.ownsNetworkReason
                ActivationState.UNAVAILABLE -> source.isNetwork && sessionId != null && source.ownsNetworkReason &&
                    configuration.protection != ProfileProtectionLevel.NORMAL
                ActivationState.INACTIVE -> false
            }
        }.map { SessionReason(it.descriptor.sourceId, it.descriptor.kind, it.occurrence, it.remaining) }

        fun snapshot(): ProfileActivationState {
            val reasons = contributingReasons()
            return ProfileActivationState(
                configuration.profileId,
                sessionId,
                kind,
                reasons,
                ordered { it.suppressed }.map { it.descriptor.sourceId },
                ordered { it.state == ActivationState.UNAVAILABLE }.map { it.descriptor.sourceId },
                longest(reasons),
            )
        }

        private fun ordered(test: (Source) -> Boolean) = sources.values.filter(test).sortedWith(
            compareBy({ it.descriptor.kind.ordinal }, { it.descriptor.sourceId }),
        )
    }

    private companion object {
        val targetOnlyKinds = setOf(TriggerKind.TIME_LIMIT, TriggerKind.LAUNCH_LIMIT)

        fun longest(reasons: List<SessionReason>): Long? =
            if (reasons.any { it.remainingMillis == null }) null else reasons.maxOfOrNull { checkNotNull(it.remainingMillis) }
    }
}
