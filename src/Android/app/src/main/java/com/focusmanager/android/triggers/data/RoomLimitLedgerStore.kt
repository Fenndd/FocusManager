package com.focusmanager.android.triggers.data

import android.database.Cursor
import android.database.sqlite.SQLiteDatabaseLockedException
import androidx.sqlite.db.SupportSQLiteDatabase
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.triggers.core.limits.LaunchCounts
import com.focusmanager.android.triggers.core.limits.LaunchOutcome
import com.focusmanager.android.triggers.core.limits.LaunchRead
import com.focusmanager.android.triggers.core.limits.LaunchReceipt
import com.focusmanager.android.triggers.core.limits.LedgerRowStatus
import com.focusmanager.android.triggers.core.limits.LegacyCounter
import com.focusmanager.android.triggers.core.limits.LegacyCounterRead
import com.focusmanager.android.triggers.core.limits.LegacyLaunchRead
import com.focusmanager.android.triggers.core.limits.LimitLedgerStore
import com.focusmanager.android.triggers.core.limits.LimitLedgerTransaction
import com.focusmanager.android.triggers.core.limits.LimitTarget
import com.focusmanager.android.triggers.core.limits.LimitTargetKind
import com.focusmanager.android.triggers.core.limits.ReceiptRead
import com.focusmanager.android.triggers.core.limits.UsageRead
import com.focusmanager.android.triggers.core.limits.UsageSpan
import com.focusmanager.android.triggers.core.limits.validBootId
import java.nio.ByteBuffer
import java.time.LocalDate
import java.util.UUID
import java.util.concurrent.Callable
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withContext

/**
 * One SQLite transaction owns the complete synchronous ledger callback, even when separate
 * Room handles open the same file. Do not retain or use the transaction outside the callback.
 */
internal class RoomLimitLedgerStore(private val db: FocusManagerDatabase) : LimitLedgerStore {
    override suspend fun <T> transaction(work: (LimitLedgerTransaction) -> T): T =
        withContext(Dispatchers.IO) { transactionWithLockBackoff(work) }

    private suspend fun <T> transactionWithLockBackoff(work: (LimitLedgerTransaction) -> T): T {
        val context = currentCoroutineContext()
        var retries = 0
        while (true) {
            context.ensureActive()
            var entered = false
            try {
                return db.runInTransaction(Callable {
                    entered = true
                    context.ensureActive()
                    val step = Step(db.openHelper.writableDatabase)
                    try {
                        work(step).also { context.ensureActive() }
                    } finally {
                        step.close()
                    }
                })
            } catch (locked: SQLiteDatabaseLockedException) {
                // A contending writer can prevent BEGIN. Retry acquisition only: a
                // failure during the callback or commit must never replay application work.
                if (entered || retries >= MAX_ACQUISITION_RETRIES) throw locked
                delay(10L shl retries)
                retries++
            }
        }
    }

    private class Step(private val sql: SupportSQLiteDatabase) : LimitLedgerTransaction {
        private val thread = Thread.currentThread()
        private var active = true

        fun close() { active = false }

        private fun checkScope() {
            check(Thread.currentThread() === thread && active) { "Ledger transaction scope ended" }
        }

        override fun readTargetUsage(target: LimitTarget, date: LocalDate): UsageRead {
            checkScope()
            require(target.valid)
            return readUsage(
                target,
                "AND (device_day = ? OR $BAD_DAY)",
                arrayOf(date.toEpochDay(), days.first, days.last),
            )
        }

        override fun readTouches(target: LimitTarget, span: UsageSpan): UsageRead {
            checkScope()
            require(target.valid)
            // Examine the target's keys, not only today's rows. A malformed boot or range
            // key cannot be presumed outside the requested geometry.
            return readUsage(target, focus = span)
        }

        private fun readUsage(
            target: LimitTarget,
            tail: String = "",
            tailArgs: Array<out Any> = emptyArray(),
            focus: UsageSpan? = null,
        ): UsageRead =
            sql.query(
                """
                SELECT state_version, device_day, boot_id, start_ms, end_ms FROM limit_usage_spans
                WHERE target_kind = ? AND target_id = ? $tail
                ORDER BY boot_id, start_ms
                """.trimIndent(),
                arrayOf(target.kind.name, target.id, *tailArgs),
            ).use { cursor ->
                val rows = mutableListOf<UsageSpan>()
                while (cursor.moveToNext()) {
                    val status = cursor.version(0)
                    val boot = cursor.text(2)?.takeIf(::validBootId)
                        ?: return@use UsageRead(status.ifInvalid())
                    if (focus != null && boot != focus.bootId) continue
                    val start = cursor.integer(3)
                    val end = cursor.integer(4)
                    if (start == null || end == null || start < 0 || end <= start) {
                        return@use UsageRead(status.ifInvalid())
                    }
                    if (focus != null && (end < focus.startMillis || start > focus.endMillis)) continue
                    if (status != LedgerRowStatus.VALID) return@use UsageRead(status)
                    val date = cursor.date(1) ?: return@use UsageRead(LedgerRowStatus.CORRUPT)
                    val span = UsageSpan(date, boot, start, end)
                    // Even a day-specific read must reject contradictory capture history
                    // across dates; touching endpoints are valid half-open partitions.
                    if (hasConflictingUsage(target, span, skipSameStart = true)) {
                        return@use UsageRead(LedgerRowStatus.CORRUPT)
                    }
                    rows += span
                }
                UsageRead(if (rows.isEmpty()) LedgerRowStatus.MISSING else LedgerRowStatus.VALID, rows)
            }

        private fun hasConflictingUsage(target: LimitTarget, span: UsageSpan, skipSameStart: Boolean): Boolean =
            sql.query(
                """
                SELECT 1 FROM limit_usage_spans
                WHERE target_kind = ? AND target_id = ? AND boot_id = ?
                  AND (? = 0 OR start_ms IS NOT ?)
                  AND (typeof(start_ms) != 'integer' OR typeof(end_ms) != 'integer'
                       OR start_ms < 0 OR end_ms <= start_ms OR (start_ms < ? AND end_ms > ?))
                LIMIT 1
                """.trimIndent(),
                arrayOf(target.kind.name, target.id, span.bootId, if (skipSameStart) 1 else 0,
                    span.startMillis, span.endMillis, span.startMillis),
            ).use(Cursor::moveToFirst)

        override fun updateUsage(target: LimitTarget, before: List<UsageSpan>, after: List<UsageSpan>) {
            checkScope()
            require(target.valid)
            val previous = before.toSet()
            val next = after.toSet()
            require(previous.size == before.size && next.size == after.size)
            require(after.groupBy(UsageSpan::bootId).values.all { spans ->
                spans.sortedBy(UsageSpan::startMillis).zipWithNext().all { (a, b) -> a.endMillis <= b.startMillis }
            })
            for (row in previous - next) {
                val deleted = sql.delete(
                    "limit_usage_spans",
                    """target_kind = ? AND target_id = ? AND boot_id = ? AND start_ms = ? AND end_ms = ?
                       AND device_day = ? AND state_version = ? AND typeof(state_version) = 'integer'
                       AND typeof(start_ms) = 'integer' AND typeof(end_ms) = 'integer'
                       AND typeof(device_day) = 'integer'""",
                    arrayOf(target.kind.name, target.id, row.bootId, row.startMillis, row.endMillis,
                        row.date.toEpochDay(), ROW_VERSION),
                )
                check(deleted == 1) { "Usage checkpoint changed or is unreadable" }
            }
            for (row in next - previous) {
                check(!hasConflictingUsage(target, row, skipSameStart = false)) {
                    "Conflicting usage checkpoint"
                }
                sql.execSQL(
                    """INSERT INTO limit_usage_spans
                       (target_kind,target_id,boot_id,start_ms,end_ms,device_day,state_version) VALUES (?,?,?,?,?,?,?)""",
                    arrayOf(target.kind.name, target.id, row.bootId, row.startMillis, row.endMillis,
                        row.date.toEpochDay(), ROW_VERSION),
                )
            }
        }

        override fun readLaunches(target: LimitTarget, date: LocalDate): LaunchRead {
            checkScope()
            requireApp(target)
            val day = date.toEpochDay()
            return sql.query(
                """SELECT state_version, device_day, launches, denied FROM limit_launch_counts
                   WHERE app_id = ? AND (device_day = ? OR ${BAD_DAY})""",
                arrayOf(target.id, day, days.first, days.last),
            ).use { cursor ->
                if (!cursor.moveToFirst()) return@use LaunchRead(LedgerRowStatus.MISSING)
                val version = cursor.version(0)
                if (version != LedgerRowStatus.VALID) return@use LaunchRead(version)
                if (cursor.integer(1) != day) return@use LaunchRead(LedgerRowStatus.CORRUPT)
                val admitted = cursor.integer(2)?.takeIf { it >= 0 }
                    ?: return@use LaunchRead(LedgerRowStatus.CORRUPT)
                val denied = cursor.integer(3)?.takeIf { it >= 0 }
                    ?: return@use LaunchRead(LedgerRowStatus.CORRUPT)
                if (cursor.moveToNext()) return@use LaunchRead(LedgerRowStatus.CORRUPT)
                LaunchRead(LedgerRowStatus.VALID, LaunchCounts(admitted, denied))
            }
        }

        override fun writeLaunches(target: LimitTarget, date: LocalDate, counts: LaunchCounts) {
            when (readLaunches(target, date).status) {
                LedgerRowStatus.MISSING -> sql.execSQL(
                    """INSERT INTO limit_launch_counts (app_id,device_day,state_version,launches,denied)
                       VALUES (?,?,?,?,?)""",
                    arrayOf(target.id, date.toEpochDay(), ROW_VERSION, counts.launches, counts.denied),
                )
                LedgerRowStatus.VALID -> sql.execSQL(
                    "UPDATE limit_launch_counts SET launches = ?, denied = ? WHERE app_id = ? AND device_day = ?",
                    arrayOf(counts.launches, counts.denied, target.id, date.toEpochDay()),
                )
                else -> error("Launch counters are unreadable")
            }
        }

        override fun readReceipt(eventId: UUID): ReceiptRead {
            checkScope()
            require(eventId != nil)
            return sql.query(
                "SELECT state_version,app_id,device_day,outcome FROM limit_launch_receipts WHERE event_id = ?",
                arrayOf(eventId.storageKey()),
            ).use { cursor ->
                if (!cursor.moveToFirst()) return@use ReceiptRead(LedgerRowStatus.MISSING)
                val version = cursor.version(0)
                if (version != LedgerRowStatus.VALID) return@use ReceiptRead(version)
                val app = cursor.text(1)?.let { LimitTarget(LimitTargetKind.APP, it) }?.takeIf(LimitTarget::valid)
                    ?: return@use ReceiptRead(LedgerRowStatus.CORRUPT)
                val date = cursor.date(2) ?: return@use ReceiptRead(LedgerRowStatus.CORRUPT)
                val outcome = when (cursor.text(3)) {
                    "COUNTED" -> LaunchOutcome.COUNTED
                    "DENIED" -> LaunchOutcome.DENIED
                    else -> return@use ReceiptRead(LedgerRowStatus.CORRUPT)
                }
                ReceiptRead(LedgerRowStatus.VALID, LaunchReceipt(eventId, app, date, outcome))
            }
        }

        override fun writeReceipt(receipt: LaunchReceipt) {
            checkScope()
            requireApp(receipt.target)
            require(receipt.eventId != nil)
            // A plain INSERT enforces a global, immutable identity, also across Room handles.
            sql.execSQL(
                """INSERT INTO limit_launch_receipts (event_id,app_id,device_day,state_version,outcome)
                   VALUES (?,?,?,?,?)""",
                arrayOf(receipt.eventId.storageKey(), receipt.target.id, receipt.date.toEpochDay(), ROW_VERSION,
                    receipt.outcome.name),
            )
        }

        // Android has never shipped a prior limit ledger. Do not derive a legacy pool
        // from statistics, profiles, or default limits.
        override fun readLegacyLaunches(target: LimitTarget, date: LocalDate): LegacyLaunchRead {
            checkScope()
            return LegacyLaunchRead(LedgerRowStatus.MISSING)
        }

        override fun readLegacyCounter(limitId: String, date: LocalDate, counter: LegacyCounter): LegacyCounterRead {
            checkScope()
            return LegacyCounterRead(LedgerRowStatus.MISSING)
        }
    }
}

private const val MAX_ACQUISITION_RETRIES = 5
private const val ROW_VERSION = 1L
private const val BAD_DAY = "typeof(device_day) != 'integer' OR device_day NOT BETWEEN ? AND ?"
private val days = LocalDate.MIN.toEpochDay()..LocalDate.MAX.toEpochDay()
private val nil = UUID(0L, 0L)

private fun Cursor.integer(i: Int): Long? = if (getType(i) == Cursor.FIELD_TYPE_INTEGER) getLong(i) else null
private fun Cursor.text(i: Int): String? = if (getType(i) == Cursor.FIELD_TYPE_STRING) getString(i) else null
private fun Cursor.date(i: Int): LocalDate? = integer(i)?.takeIf { it in days }?.let(LocalDate::ofEpochDay)
private fun Cursor.version(i: Int): LedgerRowStatus {
    val value = integer(i) ?: return LedgerRowStatus.CORRUPT
    return when {
        value == ROW_VERSION -> LedgerRowStatus.VALID
        value > ROW_VERSION -> LedgerRowStatus.UNSUPPORTED_VERSION
        else -> LedgerRowStatus.CORRUPT
    }
}

private fun LedgerRowStatus.ifInvalid() =
    if (this == LedgerRowStatus.UNSUPPORTED_VERSION) this else LedgerRowStatus.CORRUPT

private fun requireApp(target: LimitTarget) = require(target.valid && target.kind == LimitTargetKind.APP)
private fun UUID.storageKey(): ByteArray =
    ByteBuffer.allocate(16).putLong(mostSignificantBits).putLong(leastSignificantBits).array()
