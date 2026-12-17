package com.focusmanager.android.triggers.combination

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.combination.*
import com.focusmanager.android.triggers.core.network.*
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test

class CombinationSafetyTest {
    @Test
    fun droppedTerminalSampleStillEndsAtOriginalDeadlineAtEveryNonNormalLevel() = runTest {
        val protectedLevels = ProfileProtectionLevel.entries.filterNot { it == ProfileProtectionLevel.NORMAL }
        for (level in protectedLevels) {
            val (combiner, port) = fixture(level)
            val wifi = WifiInput("wifi")
            combiner.report(wifi.at(WifiObservation.Connected("Fixture"), 0))
            combiner.report(wifi.at(WifiObservation.NotConnected(NonWifiTransport.ETHERNET_ONLY), 1_000))
            assertEquals(60_000L, combiner.current().remainingMillis)

            val missing = wifi.at(WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST), 50_000)
            combiner.report(missing)
            assertEquals(11_000L, combiner.current().remainingMillis)
            combiner.report(missing.copy(remainingMillis = 7L * 24 * 60 * 60 * 1_000))
            assertEquals(11_000L, combiner.current().remainingMillis)
            assertEquals(listOf("wifi"), combiner.current().unavailableSources)

            combiner.report(wifi.at(WifiObservation.Connected(null), 59_000))
            assertEquals(2_000L, combiner.current().remainingMillis)
            combiner.report(wifi.at(WifiObservation.Connected("Other"), 60_000))
            assertEquals(1_000L, combiner.current().remainingMillis)
            val unavailable = WifiObservation.Unavailable(WifiUnavailableCause.PERMISSION_MISSING)
            // This first report is intentionally dropped. Later unknown samples repeat its terminal lineage.
            assertEquals(ActivationReason.NETWORK_GRACE_EXPIRED, wifi.at(unavailable, 61_000).reason)
            combiner.report(wifi.at(unavailable, 62_000))
            combiner.report(wifi.at(WifiObservation.NotConnected(NonWifiTransport.VPN_ONLY), 70_000))
            combiner.report(wifi.at(unavailable, 71_000))
            assertNull(combiner.current().sessionId)
            assertTrue(combiner.current().reasons.isEmpty())
            assertEquals(1, port.calls.count { it is SessionCall.Start })
            assertEquals(1, port.calls.count { it is SessionCall.End })
        }
    }

    @Test
    fun unknownNewEpochCannotRetainOldOwnershipOrDropManualReason() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.PASSWORD)
        val wifi = WifiInput("wifi")
        val old = wifi.at(WifiObservation.Connected("Fixture"), 0)
        combiner.report(old)
        combiner.report(manual(ActivationState.ACTIVE))
        combiner.report(wifi.at(WifiObservation.NotConnected(NonWifiTransport.MOBILE_ONLY), 1_000))

        val replacement = wifi.at(WifiObservation.Connected("Fixture"), 61_000)
        assertNotEquals(old.occurrenceId, replacement.occurrenceId)
        // The new confirmed match was not delivered, only its subsequent unreadable sample.
        val unknown = wifi.at(WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST), 62_000)
        assertEquals(replacement.occurrenceId, unknown.occurrenceId)
        combiner.report(unknown)
        assertEquals(listOf("manual"), combiner.current().reasons.map(SessionReason::sourceId))
        assertEquals(listOf("wifi"), combiner.current().unavailableSources)

        combiner.report(manual(ActivationState.INACTIVE))
        combiner.report(unknown)
        assertNull(combiner.current().sessionId)
        assertEquals(1, port.calls.count { it is SessionCall.Start })
        assertEquals(1, port.calls.count { it is SessionCall.End })
    }

    @Test
    fun expiryOfOneNetworkDoesNotClearOtherNetworkInSameBatch() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.FRICTION)
        val first = WifiInput("wifi")
        val other = WifiInput("other-wifi", "Other")
        combiner.reportBatch(listOf(
            first.at(WifiObservation.Connected("Fixture"), 0),
            other.at(WifiObservation.NotConnected(), 0),
        ))
        combiner.reportBatch(listOf(
            first.at(WifiObservation.Connected("Other"), 1_000),
            other.at(WifiObservation.Connected("Other"), 1_000),
        ))
        combiner.reportBatch(listOf(
            first.at(WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST), 61_000),
            other.at(WifiObservation.Connected("Other"), 61_000),
        ))
        assertEquals("s1", combiner.current().sessionId)
        assertEquals(listOf("other-wifi"), combiner.current().reasons.map(SessionReason::sourceId))
        assertEquals(listOf("wifi"), combiner.current().unavailableSources)
        assertEquals(1, port.calls.size)
    }

    @Test
    fun graceOrUnknownAfterFailedStartCannotReviveThroughManualSession() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.STRICT)
        port.beforeStart = { if (it.kind == TriggerKind.NETWORK_OR_LOCATION) error("Synthetic start failure") }
        val wifi = WifiInput("wifi")
        val seen = wifi.at(WifiObservation.Connected("Fixture"), 0)
        assertTrue(runCatching { combiner.report(seen) }.exceptionOrNull() is IllegalStateException)
        combiner.report(wifi.at(WifiObservation.NotConnected(), 1_000))
        assertNull(combiner.current().sessionId)
        assertTrue(port.calls.isEmpty())

        combiner.report(manual(ActivationState.ACTIVE))
        combiner.report(wifi.at(WifiObservation.Unavailable(WifiUnavailableCause.OBSERVATION_LOST), 2_000))
        assertEquals(listOf("manual"), combiner.current().reasons.map(SessionReason::sourceId))
        combiner.report(manual(ActivationState.INACTIVE))
        assertNull(combiner.current().sessionId)
        assertEquals(1, port.calls.count { it is SessionCall.Start })
        assertEquals(1, port.calls.count { it is SessionCall.End })
    }

    @Test
    fun failedEndPreservesIdentityAndIsRetriedByReconcile() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.NORMAL)
        combiner.report(manual(ActivationState.ACTIVE))
        port.beforeEnd = { error("Synthetic end failure") }
        assertTrue(runCatching { combiner.report(manual(ActivationState.INACTIVE)) }.exceptionOrNull() is IllegalStateException)
        assertEquals("s1", combiner.current().sessionId)
        port.beforeEnd = {}
        assertNull(combiner.reconcile("p1")?.sessionId)
        assertEquals(1, port.calls.count { it is SessionCall.End })
    }

    @Test
    fun rejectsDuplicateBatchBeforeMutationAndIgnoresTargetOnlyEffect() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.NORMAL)
        val manual = manual(ActivationState.ACTIVE)
        assertTrue(runCatching { combiner.reportBatch(listOf(manual, manual)) }.exceptionOrNull() is IllegalArgumentException)
        assertEquals(1, combiner.report(manual.copy(effect = ActivationEffect.TARGET_BLOCK)).ignored)
        assertNull(combiner.current().sessionId)
        assertTrue(combiner.current().reasons.isEmpty())
        assertTrue(port.calls.isEmpty())
    }

    @Test
    fun concurrentReportsWhileStartSuspendsOnlyCreateOneSession() = runTest {
        val (combiner, port) = fixture(ProfileProtectionLevel.NORMAL)
        val entered = CompletableDeferred<Unit>()
        val resume = CompletableDeferred<Unit>()
        port.beforeStart = { entered.complete(Unit); resume.await() }
        val first = async { combiner.report(manual(ActivationState.ACTIVE)) }
        entered.await()
        val second = async { combiner.report(WifiInput("wifi").at(WifiObservation.Connected("Fixture"), 0)) }
        resume.complete(Unit)
        first.await()
        second.await()
        assertEquals("s1", combiner.current().sessionId)
        assertEquals(listOf("manual", "wifi"), combiner.current().reasons.map(SessionReason::sourceId))
        assertEquals(1, port.calls.size)
    }

    private fun manual(state: ActivationState) = ActivationReport("manual", TriggerKind.MANUAL, "p1", state)

    private suspend fun TriggerCombiner.current() = checkNotNull(state("p1"))

    private suspend fun fixture(level: ProfileProtectionLevel): Pair<TriggerCombiner, RecordingSessionActivator> {
        val port = RecordingSessionActivator()
        var nextId = 0
        val combiner = TriggerCombiner(port) { "s${++nextId}" }
        combiner.configure(ProfileTriggerConfiguration(
            "p1", "r1",
            listOf(
                SourceDescriptor("manual", TriggerKind.MANUAL),
                SourceDescriptor("wifi", TriggerKind.NETWORK_OR_LOCATION),
                SourceDescriptor("other-wifi", TriggerKind.NETWORK_OR_LOCATION),
            ),
            level,
        ))
        return combiner to port
    }

    private class WifiInput(val id: String, expected: String = "Fixture") {
        private val config = WifiTriggerConfig(expected)
        private var state = WifiMatchState()

        fun at(observation: WifiObservation, now: Long): ActivationReport {
            val outcome = WifiMatcher.evaluate(config, state, observation, now)
            state = outcome.state
            return ActivationReport(
                id, TriggerKind.NETWORK_OR_LOCATION, "p1", outcome.activation,
                outcome.reason, outcome.occurrenceId, outcome.graceRemainingMillis,
            )
        }
    }
}
