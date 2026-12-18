package com.focusmanager.android.triggers.adapters.wifi

import com.focusmanager.android.triggers.core.network.NonWifiTransport
import com.focusmanager.android.triggers.core.network.WifiObservation
import com.focusmanager.android.triggers.core.network.WifiUnavailableCause
import org.junit.Assert.assertEquals
import org.junit.Test

class InjectedWifiObservationAdapterTest {
    @Test
    fun unavailableReadinessAuthorizesNeitherAnIdentityReadNorAConfirmedDeparture() {
        val cases = listOf(
            WifiIdentityReadiness.PERMISSION_MISSING to WifiUnavailableCause.PERMISSION_MISSING,
            WifiIdentityReadiness.LOCATION_DISABLED to WifiUnavailableCause.OBSERVATION_LOST,
            WifiIdentityReadiness.OBSERVATION_LOST to WifiUnavailableCause.OBSERVATION_LOST,
            WifiIdentityReadiness.NOT_SUPPORTED to WifiUnavailableCause.NOT_SUPPORTED,
        )
        for ((readiness, cause) in cases) {
            for (link in listOf(
                InjectedWifiLink.Wifi,
                InjectedWifiLink.Unknown,
                InjectedWifiLink.ConfirmedNonWifi(NonWifiTransport.DISCONNECTED),
            )) {
                assertEquals(
                    WifiObservation.Unavailable(cause),
                    InjectedWifiObservationAdapter.observe(readiness, link, ::mustNotRead),
                )
            }
        }
    }

    @Test
    fun confirmedNonWifiAndUnknownLinkDoNotReadIdentityAndStayDistinct() {
        for (transport in NonWifiTransport.entries) {
            assertEquals(
                WifiObservation.NotConnected(transport),
                InjectedWifiObservationAdapter.observe(
                    WifiIdentityReadiness.READY,
                    InjectedWifiLink.ConfirmedNonWifi(transport),
                    ::mustNotRead,
                ),
            )
        }
        assertEquals(
            WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST),
            InjectedWifiObservationAdapter.observe(
                WifiIdentityReadiness.READY,
                InjectedWifiLink.Unknown,
                ::mustNotRead,
            ),
        )
    }

    @Test
    fun oneAndroidQuotePairIsRemovedWithoutNormalizingTheExactSsid() {
        val cases = listOf(
            "\"Fixture WiFi \"" to "Fixture WiFi ",
            "  " to "  ",
            "\"  \"" to "  ",
            "\"\"Quoted\"\"" to "\"Quoted\"",
            "FixtureCase" to "FixtureCase",
            "fixtureCase" to "fixtureCase",
            "\"Cafe\u0301\"" to "Cafe\u0301",
            "\"Café\"" to "Café",
        )
        for ((encoded, exact) in cases) {
            var reads = 0
            assertEquals(
                WifiObservation.Connected(exact),
                observeReadyWifi {
                    reads++
                    identity(encoded)
                },
            )
            assertEquals(1, reads)
        }
    }

    @Test
    fun lostObservationIsDifferentFromAConfirmedWifiLinkWithAnUnreadableName() {
        var reads = 0
        assertEquals(
            WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST),
            observeReadyWifi { reads++; null },
        )
        assertEquals(1, reads)

        val unreadable = listOf(
            InjectedWifiIdentity(InjectedWifiSsid.Unreadable, "00:11:22:33:44:55"),
            identity("", "00:11:22:33:44:55"),
            identity("\"\""),
            identity("<unknown ssid>"),
        )
        for (fixture in unreadable) {
            var nameReads = 0
            assertEquals(
                WifiObservation.Connected(null),
                observeReadyWifi { nameReads++; fixture },
            )
            assertEquals(1, nameReads)
        }
    }

    @Test
    fun explicitUnavailableEvidenceIsNotAQuotedLiteralThatLooksLikeTheAndroidSentinel() {
        assertEquals(
            WifiObservation.Connected(null),
            observeReadyWifi { InjectedWifiIdentity(InjectedWifiSsid.Unreadable) },
        )
        assertEquals(
            WifiObservation.Connected(null),
            observeReadyWifi { identity("<unknown ssid>") },
        )
        assertEquals(
            WifiObservation.Connected("<unknown ssid>"),
            observeReadyWifi { identity("\"<unknown ssid>\"") },
        )
    }

    @Test
    fun explicitlyConfirmedAccessPointIsPassedThroughWithoutInference() {
        assertEquals(
            WifiObservation.Connected("Fixture WiFi", "00:11:22:33:44:55"),
            observeReadyWifi { identity("Fixture WiFi", "00:11:22:33:44:55") },
        )
        assertEquals(
            WifiObservation.Connected("Fixture WiFi", null),
            observeReadyWifi { identity("Fixture WiFi") },
        )
    }

    private fun observeReadyWifi(supplier: () -> InjectedWifiIdentity?): WifiObservation =
        InjectedWifiObservationAdapter.observe(WifiIdentityReadiness.READY, InjectedWifiLink.Wifi, supplier)

    private fun identity(encodedSsid: String, confirmedAccessPoint: String? = null) =
        InjectedWifiIdentity(InjectedWifiSsid.AndroidEncoded(encodedSsid), confirmedAccessPoint)

    private fun mustNotRead(): InjectedWifiIdentity? = error("Identity supplier must remain unread")
}
