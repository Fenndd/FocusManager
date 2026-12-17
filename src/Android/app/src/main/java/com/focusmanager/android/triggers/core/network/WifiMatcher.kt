package com.focusmanager.android.triggers.core.network

import com.focusmanager.android.triggers.core.combination.ActivationReason
import com.focusmanager.android.triggers.core.combination.ActivationState

data class WifiTriggerConfig(
    val ssid: String?,
    val accessPointIds: Set<String> = emptySet(),
    val graceMillis: Long = 60_000,
) {
    init {
        require(graceMillis >= 0)
    }
}

enum class NonWifiTransport { DISCONNECTED, ETHERNET_ONLY, MOBILE_ONLY, VPN_ONLY }

enum class WifiUnavailableCause { PERMISSION_MISSING, OBSERVATION_LOST, NOT_SUPPORTED }

sealed interface WifiObservation {
    data class Connected(val ssid: String?, val accessPointId: String? = null) : WifiObservation
    data class NotConnected(val transport: NonWifiTransport = NonWifiTransport.DISCONNECTED) : WifiObservation
    data class Unavailable(val cause: WifiUnavailableCause) : WifiObservation
}

data class WifiMatchState(
    val inConnection: Boolean = false,
    val lossStartedAtMillis: Long? = null,
    val epoch: Long = 0,
    val graceExpired: Boolean = false,
)

data class WifiEvaluation(
    val state: WifiMatchState,
    val activation: ActivationState,
    val reason: ActivationReason,
    val occurrenceId: String? = null,
    val graceRemainingMillis: Long? = null,
)

/** No connection discovery here. Caller supplies an observation and a protected time coordinate. */
object WifiMatcher {
    fun evaluate(
        config: WifiTriggerConfig,
        previous: WifiMatchState,
        observation: WifiObservation,
        atMillis: Long,
    ): WifiEvaluation {
        // Once loss is confirmed, the original deadline advances even when the observation is unreadable.
        val state = if (previous.lossStartedAtMillis?.let { elapsed(it, atMillis) >= config.graceMillis } == true) {
            expire(previous)
        } else {
            previous
        }

        return when (observation) {
            is WifiObservation.Unavailable -> unavailable(state, reasonFor(observation.cause), config.graceMillis, atMillis)
            is WifiObservation.Connected -> {
                val normalized = normalizeAccessPoint(observation.accessPointId)
                when {
                    observation.ssid.isNullOrEmpty() ->
                        unavailable(state, ActivationReason.NETWORK_NAME_UNREADABLE, config.graceMillis, atMillis)
                    config.ssid != observation.ssid -> notMatching(state, config.graceMillis, atMillis)
                    config.accessPointIds.isNotEmpty() && normalized == null ->
                        unavailable(state, ActivationReason.NETWORK_OBSERVATION_LOST, config.graceMillis, atMillis)
                    config.accessPointIds.isNotEmpty() && config.accessPointIds.none { normalizeAccessPoint(it) == normalized } ->
                        notMatching(state, config.graceMillis, atMillis)
                    else -> {
                        val epoch = if (state.inConnection) state.epoch else Math.incrementExact(state.epoch)
                        WifiEvaluation(
                            WifiMatchState(inConnection = true, epoch = epoch),
                            ActivationState.ACTIVE,
                            ActivationReason.NETWORK_MATCHED,
                            occurrence(epoch),
                        )
                    }
                }
            }
            is WifiObservation.NotConnected -> notMatching(state, config.graceMillis, atMillis)
        }
    }

    private fun unavailable(state: WifiMatchState, reason: ActivationReason, grace: Long, now: Long) = WifiEvaluation(
        state,
        ActivationState.UNAVAILABLE,
        if (state.graceExpired) ActivationReason.NETWORK_GRACE_EXPIRED else reason,
        if (state.inConnection) occurrence(state.epoch) else null,
        state.lossStartedAtMillis?.let { grace - elapsed(it, now) },
    )

    private fun notMatching(state: WifiMatchState, grace: Long, now: Long): WifiEvaluation {
        if (!state.inConnection) {
            return WifiEvaluation(
                state.copy(lossStartedAtMillis = null),
                ActivationState.INACTIVE,
                ActivationReason.NETWORK_NOT_MATCHING,
            )
        }

        val began = state.lossStartedAtMillis ?: now
        val consumed = elapsed(began, now)
        return if (consumed < grace) WifiEvaluation(
            state.copy(lossStartedAtMillis = began),
            ActivationState.ACTIVE,
            ActivationReason.NETWORK_GRACE_HOLD,
            occurrence(state.epoch),
            grace - consumed,
        ) else WifiEvaluation(expire(state), ActivationState.INACTIVE, ActivationReason.NETWORK_NOT_MATCHING)
    }

    private fun expire(state: WifiMatchState) =
        state.copy(inConnection = false, lossStartedAtMillis = null, graceExpired = true)

    private fun elapsed(start: Long, now: Long): Long = when {
        now <= start -> 0
        start < 0 && now > Long.MAX_VALUE + start -> Long.MAX_VALUE
        else -> now - start
    }

    private fun occurrence(epoch: Long) = "wifi-connection-$epoch"

    private fun normalizeAccessPoint(id: String?): String? =
        id?.replace(":", "")?.replace("-", "")?.trim()?.takeIf(String::isNotEmpty)?.uppercase()

    private fun reasonFor(cause: WifiUnavailableCause) = when (cause) {
        WifiUnavailableCause.PERMISSION_MISSING -> ActivationReason.NETWORK_PERMISSION_MISSING
        WifiUnavailableCause.OBSERVATION_LOST -> ActivationReason.NETWORK_OBSERVATION_LOST
        WifiUnavailableCause.NOT_SUPPORTED -> ActivationReason.NETWORK_NOT_SUPPORTED
    }
}
