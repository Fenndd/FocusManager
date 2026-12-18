package com.focusmanager.android.triggers.data

import android.app.Application
import android.content.Context
import android.database.sqlite.SQLiteDatabaseLockedException
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.limits.*
import com.focusmanager.android.triggers.limits.LaunchQueue
import com.focusmanager.android.triggers.limits.UsageQueue
import java.nio.ByteBuffer
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import java.util.UUID
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class RoomLimitLedgerStoreTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val beforeMidnight = Instant.parse("2026-01-01T23:59:59.500Z")
    private val today = LocalDate.parse("2026-01-02")
    private val yesterday = today.minusDays(1)
    private val app = LimitTarget(LimitTargetKind.APP, "org.synthetic.target")
    private val web = LimitTarget(LimitTargetKind.WEBSITE, app.id)
    private val other = LimitTarget(LimitTargetKind.APP, "org.synthetic.other")
    private val limit = LaunchLimit("synthetic-policy", "synthetic-profile", app.id, 1)
    private val clock = ProtectedClock { reading(1_500) }

    @Test
    fun reopenedEnginesKeepCaptureDatesTypeAndReceiptIdentity() = runTest {
        val event = event(1)
        val a = UsageInterval(app, reading(0), reading(1_500), ZoneOffset.UTC)
        withFile { open ->
            open().useDatabase { db ->
                val store = RoomLimitLedgerStore(db)
                val usage = UsageQueue().also { it.add(a); it.add(a.copy(target = web)) }
                budget(store, usage).tick(emptyList())
                assertEquals(LaunchOutcome.COUNTED, launcher(store, event).tick(listOf(limit)).results.single().outcome)
            }
            open().useDatabase { db ->
                val store = RoomLimitLedgerStore(db)
                budget(store, UsageQueue().also { it.add(a.copy(captureZone = ZoneOffset.ofHours(5))) }).tick(emptyList())
                val replay = launcher(store, event).tick(listOf(limit)).results.single()
                assertEquals(LaunchOutcome.COUNTED, replay.outcome)
                assertTrue(replay.redelivery)
                for (conflict in listOf(event.copy(date = yesterday), event.copy(targetId = other.id))) {
                    val result = launcher(store, conflict).tick(listOf(limit)).results.single()
                    assertEquals(LaunchOutcome.UNAVAILABLE, result.outcome)
                    assertFalse(result.redelivery)
                }
                store.transaction { tx ->
                    assertEquals(UsageRead(LedgerRowStatus.VALID, listOf(UsageSpan(yesterday, "boot", 0, 500))),
                        tx.readTargetUsage(app, yesterday))
                    assertEquals(UsageRead(LedgerRowStatus.VALID, listOf(UsageSpan(today, "boot", 500, 1_500))),
                        tx.readTargetUsage(app, today))
                    assertEquals(tx.readTargetUsage(app, today), tx.readTargetUsage(web, today))
                    assertEquals(LaunchRead(LedgerRowStatus.VALID, LaunchCounts(1, 0)), tx.readLaunches(app, today))
                    assertEquals(LedgerRowStatus.MISSING, tx.readLaunches(other, today).status)
                    assertEquals(LedgerRowStatus.MISSING, tx.readLegacyLaunches(app, today).status)
                    assertEquals(LedgerRowStatus.MISSING, tx.readLegacyCounter(limit.id, today, LegacyCounter.USAGE).status)
                }
            }
        }
    }

    @Test
    fun separateHandlesSerializeDuplicateAndLastAllowedAdmission() = runTest {
        withFile { open ->
            open().useDatabase { a ->
                open().useDatabase { b ->
                    val first = RoomLimitLedgerStore(a)
                    val second = RoomLimitLedgerStore(b)
                    // Open both same-file connections before overlapping transactions.
                    first.transaction { Unit }
                    second.transaction { Unit }
                    suspend fun race(e1: LaunchEvent, e2: LaunchEvent): List<LaunchEventResult> {
                        val left = async { launcher(first, e1).tick(listOf(limit)).results.single() }
                        val right = async { launcher(second, e2).tick(listOf(limit)).results.single() }
                        return listOf(left.await(), right.await())
                    }
                    val racing = race(event(2), event(3))
                    assertEquals(setOf(LaunchOutcome.COUNTED, LaunchOutcome.DENIED), racing.map { it.outcome }.toSet())
                    val duplicate = race(event(4), event(4))
                    assertTrue(duplicate.all { it.outcome == LaunchOutcome.DENIED })
                    assertEquals(1, duplicate.count { it.redelivery })
                    first.transaction { tx ->
                        assertEquals(LaunchCounts(1, 2), tx.readLaunches(app, today).counts)
                    }
                }
            }
        }
    }

    @Test
    fun duplicateReceiptRollsBackCoverageReplacementAndCounters() = runTest {
        val old = UsageSpan(today, "boot", 10, 20)
        val replacement = old.copy(endMillis = 30)
        val priorReceipt = receipt(5)
        withFile { open ->
            open().useDatabase { db ->
                val store = RoomLimitLedgerStore(db)
                store.transaction { tx ->
                    tx.updateUsage(app, emptyList(), listOf(old))
                    tx.writeLaunches(app, today, LaunchCounts(1, 0))
                    tx.writeReceipt(priorReceipt)
                }
                val failure = runCatching {
                    store.transaction { tx ->
                        tx.updateUsage(app, listOf(old), listOf(replacement))
                        tx.writeLaunches(app, today, LaunchCounts(1, 1))
                        tx.writeReceipt(receipt(6))
                        tx.writeReceipt(priorReceipt.copy(outcome = LaunchOutcome.DENIED))
                    }
                }.exceptionOrNull()
                assertTrue(failure is android.database.sqlite.SQLiteConstraintException)
            }
            open().useDatabase { db ->
                RoomLimitLedgerStore(db).transaction { tx ->
                    assertEquals(listOf(old), tx.readTargetUsage(app, today).spans)
                    assertEquals(LaunchCounts(1, 0), tx.readLaunches(app, today).counts)
                    assertEquals(priorReceipt, tx.readReceipt(priorReceipt.eventId).receipt)
                    assertEquals(ReceiptRead(LedgerRowStatus.MISSING), tx.readReceipt(event(6).eventId))
                }
            }
        }
    }

    @Test
    fun lockRaisedAfterCallbackEntryRollsBackWithoutReplayingWork() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomLimitLedgerStore(db)
            val failure = SQLiteDatabaseLockedException("synthetic transaction body failure")
            var calls = 0
            val thrown = runCatching {
                store.transaction { tx ->
                    calls++
                    tx.writeLaunches(app, today, LaunchCounts(1, 0))
                    throw failure
                }
            }.exceptionOrNull()
            assertSame(failure, thrown)
            assertEquals(1, calls)
            assertEquals(LaunchRead(LedgerRowStatus.MISSING), store.transaction { it.readLaunches(app, today) })
        }
    }

    @Test
    fun typedRowsRejectFutureAndMalformedDataWithoutReplacingIt() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomLimitLedgerStore(db)
            val date = today.toEpochDay()
            val old = UsageSpan(today, "boot", 10, 20)
            val event = event(7)
            val eventKey = ByteBuffer.allocate(16).putLong(0).putLong(7).array()
            val sqlite = db.openHelper.writableDatabase
            store.transaction { tx ->
                tx.updateUsage(app, emptyList(), listOf(old))
                tx.updateUsage(web, emptyList(), listOf(old))
                tx.writeLaunches(app, today, LaunchCounts(1, 0))
                tx.writeLaunches(other, today, LaunchCounts(2, 0))
                tx.writeReceipt(receipt(7))
            }
            sqlite.execSQL("UPDATE limit_usage_spans SET state_version=4294967297 WHERE target_kind='APP'")
            sqlite.execSQL("UPDATE limit_usage_spans SET end_ms=20.25 WHERE target_kind='WEBSITE'")
            sqlite.execSQL("UPDATE limit_launch_counts SET launches=1.5 WHERE app_id=?", arrayOf(app.id))
            sqlite.execSQL("UPDATE limit_launch_counts SET device_day=? WHERE app_id=?", arrayOf(Long.MAX_VALUE, other.id))
            sqlite.execSQL("UPDATE limit_launch_receipts SET state_version=4294967297,outcome=X'00' WHERE event_id=?",
                arrayOf(eventKey))
            val observations = store.transaction { tx ->
                assertEquals(LedgerRowStatus.UNSUPPORTED_VERSION, tx.readTargetUsage(app, today).status)
                assertEquals(LedgerRowStatus.UNSUPPORTED_VERSION, tx.readTouches(app, old.copy(date = yesterday)).status)
                assertEquals(LedgerRowStatus.CORRUPT, tx.readTouches(web, old).status)
                assertEquals(LedgerRowStatus.CORRUPT, tx.readLaunches(app, today).status)
                assertEquals(LedgerRowStatus.CORRUPT, tx.readLaunches(other, today).status)
                tx.readReceipt(event.eventId)
            }
            assertEquals(ReceiptRead(LedgerRowStatus.UNSUPPORTED_VERSION), observations)
            assertTrue(runCatching {
                store.transaction { it.updateUsage(app, listOf(old), emptyList()) }
            }.isFailure)
            assertTrue(runCatching {
                store.transaction { it.writeLaunches(app, today, LaunchCounts(3, 0)) }
            }.isFailure)
            assertEquals(LaunchOutcome.UNAVAILABLE, launcher(store, event).tick(listOf(limit)).results.single().outcome)
            assertEquals("4294967297", scalar(db, "SELECT quote(state_version) FROM limit_usage_spans WHERE target_kind='APP'"))
            assertEquals("20.25", scalar(db, "SELECT quote(end_ms) FROM limit_usage_spans WHERE target_kind='WEBSITE'"))
            assertEquals("1.5", scalar(db, "SELECT quote(launches) FROM limit_launch_counts WHERE device_day=$date"))
            assertEquals("4294967297:X'00'", scalar(db,
                "SELECT quote(state_version)||':'||quote(outcome) FROM limit_launch_receipts"))
            sqlite.execSQL("UPDATE limit_launch_receipts SET state_version=1")
            assertEquals(ReceiptRead(LedgerRowStatus.CORRUPT), store.transaction { it.readReceipt(event.eventId) })
        }
    }

    @Test
    fun contradictoryDateAttributionIsUnavailableAndStaleOverlapCannotReplaceCoverage() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomLimitLedgerStore(db)
            val a = UsageSpan(yesterday, "boot", 10, 30)
            store.transaction { tx ->
                tx.updateUsage(app, emptyList(), listOf(a))
                tx.updateUsage(web, emptyList(), listOf(a.copy(date = today)))
            }
            // Contradictory capture metadata in a synthetic fixture, not a second attribution.
            db.openHelper.writableDatabase.execSQL(
                """INSERT INTO limit_usage_spans
                   (target_kind,target_id,boot_id,start_ms,end_ms,device_day,state_version) VALUES (?,?,?,?,?,?,1)""",
                arrayOf(app.kind.name, app.id, a.bootId, 15, 35, today.toEpochDay()),
            )
            store.transaction { tx ->
                for (day in listOf(yesterday, today)) {
                    assertEquals(UsageRead(LedgerRowStatus.CORRUPT), tx.readTargetUsage(app, day))
                }
                assertEquals(UsageRead(LedgerRowStatus.CORRUPT),
                    tx.readTouches(app, a.copy(startMillis = 5, endMillis = 12)))
                assertEquals(UsageRead(LedgerRowStatus.VALID, listOf(a.copy(date = today))), tx.readTargetUsage(web, today))
            }
            val limits = listOf(TimeBudgetLimit("limit", "p", LimitTargetKind.APP, listOf(app), 1))
            val status = budget(store, UsageQueue()).tick(limits).single()
            assertEquals(TimeBudgetState.UNAVAILABLE, status.state)
            assertEquals(0L, status.consumedMillis)
            assertEquals("2", scalar(db, "SELECT COUNT(*) FROM limit_usage_spans WHERE target_kind='APP'"))

            val left = UsageSpan(yesterday, "guard", 0, 10)
            val right = UsageSpan(today, "guard", 20, 30)
            val otherBoot = right.copy(bootId = "independent")
            store.transaction { tx -> tx.updateUsage(other, emptyList(), listOf(left, right, otherBoot)) }
            assertTrue(runCatching {
                store.transaction { it.updateUsage(other, listOf(left), listOf(left.copy(endMillis = 25))) }
            }.isFailure)
            store.transaction { tx ->
                assertEquals(listOf(left), tx.readTargetUsage(other, yesterday).spans)
                val adjacent = left.copy(endMillis = right.startMillis)
                tx.updateUsage(other, listOf(left), listOf(adjacent))
                assertEquals(listOf(adjacent, right), tx.readTouches(other, right).spans)
                assertEquals(listOf(otherBoot), tx.readTouches(other, otherBoot).spans)
            }
        }
    }

    @Test
    fun pendingReplayDoesNotMaskExactCurrentDayExhaustionAfterReopening() = runTest {
        val older = UsageSpan(yesterday, "boot", 0, 500)
        val current = UsageSpan(today, "boot", 500, 1_500)
        val limit = TimeBudgetLimit("budget", "p", app.kind, listOf(app), 1_000)
        // The same old capture is offered again with a zone that labels it as today.
        val replay = UsageInterval(app, reading(0), reading(500), ZoneOffset.ofHours(5))
        withFile { open ->
            open().useDatabase { db ->
                RoomLimitLedgerStore(db).transaction { tx ->
                    tx.updateUsage(app, emptyList(), listOf(older, current))
                    tx.updateUsage(other, emptyList(), listOf(current))
                }
                db.openHelper.writableDatabase.execSQL(
                    "UPDATE limit_usage_spans SET state_version=2 WHERE target_id=? AND device_day=?",
                    arrayOf(app.id, yesterday.toEpochDay()),
                )
                db.openHelper.writableDatabase.execSQL(
                    "UPDATE limit_usage_spans SET state_version=2 WHERE target_id=?",
                    arrayOf(other.id),
                )
            }
            open().useDatabase { db ->
                val store = RoomLimitLedgerStore(db)
                val attributed = UsageCoverage.attribute(replay).single()
                assertEquals(older.copy(date = today), attributed)
                store.transaction { tx ->
                    assertEquals(UsageRead(LedgerRowStatus.VALID, listOf(current)), tx.readTargetUsage(app, today))
                    assertEquals(LedgerRowStatus.UNSUPPORTED_VERSION, tx.readTouches(app, attributed).status)
                    assertEquals(LedgerRowStatus.UNSUPPORTED_VERSION, tx.readTargetUsage(other, today).status)
                }

                val larger = limit.copy(id = "budget-larger", allowanceMillis = 1_001)
                val group = limit.copy(id = "budget-group", kind = LimitTargetKind.GROUP, members = listOf(app, other))
                val engine = budget(store, UsageQueue().also { it.add(replay) })
                repeat(2) { // The second tick retries the retained observation with no new delivery.
                    val (exact, below, unknownCurrent) = engine.tick(listOf(limit, larger, group))
                    assertEquals(TimeBudgetState.EXHAUSTED, exact.state)
                    assertEquals(1_000L, exact.consumedMillis)
                    assertEquals(TimeBudgetState.UNAVAILABLE, below.state)
                    assertEquals(TimeBudgetState.UNAVAILABLE, unknownCurrent.state)
                }
                assertEquals("2", scalar(db,
                    "SELECT state_version FROM limit_usage_spans WHERE target_id='${app.id}' AND device_day=${yesterday.toEpochDay()}"))
                assertEquals("2", scalar(db, "SELECT COUNT(*) FROM limit_usage_spans WHERE target_id='${app.id}'"))
            }
        }
    }

    @Test
    fun fullWidthValuesAndTouchingExtremesDoNotWrapOrLeakAcrossKeys() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = RoomLimitLedgerStore(db)
            val earliest = UsageSpan(LocalDate.MIN, "boot", 0, 5)
            val latest = UsageSpan(LocalDate.MAX, "boot", Long.MAX_VALUE - 10, Long.MAX_VALUE)
            val touches = latest.copy(date = today, startMillis = latest.startMillis - 2, endMillis = latest.startMillis)
            val anotherBoot = latest.copy(bootId = "other-boot")
            store.transaction { tx ->
                tx.updateUsage(app, emptyList(), listOf(earliest, latest, anotherBoot))
                tx.updateUsage(web, emptyList(), listOf(latest))
                tx.writeLaunches(app, LocalDate.MIN, LaunchCounts(Long.MAX_VALUE, Long.MAX_VALUE - 1))
                tx.writeReceipt(receipt(8).copy(date = LocalDate.MAX))
                assertEquals(listOf(earliest), tx.readTargetUsage(app, LocalDate.MIN).spans)
                assertEquals(listOf(latest), tx.readTouches(app, touches).spans)
                assertEquals(listOf(anotherBoot), tx.readTouches(app, anotherBoot).spans)
                assertEquals(listOf(latest), tx.readTouches(web, latest).spans)
                assertEquals(LaunchCounts(Long.MAX_VALUE, Long.MAX_VALUE - 1), tx.readLaunches(app, LocalDate.MIN).counts)
                assertEquals(LocalDate.MAX, tx.readReceipt(event(8).eventId).receipt?.date)
            }
            val closed = store.transaction { it }
            assertTrue(runCatching { closed.readLaunches(app, today) }.exceptionOrNull() is IllegalStateException)
        }
    }

    private fun reading(ms: Long) =
        ProtectedTimeReading(ms, "boot", WallClockReading(beforeMidnight.plusMillis(ms)))

    private fun event(id: Long) = LaunchEvent(app.id, LaunchEventKind.DELIBERATE_OPEN, clock.read(), UUID(0, id), today)

    private fun receipt(id: Long) = LaunchReceipt(event(id).eventId, app, today, LaunchOutcome.COUNTED)

    private fun launcher(store: RoomLimitLedgerStore, event: LaunchEvent) =
        LaunchLimitEngine(clock, { ZoneOffset.UTC }, LaunchQueue().also { it.add(event) }, store)

    private fun budget(store: RoomLimitLedgerStore, usage: UsageQueue) =
        TimeBudgetEngine(clock, { ZoneOffset.UTC }, usage, store, LimitTargetKind.entries.toSet())

    private fun scalar(db: FocusManagerDatabase, query: String): String =
        db.openHelper.readableDatabase.query(query).use { it.moveToFirst(); it.getString(0) }

    private inline fun withFile(test: (() -> FocusManagerDatabase) -> Unit) {
        val name = "limits-${UUID.randomUUID().toString().take(12)}.db"
        try {
            // Same host-only journaling fixture as the timer slice; no production journal change.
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
