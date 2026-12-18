package com.focusmanager.android.profiles.startup

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.InMemoryTimerStore
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.Job
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class ExistingSessionRecoveryTest {
    @Test
    fun successfulRecoveryReadsTheRemainingSetRatherThanTheOldSession() = runBlocking {
        var active = true
        var starts = 0
        recoverExistingSessions(
            prepareManualTimers = { CompletableDeferred(Unit).also { active = false } },
            hasActiveSessions = { active },
            requestForeground = { starts++ },
        )
        assertEquals(0, starts)
    }

    @Test
    fun timerFailureStillRestoresAnOrdinaryActiveSession() = runBlocking {
        val failed = CompletableDeferred<Unit>().apply { completeExceptionally(IllegalStateException("fixture")) }
        var starts = 0
        recoverExistingSessions({ failed }, { true }, { starts++ })
        assertEquals(1, starts)
    }

    @Test
    fun preparationCancellingItselfStillRestoresAnOrdinaryActiveSession() = runBlocking {
        val cancelled = CompletableDeferred<Unit>().apply { cancel() }
        var starts = 0
        recoverExistingSessions({ cancelled }, { true }, { starts++ })
        assertEquals(1, starts)
    }

    @Test
    fun aClockThatReturnsAfterCancellationCannotCheckpointOrDeliverExpiry() = runBlocking {
        var delivered = 0
        var reading = ProtectedTimeReading(0, "fixture-boot")
        var preparation: Job? = null
        val store = InMemoryTimerStore()
        val engine = SessionTimerEngine(ProtectedClock { preparation?.cancel(); reading }, store, { delivered++ })
        engine.start("fixture", 60_000, ProfileProtectionLevel.NORMAL)
        val original = store.load("fixture")
        reading = reading.copy(monotonicMillis = 60_000)
        val job = async(start = CoroutineStart.LAZY) { engine.tick() }
        preparation = job
        job.start()
        job.join()
        assertTrue(job.isCancelled)
        assertEquals(original, store.load("fixture"))
        assertEquals(0, delivered)
    }

    @Test
    fun timeoutDoesNotWaitForPreparationToFinishBeforeRestoringAnActiveSession() = runBlocking {
        val unfinished = CompletableDeferred<Unit>()
        var starts = 0
        recoverExistingSessions({ unfinished }, { true }, { starts++ }, waitMillis = 20)
        assertTrue(unfinished.isCancelled)
        assertEquals(1, starts)
    }

    @Test
    fun callerCancellationCancelsPreparationWithoutStartingAService() = runBlocking {
        val unfinished = CompletableDeferred<Unit>()
        val entered = CompletableDeferred<Unit>()
        val recovery = async {
            recoverExistingSessions(
                { entered.complete(Unit); unfinished },
                { fail("Unexpected read"); false },
                { fail("Unexpected start") },
            )
        }
        entered.await()
        recovery.cancel(CancellationException("fixture caller closed"))
        recovery.join()
        assertTrue(recovery.isCancelled)
        assertTrue(unfinished.isCancelled)
    }
}
