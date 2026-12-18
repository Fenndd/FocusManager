package com.focusmanager.android.triggers.adapters.wifi

import com.focusmanager.android.triggers.core.network.NonWifiTransport
import com.focusmanager.android.triggers.core.network.WifiObservation
import com.focusmanager.android.triggers.core.network.WifiUnavailableCause

/** The supplier's readiness is established by its owner, not inferred from Android versions. */
internal enum class WifiIdentityReadiness {
    READY, PERMISSION_MISSING, LOCATION_DISABLED, OBSERVATION_LOST, NOT_SUPPORTED,
}

internal sealed interface InjectedWifiLink {
    data object Wifi : InjectedWifiLink

    /** This must establish the absence of Wi-Fi, not just identify a default route or VPN. */
    data class ConfirmedNonWifi(val transport: NonWifiTransport) : InjectedWifiLink
    data object Unknown : InjectedWifiLink
}

/** The source explicitly distinguishes known Android text from an unreadable name. */
internal sealed interface InjectedWifiSsid {
    class AndroidEncoded(val value: String) : InjectedWifiSsid
    data object Unreadable : InjectedWifiSsid
}

internal class InjectedWifiIdentity(
    val ssid: InjectedWifiSsid,
    // The supplier must already have ruled out a missing, masked or otherwise unverified identifier.
    val confirmedAccessPointId: String? = null,
)

/** Maps injected facts only. Does not inspect devices, request permission or connect to a network. */
internal object InjectedWifiObservationAdapter {
    /**
     * The supplier returns null when identity evidence is lost. It is called once at most,
     * only for a positively identified Wi-Fi link with confirmed readiness.
     */
    fun observe(
        readiness: WifiIdentityReadiness,
        link: InjectedWifiLink,
        readIdentity: () -> InjectedWifiIdentity?,
    ): WifiObservation {
        when (readiness) {
            WifiIdentityReadiness.PERMISSION_MISSING -> return unavailable(WifiUnavailableCause.PERMISSION_MISSING)
            WifiIdentityReadiness.LOCATION_DISABLED, WifiIdentityReadiness.OBSERVATION_LOST ->
                return unavailable(WifiUnavailableCause.OBSERVATION_LOST)
            WifiIdentityReadiness.NOT_SUPPORTED -> return unavailable(WifiUnavailableCause.NOT_SUPPORTED)
            WifiIdentityReadiness.READY -> Unit
        }
        when (link) {
            InjectedWifiLink.Unknown -> return unavailable(WifiUnavailableCause.OBSERVATION_LOST)
            is InjectedWifiLink.ConfirmedNonWifi -> return WifiObservation.NotConnected(link.transport)
            InjectedWifiLink.Wifi -> Unit
        }

        val identity = readIdentity() ?: return unavailable(WifiUnavailableCause.OBSERVATION_LOST)
        val ssid = decodeSsid(identity.ssid)
        // The link is confirmed; only its name is unreadable. Keep that distinction for WifiMatcher.
        return WifiObservation.Connected(ssid, identity.confirmedAccessPointId.takeIf { ssid != null })
    }

    private fun decodeSsid(evidence: InjectedWifiSsid): String? {
        val encoded = (evidence as? InjectedWifiSsid.AndroidEncoded)?.value ?: return null
        // Android's sentinel is unquoted. Check before decoding: a quoted literal may be a real SSID.
        if (encoded == "<unknown ssid>") return null
        // C11 compares exact names: spaces, case and Unicode forms are not normalized.
        return encoded.removeSurrounding("\"").takeIf(String::isNotEmpty)
    }

    private fun unavailable(cause: WifiUnavailableCause) = WifiObservation.Unavailable(cause)
}
