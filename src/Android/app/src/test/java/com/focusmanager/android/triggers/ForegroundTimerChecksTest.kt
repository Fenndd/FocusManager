package com.focusmanager.android.triggers

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryDeferred
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerWakeHint
import com.focusmanager.android.triggers.core.runForegroundTimerChecks
import com.focusmanager.android.triggers.core.TimerWorkerMailbox
import com.focusmanager.android.triggers.core.TimerWorkerState
import com.focusmanager.android.triggers.core.observeForegroundTimerChecks
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.withTimeout
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class ForegroundTimerChecksTest {
    @Test
    fun onlyCurrentForegroundEntryCanPublishOrReleaseWorkerEvidence() {
        val mailbox = TimerWorkerMailbox()
        assertEquals(TimerWorkerState.UNKNOWN, mailbox.state.value)
        val old = mailbox.enter()
        mailbox.healthy(old)
        val live = mailbox.enter()
        mailbox.healthy(old)
        mailbox.unavailable(old)
        mailbox.stop(old)
        assertEquals(TimerWorkerState.STARTING, mailbox.state.value)
        mailbox.unavailable(live)
        assertEquals(TimerWorkerState.UNAVAILABLE, mailbox.state.value)
        mailbox.healthy(live)
        assertEquals(TimerWorkerState.RUNNING, mailbox.state.value)
        mailbox.stop(live)
        mailbox.healthy(live)
        mailbox.unavailable(live)
        assertEquals(TimerWorkerState.STOPPED, mailbox.state.value)
    }

    @Test
    fun queryLossCancelsInflightScanBeforeUnavailableAndEmptyRecoveryCanBeHealthy() = runBlocking {
        val entered = CompletableDeferred<Unit>()
        val fault = IllegalStateException("fixture query unavailable")
        val trace = mutableListOf<String>()
        var attempts = 0
        var checks = 0
        val ownerKeys = flow {
            if (++attempts == 1) {
                emit(listOf("fixture"))
                entered.await()
                throw fault
            }
            if (attempts == 2) throw fault
            emit(emptyList())
        }
        withTimeout(3_000) {
            observeForegroundTimerChecks(
                ownerKeys,
                reconcile = {
                    if (++checks == 1) {
                        entered.complete(Unit)
                        try { awaitCancellation() } finally { trace += "cancelled" }
                    }
                    TimerWakeHint(null, false)
                },
                onHealthy = { trace += "healthy" },
                onUnavailable = { trace += "unavailable" },
                onFailure = { assertSame(fault, it); trace += "reported" },
                waitForQueryRetry = {},
            )
        }
        assertEquals(listOf("cancelled", "unavailable", "reported", "unavailable", "healthy"), trace)
        assertEquals(2, checks)
    }

    @Test
    fun delaysAreCappedAndExpectedDeferredExpiryRetriesWithoutBusyLoop() = runBlocking {
        val hints = ArrayDeque(listOf(
            TimerWakeHint(60_000, false),
            TimerWakeHint(1_234, false),
            TimerWakeHint(60_000, true),
            TimerWakeHint(null, true),
            TimerWakeHint(null, false),
        ))
        val waits = mutableListOf<Long>()
        runForegroundTimerChecks({ hints.removeFirst() }, { fail("Unexpected failure") }, { waits += it })
        assertEquals(listOf(15_000L, 1_234L, 5_000L, 5_000L), waits)
        assertTrue(hints.isEmpty())
    }

    @Test
    fun visibleRetryBackoffReportsRealFaultWithoutSuppressingSubsequentChecks() = runBlocking {
        val fault = IllegalStateException("synthetic read fault")
        var calls = 0
        val failures = mutableListOf<RuntimeException>()
        val waits = mutableListOf<Long>()
        runForegroundTimerChecks(
            reconcile = { if (++calls <= 2) throw fault else TimerWakeHint(null, false) },
            onFailure = { failures += it },
            wait = { waits += it },
        )

        assertEquals(3, calls)
        assertEquals(listOf(fault), failures)
        assertEquals(listOf(5_000L, 5_000L), waits)
    }

    @Test
    fun cancelledWaitCannotRequestAnExtraReconciliationOrBecomeAStorageFault() = runBlocking {
        val cancelled = CancellationException("fixture owner ended")
        var checks = 0
        val result = runCatching {
            runForegroundTimerChecks(
                reconcile = { checks++; TimerWakeHint(100, false) },
                onFailure = { fail("Cancellation is not a storage fault") },
                wait = { throw cancelled },
            )
        }
        assertSame(cancelled, result.exceptionOrNull())
        assertEquals(1, checks)
    }

    @Test
    fun engineHintIsForTheEarliestCommittedRunningTimerAndExplicitDeferredDelivery() = runBlocking {
        var elapsed = 0L
        var defer = true
        val delivered = mutableListOf<String>()
        val engine = SessionTimerEngine(
            ProtectedClock { ProtectedTimeReading(elapsed, "same-fixture-boot") },
            InMemoryTimerStore(),
            TimerExpiryListener {
                if (defer) throw TimerExpiryDeferred()
                delivered += it.timerId
            },
        )
        engine.start("soon", 60_000, ProfileProtectionLevel.NORMAL)
        engine.start("later", 120_000, ProfileProtectionLevel.NORMAL)
        engine.start("paused", 60_000, ProfileProtectionLevel.NORMAL)
        engine.pause("paused", earlyExitCheckPassed = true)

        elapsed = 59_000
        val first = engine.tickWithWakeHint()
        assertEquals(TimerWakeHint(1_000, false), first.copy(alarmCandidate = null))
        assertEquals(60_000L, first.alarmCandidate?.elapsedDeadlineMillis)
        elapsed = 60_000
        val second = engine.tickWithWakeHint()
        assertEquals(TimerWakeHint(60_000, true), second.copy(alarmCandidate = null))
        assertEquals(120_000L, second.alarmCandidate?.elapsedDeadlineMillis)
        assertTrue(delivered.isEmpty())
        defer = false
        val last = engine.tickWithWakeHint()
        assertEquals(TimerWakeHint(60_000, false), last.copy(alarmCandidate = null))
        assertEquals(120_000L, last.alarmCandidate?.elapsedDeadlineMillis)
        assertEquals(listOf("soon"), delivered)
    }
}
