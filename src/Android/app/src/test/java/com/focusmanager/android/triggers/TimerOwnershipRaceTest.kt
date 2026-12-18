package com.focusmanager.android.triggers

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.SessionTimerStore
import com.focusmanager.android.triggers.core.TimerCheckpointDetached
import com.focusmanager.android.triggers.core.TimerExpiryDeferred
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerResult
import com.focusmanager.android.triggers.core.TimerState
import java.util.UUID
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class TimerOwnershipRaceTest {
    @Test
    fun lostOwnerDuringSaveDoesNotAbortLaterTimersOrCreateAnExpiry() = runBlocking {
        val store = TestStore(timer("early-end"), timer("later"))
        store.beforeSave = {
            if (it.identity.timerId == "early-end") {
                store.remove("early-end")
                throw TimerCheckpointDetached()
            }
        }
        val reported = mutableListOf<String>()
        val engine = SessionTimerEngine(clock(60_000), store, TimerExpiryListener { reported += it.timerId })
        engine.tick()
        assertEquals(listOf("later"), reported)
        assertNull(store.load("early-end"))
        assertTrue(store.state("later").expiryReported)
    }

    @Test
    fun generationReplacementDuringChangeDoesNotReportSuccessOrSaveStaleState() = runBlocking {
        val store = TestStore(timer("replace"))
        val replacement = timer("replace")
        store.beforeSave = {
            store.records["replace"] = TimerRecord.Valid(replacement)
            throw TimerCheckpointDetached()
        }
        assertEquals(TimerResult.NOT_FOUND,
            SessionTimerEngine(clock(1_000), store, TimerExpiryListener { fail("Unexpected expiry") })
                .extend("replace", 3_000, confirmed = true))
        assertEquals(replacement, store.state("replace"))
    }

    @Test
    fun deferredExpiryStaysUnreportedEvenIfItImmediatelyBecomesEligibleAgain() = runBlocking {
        val store = TestStore(timer("temporarily-mixed"), timer("later"))
        var defer = true
        val reported = mutableListOf<String>()
        val engine = SessionTimerEngine(clock(60_000), store, TimerExpiryListener {
            if (it.timerId == "temporarily-mixed" && defer) throw TimerExpiryDeferred()
            reported += it.timerId
        })
        engine.tick()
        assertEquals(listOf("later"), reported)
        assertEquals(TimerPhase.EXPIRED, store.state("temporarily-mixed").phase)
        assertFalse(store.state("temporarily-mixed").expiryReported)

        defer = false
        engine.tick()
        assertEquals(listOf("later", "temporarily-mixed"), reported)
        assertTrue(store.state("temporarily-mixed").expiryReported)
    }

    @Test
    fun emptyOrUnreadableScanDoesNotSampleClockButOrdinaryStorageFailuresStillPropagate() = runBlocking {
        val store = TestStore()
        store.records["unreadable"] = TimerRecord.UnsupportedVersion
        val noClock = ProtectedClock { error("No readable eligible timers") }
        val silent = TimerExpiryListener { fail("Unexpected expiry") }
        SessionTimerEngine(noClock, store, silent).tick()

        val failure = IllegalStateException("synthetic unexpected storage error")
        store.records["real"] = TimerRecord.Valid(timer("real"))
        store.beforeSave = { throw failure }
        assertSame(failure, runCatching { SessionTimerEngine(clock(0), store, silent).tick() }.exceptionOrNull())
    }

    @Test
    fun exactNormalExtensionConsumesVerifiedTimeAndCanReachButNotExceedTheCap() = runBlocking {
        val maximum = SessionTimerEngine.MAXIMUM_MILLIS
        val initial = timer("bound").copy(durationMillis = maximum - 5_000)
        val store = TestStore(initial)
        val engine = SessionTimerEngine(clock(1_000), store, TimerExpiryListener { fail("Unexpected expiry") })
        suspend fun extend(by: Long) = engine.extendRunningNormal(
            initial.identity, by, readOwned = { store.state("bound") }, checkpointOf = { it },
            compareAndSave = { old, updated ->
                assertEquals(initial, old)
                store.save(updated)
                true
            },
        )

        assertEquals(TimerResult.INVALID_DURATION, extend(Long.MAX_VALUE))
        assertEquals(TimerResult.INVALID_DURATION, extend(0))
        assertEquals(TimerResult.EXTENDED, extend(5_000))
        assertEquals(maximum, store.state("bound").durationMillis)
        assertEquals(1_000L, store.state("bound").consumedMillis)
        assertEquals(initial.identity, store.state("bound").identity)
        assertEquals(TimerResult.INVALID_DURATION, extend(1)) // Elapsed time does not free capacity.
    }

    @Test
    fun staleExpiredPausedProtectedAndClockUncertainRequestsDoNotWrite() = runBlocking {
        val initial = timer("bound")
        val store = TestStore(initial)
        suspend fun verify(
            expected: TimerResult,
            snapshot: TimerState?,
            now: ProtectedTimeReading = clock(1_000).read(),
        ) {
            val engine = SessionTimerEngine(ProtectedClock { now }, store, TimerExpiryListener { fail("Unexpected expiry") })
            assertEquals(expected, engine.extendRunningNormal(
                initial.identity, 5_000,
                readOwned = { snapshot }, checkpointOf = { it },
                compareAndSave = { _, _ -> error("Refused extension attempted a write") },
            ))
        }

        verify(TimerResult.UNAVAILABLE, null)
        verify(TimerResult.NOT_FOUND, initial.copy(identity = initial.identity.copy(generation = UUID.randomUUID())))
        verify(TimerResult.NOT_RUNNING, initial.copy(phase = TimerPhase.PAUSED))
        verify(TimerResult.UNAVAILABLE, initial.copy(protection = ProfileProtectionLevel.PASSWORD))
        verify(TimerResult.EXPIRED, initial.copy(phase = TimerPhase.EXPIRED, consumedMillis = initial.durationMillis))
        verify(TimerResult.EXPIRED, initial, clock(60_000).read())
        verify(TimerResult.UNAVAILABLE, initial.copy(elapsedUnverified = true))
        verify(TimerResult.UNAVAILABLE, initial, clock(1_000).read().copy(bootId = "new-boot"))
        verify(TimerResult.UNAVAILABLE, initial, clock(1_000).read().copy(monotonicMillis = null))
        assertEquals(initial, store.state("bound"))
    }

    @Test
    fun extensionLosesToEndOrAChangedCheckpointAndDoesNotReplay() = runBlocking {
        val initial = timer("bound")
        for (replacement in listOf(null, initial.copy(consumedMillis = 2_000), timer("bound"))) {
            val store = TestStore(initial)
            val engine = SessionTimerEngine(clock(1_000), store, TimerExpiryListener { fail("Unexpected expiry") })
            var writes = 0
            assertEquals(TimerResult.UNAVAILABLE, engine.extendRunningNormal(
                initial.identity, 5_000, readOwned = { initial }, checkpointOf = { it },
                compareAndSave = { old, _ ->
                    writes++
                    if (replacement == null) store.remove("bound")
                    else store.records["bound"] = TimerRecord.Valid(replacement)
                    (store.load("bound") as? TimerRecord.Valid)?.state == old
                },
            ))
            assertEquals(1, writes)
            assertEquals(replacement, (store.load("bound") as? TimerRecord.Valid)?.state)
        }
    }

    private fun clock(millis: Long) = ProtectedClock { ProtectedTimeReading(millis, "same-fixture-boot") }

    private fun timer(key: String) = TimerState(
        TimerIdentity(key, UUID.randomUUID()), ProfileProtectionLevel.NORMAL, TimerPhase.RUNNING,
        60_000L, 0, clock(0).read(),
    )

    private class TestStore(vararg initial: TimerState) : SessionTimerStore {
        val records = initial.associateTo(linkedMapOf<String, TimerRecord>()) { it.identity.timerId to TimerRecord.Valid(it) }
        var beforeSave: (TimerState) -> Unit = {}
        fun state(id: String) = (records.getValue(id) as TimerRecord.Valid).state
        fun remove(id: String) = records.remove(id)
        override suspend fun loadAll(): List<TimerRecord> = records.values.toList()
        override suspend fun load(timerId: String): TimerRecord? = records[timerId]
        override suspend fun save(state: TimerState) {
            beforeSave(state)
            records[state.identity.timerId] = TimerRecord.Valid(state)
        }
        override suspend fun delete(timerId: String): Boolean = remove(timerId) != null
    }
}
