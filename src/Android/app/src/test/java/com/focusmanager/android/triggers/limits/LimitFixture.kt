package com.focusmanager.android.triggers.limits

import com.focusmanager.android.triggers.core.limits.*
import java.time.LocalDate
import java.util.UUID
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Transactional synthetic store. It outlives engine instances, but is not Android persistence. */
internal class MemoryLimitLedger : LimitLedgerStore {
    private class Rows(
        val usage: MutableMap<LimitTarget, List<UsageSpan>> = mutableMapOf(),
        val usageDamage: MutableMap<Pair<LimitTarget, LocalDate>, LedgerRowStatus> = mutableMapOf(),
        val launches: MutableMap<Pair<LimitTarget, LocalDate>, LaunchRead> = mutableMapOf(),
        val receipts: MutableMap<UUID, ReceiptRead> = mutableMapOf(),
        val legacy: MutableMap<Triple<String, LocalDate, LegacyCounter>, LegacyCounterRead> = mutableMapOf(),
        val attributed: MutableMap<Pair<LimitTarget, LocalDate>, LegacyLaunchRead> = mutableMapOf(),
    ) {
        fun snapshot() = Rows(
            usage.toMutableMap(), usageDamage.toMutableMap(), launches.toMutableMap(),
            receipts.toMutableMap(), legacy.toMutableMap(), attributed.toMutableMap(),
        )
    }

    private val lock = Mutex()
    private var rows = Rows()
    var failNextCommit = false

    override suspend fun <T> transaction(work: (LimitLedgerTransaction) -> T): T = lock.withLock {
        val tentative = rows.snapshot()
        val result = work(Step(tentative))
        if (failNextCommit) {
            failNextCommit = false
            error("Synthetic commit failure")
        }
        rows = tentative
        result
    }

    fun usage(target: LimitTarget, date: LocalDate) = Step(rows).readTargetUsage(target, date)
    fun launches(target: LimitTarget, date: LocalDate) = Step(rows).readLaunches(target, date)
    fun receipt(id: UUID) = Step(rows).readReceipt(id)

    fun damageUsage(target: LimitTarget, date: LocalDate, status: LedgerRowStatus) {
        rows.usageDamage[target to date] = status
    }

    fun repairUsage(target: LimitTarget, date: LocalDate) {
        rows.usageDamage.remove(target to date)
    }

    fun damageLaunches(target: LimitTarget, date: LocalDate, status: LedgerRowStatus) {
        rows.launches[target to date] = launches(target, date).copy(status = status)
    }

    fun damageReceipt(id: UUID) {
        rows.receipts[id] = ReceiptRead(LedgerRowStatus.CORRUPT)
    }

    fun setReceipt(id: UUID, raw: ReceiptRead) { rows.receipts[id] = raw }

    fun repairReceipt(id: UUID) {
        rows.receipts.remove(id)
    }

    fun setLegacy(limit: String, date: LocalDate, counter: LegacyCounter, value: Long) {
        rows.legacy[Triple(limit, date, counter)] = LegacyCounterRead(LedgerRowStatus.VALID, value)
    }

    fun setAttributed(target: LimitTarget, date: LocalDate, value: LegacyLaunchRead) {
        rows.attributed[target to date] = value
    }

    private class Step(private val rows: Rows) : LimitLedgerTransaction {
        override fun readTargetUsage(target: LimitTarget, date: LocalDate): UsageRead {
            rows.usageDamage[target to date]?.let { return UsageRead(it) }
            return readUsage(rows.usage[target].orEmpty().filter { it.date == date })
        }

        override fun readTouches(target: LimitTarget, span: UsageSpan): UsageRead {
            val damage = rows.usageDamage.entries.firstOrNull { it.key.first == target }?.value
            if (damage != null) return UsageRead(damage)
            return readUsage(rows.usage[target].orEmpty().filter {
                it.bootId == span.bootId && it.endMillis >= span.startMillis && it.startMillis <= span.endMillis
            })
        }

        override fun updateUsage(target: LimitTarget, before: List<UsageSpan>, after: List<UsageSpan>) {
            rows.usage[target] = rows.usage[target].orEmpty().filterNot { it in before } + after
        }

        override fun readLaunches(target: LimitTarget, date: LocalDate) =
            rows.launches[target to date] ?: LaunchRead(LedgerRowStatus.MISSING)

        override fun writeLaunches(target: LimitTarget, date: LocalDate, counts: LaunchCounts) {
            rows.launches[target to date] = LaunchRead(LedgerRowStatus.VALID, counts)
        }

        override fun readReceipt(eventId: UUID) =
            rows.receipts[eventId] ?: ReceiptRead(LedgerRowStatus.MISSING)

        override fun writeReceipt(receipt: LaunchReceipt) {
            check(receipt.eventId !in rows.receipts)
            rows.receipts[receipt.eventId] = ReceiptRead(LedgerRowStatus.VALID, receipt)
        }

        override fun readLegacyLaunches(target: LimitTarget, date: LocalDate) =
            rows.attributed[target to date] ?: LegacyLaunchRead(LedgerRowStatus.MISSING)

        override fun readLegacyCounter(limitId: String, date: LocalDate, counter: LegacyCounter) =
            rows.legacy[Triple(limitId, date, counter)] ?: LegacyCounterRead(LedgerRowStatus.MISSING)

        private fun readUsage(spans: List<UsageSpan>) =
            UsageRead(if (spans.isEmpty()) LedgerRowStatus.MISSING else LedgerRowStatus.VALID, spans)
    }
}

internal class UsageQueue : UsageEventPort {
    private val queue = mutableListOf<UsageInterval>()
    fun add(interval: UsageInterval) { queue += interval }
    override suspend fun drain(): List<UsageInterval> = queue.toList().also { queue.clear() }
}

internal class LaunchQueue : LaunchEventPort {
    private val queue = mutableListOf<LaunchEvent>()
    fun add(event: LaunchEvent) { queue += event }
    override suspend fun drain(): List<LaunchEvent> = queue.toList().also { queue.clear() }
}
