package com.focusmanager.android.triggers.data

import android.app.Application
import android.content.Context
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerResult
import com.focusmanager.android.triggers.core.TimerState
import com.focusmanager.android.triggers.core.TimerStatus
import com.focusmanager.android.triggers.core.TimerStatusKind
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant
import java.util.UUID
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class RoomSessionTimerStoreTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun completeVersionedStateRoundTripsAfterClosingAndReopeningRoom() = runTest {
        val checkpoint = ProtectedTimeReading(Long.MIN_VALUE, "boot-α", WallClockReading(Instant.MIN, true))
        val states = listOf(
            state("a").copy(checkpoint = checkpoint, elapsedUnverified = true),
            state("b").copy(phase = TimerPhase.PAUSED, protection = ProfileProtectionLevel.PASSWORD,
                checkpoint = ProtectedTimeReading(null, null, WallClockReading(Instant.MAX, false))),
            state("c").copy(phase = TimerPhase.EXPIRED, protection = ProfileProtectionLevel.FRICTION,
                checkpoint = ProtectedTimeReading(), consumedMillis = 120_000L, expiryReported = true),
            state("d").copy(protection = ProfileProtectionLevel.NORMAL,
                checkpoint = ProtectedTimeReading(Long.MAX_VALUE, null,
                    WallClockReading(Instant.parse("2026-01-01T00:00:00.123456789Z"), false))),
        )
        withFileDatabase { open ->
            open().useDatabase { db ->
                val store = RoomSessionTimerStore(db)
                for (value in states.reversed()) store.save(value)
            }
            open().useDatabase { db ->
                val store = RoomSessionTimerStore(db)
                assertEquals(states.map { TimerRecord.Valid(it) }, store.loadAll())
                for (value in states) assertEquals(TimerRecord.Valid(value), store.load(value.identity.timerId))
                assertNull(store.load("missing"))
            }
        }
    }

    @Test
    fun reconstructionCreditsOnlyVerifiedElapsedEvidence() = runTest {
        val initial = Instant.parse("2026-01-01T00:00:00Z")
        var reading = ProtectedTimeReading(0L, "boot-a", WallClockReading(initial, true))
        val clock = ProtectedClock { reading }
        val listener = TimerExpiryListener { fail("Unexpected expiry") }
        withFileDatabase { open ->
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), listener)
                assertEquals(TimerResult.STARTED, timers.start("timed", 180_000, ProfileProtectionLevel.NORMAL))
            }
            reading = ProtectedTimeReading(30_000L, "boot-a", WallClockReading(initial.minusSeconds(999), true))
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), listener)
                timers.tick()
                assertEquals(TimerStatus(TimerStatusKind.RUNNING, 150_000L), timers.status("timed"))
            }
            reading = ProtectedTimeReading(100_000L, "boot-b", WallClockReading(initial.plusSeconds(5_000), false))
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), listener)
                timers.tick()
                assertEquals(TimerStatus(TimerStatusKind.RUNNING, 150_000L, elapsedUnverified = true),
                    timers.status("timed"))
            }
            reading = ProtectedTimeReading(Long.MAX_VALUE, null, WallClockReading(initial.plusSeconds(6_000), true))
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), listener)
                assertEquals(TimerStatus(TimerStatusKind.RUNNING, 150_000L, elapsedUnverified = true),
                    timers.status("timed"))
            }
        }
    }

    @Test
    fun twoAlreadyTrustedClockReadingsAndExpiryDeliverySurviveReconstruction() = runTest {
        val start = Instant.parse("2026-01-01T00:00:00.123456789Z")
        var reading = ProtectedTimeReading(0L, "boot-a", WallClockReading(start, true))
        val clock = ProtectedClock { reading }
        val identity = state("timed").identity
        val delivered = mutableListOf<TimerIdentity>()
        val collect = TimerExpiryListener { delivered += it }
        withFileDatabase { open ->
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), collect) { identity.generation }
                assertEquals(TimerResult.STARTED, timers.start("timed", 60_000, ProfileProtectionLevel.NORMAL))
            }
            reading = ProtectedTimeReading(0L, "boot-b", WallClockReading(start.plusSeconds(60), true))
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db),
                    TimerExpiryListener { error("synthetic delivery failure") })
                assertTrue(runCatching { timers.tick() }.exceptionOrNull() is IllegalStateException)
                assertEquals(TimerStatus(TimerStatusKind.EXPIRED, 0), timers.status("timed"))
            }
            open().useDatabase { db ->
                SessionTimerEngine(clock, RoomSessionTimerStore(db), collect).tick()
                assertEquals(listOf(identity), delivered)
            }
            open().useDatabase { db ->
                val timers = SessionTimerEngine(clock, RoomSessionTimerStore(db), collect)
                timers.tick()
                assertEquals(listOf(identity), delivered)
                assertEquals(TimerStatus(TimerStatusKind.EXPIRED, 0, expiryReported = true), timers.status("timed"))
            }
        }
    }

    @Test
    fun malformedAndFutureCheckpointsStayUnavailableAndAreNotSilentlyReplaced() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomSessionTimerStore(db)
            val changes = listOf(
                "state_version = 'bad'",
                "state_version = 1.5",
                "state_version = 0",
                "duration_ms = 119999.5",
                "duration_ms = 1",
                "consumed_ms = 120000",
                "expiry_reported = 1",
                "elapsed_unverified = 4294967297",
                "elapsed_unverified = 'true'",
                "monotonic_ms = X'00'",
                "boot_id = ''",
                "boot_id = X'00'",
                "wall_utc = 'malformed', wall_trusted = 1",
                "wall_utc = '2026-01-01T00:00:00Z', wall_trusted = 2",
                "wall_utc = '2026-01-01T00:00:00Z', wall_trusted = NULL",
                "wall_utc = NULL, wall_trusted = 1",
                "generation = '1-1-1-1-1'",
                "protection = 'not-a-level'",
                "phase = 'not-a-phase'",
            )
            val sql = db.openHelper.writableDatabase
            val timers = SessionTimerEngine(ProtectedClock { ProtectedTimeReading() }, store,
                TimerExpiryListener { fail("Unreadable checkpoints cannot deliver expiry") })
            for ((i, change) in changes.withIndex()) {
                val id = "corrupt-$i"
                store.save(state(id))
                sql.execSQL("UPDATE session_timers SET $change WHERE timer_id = ?", arrayOf(id))
                assertSame(change, TimerRecord.Corrupt, store.load(id))
                assertEquals(TimerStatus(TimerStatusKind.UNAVAILABLE), timers.status(id))
                assertTrue(runCatching { store.save(state(id)) }.exceptionOrNull() is IllegalStateException)
                assertSame(TimerRecord.Corrupt, store.load(id))
            }
            store.save(state("future"))
            sql.execSQL("UPDATE session_timers SET state_version = 4294967297, generation = X'00' WHERE timer_id = 'future'")
            assertSame(TimerRecord.UnsupportedVersion, store.load("future"))
            assertTrue(runCatching { store.save(state("future")) }.exceptionOrNull() is IllegalStateException)
            assertEquals(TimerResult.ALREADY_EXISTS, timers.start("future", 120_000L, ProfileProtectionLevel.NORMAL))
            assertEquals(TimerStatus(TimerStatusKind.UNAVAILABLE), timers.status("future"))
            store.save(state("valid"))
            timers.tick()
            assertEquals(changes.size, store.loadAll().count { it == TimerRecord.Corrupt })
            assertEquals(1, store.loadAll().count { it == TimerRecord.UnsupportedVersion })
            assertTrue(store.load("valid") is TimerRecord.Valid)
            assertTrue(store.delete("future"))
            assertFalse(store.delete("future"))
            assertNull(store.load("future"))
        }
    }

    @Test
    fun staleGenerationCannotReplaceSameTimerIdAndSameGenerationUpdateStillWorks() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomSessionTimerStore(db)
            val old = state("id")
            val replacement = old.copy(identity = TimerIdentity("id", UUID(3, 4)))
            store.save(old)
            assertTrue(store.delete("id"))
            store.save(replacement)
            assertTrue(runCatching { store.save(old) }.exceptionOrNull() is IllegalStateException)
            assertEquals(TimerRecord.Valid(replacement), store.load("id"))
            val updated = replacement.copy(consumedMillis = 1_000L)
            store.save(updated)
            assertEquals(TimerRecord.Valid(updated), store.load("id"))
        }
    }

    private fun state(id: String) = TimerState(
        TimerIdentity(id, UUID(1, 2)), ProfileProtectionLevel.STRICT, TimerPhase.RUNNING,
        120_000, 30_000, ProtectedTimeReading(),
    )

    private inline fun withFileDatabase(test: (() -> FocusManagerDatabase) -> Unit) {
        val name = "timers-${UUID.randomUUID()}.db"
        try {
            // Exercise a real host database file without depending on the Windows
            // Robolectric legacy SQLite shadow's WAL sidecar/reopen behavior.
            test {
                Room.databaseBuilder(context, FocusManagerDatabase::class.java, name)
                    .addMigrations(*FocusManagerDatabase.MIGRATIONS)
                    .setJournalMode(RoomDatabase.JournalMode.TRUNCATE)
                    .build()
            }
        } finally {
            context.deleteDatabase(name)
        }
    }
}
