package com.focusmanager.android.triggers

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerResult
import com.focusmanager.android.triggers.core.TimerStatusKind
import java.time.Instant
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class SessionTimerEngineTest {
    @Test
    fun absentMonotonicAndUntrustedWallClockCannotShortenTimer() = runTest {
        val clock = ScriptedProtectedClock(monotonicMillis = null)
        val engine = engine(clock)
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.setWallClock(20 * 60_000L)
        engine.tick()
        assertEquals(60_000L, engine.status("t").remainingMillis)
        assertTrue(engine.status("t").elapsedUnverified)
    }

    @Test
    fun explicitBootMismatchInvalidatesAnOwnCheckpoint() = runTest {
        val clock = ScriptedProtectedClock()
        val engine = engine(clock)
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.reboot(100_000, 100_000)
        engine.tick()
        assertEquals(60_000L, engine.status("t").remainingMillis)
        assertTrue(engine.status("t").elapsedUnverified)
    }

    @Test
    fun extremeSameBootMonotonicDeltaExpiresWithoutOverflow() = runTest {
        val clock = ScriptedProtectedClock(monotonicMillis = Long.MIN_VALUE)
        val engine = engine(clock)
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.monotonicMillis = Long.MAX_VALUE
        assertEquals(0L, engine.status("t").remainingMillis)
        assertEquals(TimerStatusKind.EXPIRED, engine.status("t").kind)
    }

    @Test
    fun extremeTrustedRebootWallDeltaExpiresWithoutOverflow() = runTest {
        val clock = ScriptedProtectedClock(wallUtc = Instant.MIN, wallTrusted = true)
        val store = InMemoryTimerStore()
        engine(clock, store).start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.reboot(0, 0)
        clock.wallUtc = Instant.MAX
        val restarted = engine(clock, store)
        assertEquals(TimerStatusKind.EXPIRED, restarted.status("t").kind)
        assertFalse(restarted.status("t").elapsedUnverified)
    }

    @Test
    fun largestExtensionAndShorteningAreRejectedWithoutOverflow() = runTest {
        val engine = engine(ScriptedProtectedClock())
        val maximum = SessionTimerEngine.MAXIMUM_MILLIS
        engine.start("t", maximum, ProfileProtectionLevel.NORMAL)
        assertEquals(TimerResult.INVALID_DURATION, engine.extend("t", Long.MAX_VALUE, confirmed = true))
        assertEquals(TimerResult.INVALID_DURATION, engine.shorten("t", Long.MAX_VALUE, earlyExitCheckPassed = true))
        assertEquals(maximum, engine.status("t").remainingMillis)
    }

    @Test
    fun callbackCanQueryOrRemoveAndDoesNotResurrectTimer() = runTest {
        val clock = ScriptedProtectedClock()
        var count = 0
        lateinit var engine: SessionTimerEngine
        engine = engine(clock) {
            assertEquals(TimerStatusKind.EXPIRED, engine.status(it.timerId).kind)
            assertFalse(engine.status(it.timerId).expiryReported)
            assertEquals(TimerResult.REMOVED, engine.remove(it.timerId))
            count++
        }
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.advance(60_000)
        engine.tick()
        engine.tick()
        assertEquals(1, count)
        assertEquals(TimerStatusKind.NOT_FOUND, engine.status("t").kind)
    }

    @Test
    fun overlappingTickDoesNotReportAnInFlightExpiryTwice() = runTest {
        val clock = ScriptedProtectedClock()
        val entered = CompletableDeferred<Unit>()
        val release = CompletableDeferred<Unit>()
        var count = 0
        val engine = engine(clock) {
            count++
            entered.complete(Unit)
            release.await()
        }
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.advance(60_000)
        val first = async { engine.tick() }
        entered.await()
        engine.tick()
        assertEquals(1, count)
        release.complete(Unit)
        first.await()
        assertTrue(engine.status("t").expiryReported)
    }

    @Test
    fun listenerFailureLeavesExpiryUnreportedAndAllowsRetry() = runTest {
        val clock = ScriptedProtectedClock()
        var calls = 0
        val engine = engine(clock) {
            calls++
            if (calls == 1) error("first delivery failed")
        }
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.advance(60_000)
        assertTrue(runCatching { engine.tick() }.exceptionOrNull() is IllegalStateException)
        assertFalse(engine.status("t").expiryReported)
        engine.tick()
        engine.tick()
        assertEquals(2, calls)
        assertTrue(engine.status("t").expiryReported)
    }

    @Test
    fun expiryOfOldGenerationDoesNotAcknowledgeAnExpiredReplacement() = runTest {
        val clock = ScriptedProtectedClock()
        val store = InMemoryTimerStore()
        val delivered = mutableListOf<TimerIdentity>()
        lateinit var engine: SessionTimerEngine
        engine = engine(clock, store) { previous ->
            delivered += previous
            if (delivered.size == 1) {
                engine.remove(previous.timerId)
                engine.start(previous.timerId, 60_000, ProfileProtectionLevel.NORMAL)
                val replacement = (store.load(previous.timerId) as TimerRecord.Valid).state
                // Model an already persisted, unreported expiry for the new generation.
                store.save(replacement.copy(phase = TimerPhase.EXPIRED, consumedMillis = replacement.durationMillis))
            }
        }
        engine.start("t", 60_000, ProfileProtectionLevel.NORMAL)
        clock.advance(60_000)
        engine.tick()
        assertFalse(engine.status("t").expiryReported)
        engine.tick()
        assertTrue(engine.status("t").expiryReported)
        assertEquals(2, delivered.size)
        assertNotEquals(delivered[0], delivered[1])
    }

    private fun engine(
        clock: ScriptedProtectedClock,
        store: InMemoryTimerStore = InMemoryTimerStore(),
        listener: TimerExpiryListener = TimerExpiryListener {},
    ) = SessionTimerEngine(clock, store, listener)
}
