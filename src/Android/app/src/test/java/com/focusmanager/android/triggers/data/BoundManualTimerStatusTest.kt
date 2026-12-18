package com.focusmanager.android.triggers.data

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.InMemoryTimerStore
import com.focusmanager.android.triggers.core.*
import java.util.UUID
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class BoundManualTimerStatusTest {
    private val session = UUID.randomUUID().toString()
    private val generation = UUID.randomUUID()
    private val initial = BoundTimerObservation.Owned("profile", 123, 1, TimerState(
        TimerIdentity(checkNotNull(ManualProfileTimerBinding.timerId(session)), generation),
        ProfileProtectionLevel.NORMAL, TimerPhase.RUNNING, 60_000, 1_000, ProtectedTimeReading(1_000, "one"),
    ))

    @Test fun noClockSampleForInvalidAbsentIneligibleUnverifiedOrWrongGeneration() = runBlocking {
        suspend fun input(s: String, gen: UUID) = sampleBoundManualTimerStatus(s, gen,
            { error("must not observe") }, { error("must not sample") })
        assertEquals(BoundManualTimerStatus.InvalidRequest, input("not-a-session", generation))
        assertEquals(BoundManualTimerStatus.InvalidRequest, input(session, UUID(0, 0)))
        val cases = listOf(
            BoundTimerObservation.NoSession to BoundManualTimerStatus.NoSession,
            BoundTimerObservation.Untimed to BoundManualTimerStatus.Untimed,
            BoundTimerObservation.IneligibleOwner to BoundManualTimerStatus.IneligibleOwner,
            BoundTimerObservation.Unavailable to BoundManualTimerStatus.Unavailable,
            initial.copy(state = initial.state.copy(identity = initial.state.identity.copy(generation = UUID.randomUUID())))
                to BoundManualTimerStatus.Changed,
            initial.copy(state = initial.state.copy(protection = ProfileProtectionLevel.STRICT))
                to BoundManualTimerStatus.Unavailable,
        )
        for ((observed, expected) in cases) {
            var samples = 0
            assertEquals(expected, sampleBoundManualTimerStatus(session, generation, { observed },
                { samples++; error("unexpected sample") }))
            assertEquals(0, samples)
        }
    }

    @Test fun runningPausedDueAndUnverifiedAreReadOnlyNotDelivery() = runBlocking {
        val store = InMemoryTimerStore()
        var now = ProtectedTimeReading(11_000, "one")
        val engine = SessionTimerEngine({ now }, store, { error("must not deliver") })
        suspend fun sample(o: BoundTimerObservation.Owned = initial): BoundManualTimerStatus {
            var loads = 0
            return sampleBoundManualTimerStatus(session, generation, { loads++; o }, engine::sampleCheckpointStatus)
                .also { assertEquals(2, loads) }
        }
        assertEquals(BoundManualTimerStatus.Sampled(BoundManualTimerPhase.RUNNING, 49_000, false), sample())
        assertEquals(BoundManualTimerStatus.Sampled(BoundManualTimerPhase.PAUSED, 59_000, false),
            sample(initial.copy(state = initial.state.copy(phase = TimerPhase.PAUSED))))
        now = ProtectedTimeReading(80_000, "rebooted")
        assertEquals(BoundManualTimerStatus.Sampled(BoundManualTimerPhase.RUNNING, 59_000, true), sample())
        now = ProtectedTimeReading(80_000, "one")
        assertEquals(BoundManualTimerStatus.Sampled(BoundManualTimerPhase.DUE_AWAITING_END, 0, false), sample())
        assertTrue(store.rows.isEmpty())
    }

    @Test fun changedOwnerOrCheckpointOfSameGenerationNeverPublishesStaleSample() = runBlocking {
        val cases = listOf(
            initial.copy(profileId = "other"),
            initial.copy(sessionStartedAt = 456),
            initial.copy(profileRevision = 2),
            initial.copy(state = initial.state.copy(phase = TimerPhase.PAUSED)),
            initial.copy(state = initial.state.copy(consumedMillis = 2_000)),
            initial.copy(state = initial.state.copy(checkpoint = ProtectedTimeReading(5_000, "one"))),
            initial.copy(state = initial.state.copy(identity = initial.state.identity.copy(generation = UUID.randomUUID()))),
            BoundTimerObservation.NoSession, BoundTimerObservation.Untimed, BoundTimerObservation.IneligibleOwner,
        )
        for (next in cases + BoundTimerObservation.Unavailable) {
            val order = mutableListOf<String>()
            val actual = sampleBoundManualTimerStatus(session, generation, {
                val row = if (order.isEmpty()) initial else next
                order += "read"
                row
            }, {
                order += "clock"
                TimerStatus(TimerStatusKind.RUNNING, 55_000L)
            })
            assertEquals(listOf("read", "clock", "read"), order)
            assertEquals(if (next == BoundTimerObservation.Unavailable) BoundManualTimerStatus.Unavailable
                else BoundManualTimerStatus.Changed, actual)
        }
    }

    @Test fun cancellationPropagatesWhileReadFailureIsUnavailable() = runBlocking {
        val cancelled = CancellationException("leave")
        try {
            sampleBoundManualTimerStatus(session, generation, { initial }, { throw cancelled })
            fail("cancelled request returned")
        } catch (e: CancellationException) {
            assertSame(cancelled, e)
        }
        assertEquals(BoundManualTimerStatus.Unavailable, sampleBoundManualTimerStatus(session, generation,
            { initial }, { throw IllegalStateException("clock failed") }))
    }
}
