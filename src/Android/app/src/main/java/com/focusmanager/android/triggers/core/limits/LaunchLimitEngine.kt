package com.focusmanager.android.triggers.core.limits

import com.focusmanager.android.triggers.core.ProtectedClock
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Counts deliberate application opens per target and capture date, independent of policy membership. */
class LaunchLimitEngine(
    private val clock: ProtectedClock,
    private val zone: () -> ZoneId,
    private val events: LaunchEventPort,
    private val store: LimitLedgerStore,
) {
    private val gate = Mutex()
    private val pending = mutableListOf<LaunchEvent>()

    @Volatile
    private var cached = emptyMap<String, LaunchLimitStatus>()

    fun status(id: String): LaunchLimitStatus? = cached[id]

    suspend fun removeLimit(id: String) {
        require(id.isNotEmpty())
        gate.withLock { cached = cached - id }
    }

    suspend fun tick(input: List<LaunchLimit>): LaunchTickResult {
        val limits = input.toList()
        require(limits.distinctBy(LaunchLimit::id).size == limits.size)
        for (limit in limits) {
            require(limit.id.isNotEmpty() && limit.profileId.isNotEmpty())
            require(limit.target.valid && limit.maxLaunchesPerDay > 0)
        }
        val policies = limits.groupBy(LaunchLimit::targetId).mapValues { (_, rules) ->
            rules.sortedWith(compareBy(LaunchLimit::maxLaunchesPerDay, LaunchLimit::id))
        }

        return gate.withLock {
            pending += events.drain()
            val today = clock.read().deviceDate(zone())
            val (retained, result) = store.transaction { tx ->
                val waiting = mutableListOf<LaunchEvent>()
                val stalled = mutableSetOf<Pair<LimitTarget, LocalDate>>()
                val decisions = pending.map { event ->
                    process(tx, event, policies[event.targetId].orEmpty(), waiting, stalled)
                }
                val statuses = limits.map { limit ->
                    evaluate(tx, limit, today, policies[limit.targetId].orEmpty(), stalled)
                }
                waiting to LaunchTickResult(decisions, statuses)
            }
            pending.clear()
            pending += retained
            cached = result.statuses.associateBy(LaunchLimitStatus::limitId)
            result
        }
    }

    private fun process(
        tx: LimitLedgerTransaction,
        event: LaunchEvent,
        policies: List<LaunchLimit>,
        waiting: MutableList<LaunchEvent>,
        stalled: MutableSet<Pair<LimitTarget, LocalDate>>,
    ): LaunchEventResult {
        val controlling = policies.firstOrNull()
        fun result(outcome: LaunchOutcome, redelivery: Boolean = false) =
            LaunchEventResult(event, controlling?.id, outcome, redelivery)

        if (event.kind != LaunchEventKind.DELIBERATE_OPEN) return result(LaunchOutcome.IGNORED)
        val date = event.date
        if (!event.target.valid || event.eventId == INVALID_UUID || date == null || event.at.wallClock == null) {
            return result(LaunchOutcome.UNAVAILABLE)
        }

        val receipt = tx.readReceipt(event.eventId)
        val recorded = receipt.receipt
        if (receipt.status == LedgerRowStatus.VALID && recorded != null && recorded.eventId == event.eventId) {
            val matches = recorded.target == event.target && recorded.date == date
            return result(if (matches) recorded.outcome else LaunchOutcome.UNAVAILABLE, redelivery = matches)
        }
        // Only an unambiguous miss permits creating a new identity. An inconsistent
        // adapter result cannot grant a fresh admission or replay another attempt's outcome.
        val freshReceipt = receipt.status == LedgerRowStatus.MISSING && recorded == null

        val key = event.target to date
        val current = tx.readLaunches(event.target, date)
        val exactReached = controlling != null && current.status.readable &&
            current.counts.launches >= controlling.maxLaunchesPerDay
        val deniedWithoutLegacy = event.targetAlreadyBlocked || exactReached
        val legacy = if (controlling == null || deniedWithoutLegacy) LegacyLaunchRead(LedgerRowStatus.MISSING)
        else legacy(tx, event.target, date, policies)
        val knownDenied = deniedWithoutLegacy || (controlling != null && current.status.readable &&
            legacy.status.readable &&
            saturatingAdd(current.counts.launches, legacy.counts.launches) >= controlling.maxLaunchesPerDay)

        // Preserve FIFO for admissions. A proven denial never spends an admission and can bypass a stall.
        if (!freshReceipt || !current.status.readable || !legacy.status.readable ||
            (!knownDenied && key in stalled)
        ) {
            waiting += event
            stalled += key
            return result(LaunchOutcome.UNAVAILABLE)
        }

        val outcome = if (knownDenied) LaunchOutcome.DENIED else LaunchOutcome.COUNTED
        val counts = current.counts
        val updated = if (knownDenied) counts.copy(denied = saturatingAdd(counts.denied, 1))
        else counts.copy(launches = saturatingAdd(counts.launches, 1))
        tx.writeLaunches(event.target, date, updated)
        tx.writeReceipt(LaunchReceipt(event.eventId, event.target, date, outcome))
        return result(outcome)
    }

    private fun evaluate(
        tx: LimitLedgerTransaction,
        limit: LaunchLimit,
        today: LocalDate?,
        policies: List<LaunchLimit>,
        stalled: Set<Pair<LimitTarget, LocalDate>>,
    ): LaunchLimitStatus {
        fun status(state: LaunchLimitState, launches: Long = 0, denied: Long = 0) = LaunchLimitStatus(
            limit.id, limit.profileId, state, today,
            launches.coerceAtMost(Int.MAX_VALUE.toLong()).toInt(),
            denied.coerceAtMost(Int.MAX_VALUE.toLong()).toInt(),
            limit.maxLaunchesPerDay, limit.target,
        )
        if (today == null) return status(LaunchLimitState.UNAVAILABLE)
        val current = tx.readLaunches(limit.target, today)
        if (!current.status.readable) return status(LaunchLimitState.UNAVAILABLE)

        val legacy = legacy(tx, limit.target, today, policies)
        val legacyKnown = legacy.status.readable
        val launches = saturatingAdd(current.counts.launches, if (legacyKnown) legacy.counts.launches else 0)
        val denied = saturatingAdd(current.counts.denied, if (legacyKnown) legacy.counts.denied else 0)
        val state = when {
            launches >= limit.maxLaunchesPerDay -> LaunchLimitState.REACHED
            !legacyKnown || (limit.target to today) in stalled -> LaunchLimitState.UNAVAILABLE
            else -> LaunchLimitState.OPEN
        }
        return status(state, launches, denied)
    }

    private fun legacy(
        tx: LimitLedgerTransaction,
        target: LimitTarget,
        date: LocalDate,
        policies: List<LaunchLimit>,
    ): LegacyLaunchRead {
        val attributed = tx.readLegacyLaunches(target, date)
        if (!attributed.status.readable) return attributed
        for (limit in policies.filterNot { it.id in attributed.attributedLimitIds }) {
            val launches = tx.readLegacyCounter(limit.id, date, LegacyCounter.LAUNCHES)
            val denied = tx.readLegacyCounter(limit.id, date, LegacyCounter.DENIED)
            if (!launches.status.readable || !denied.status.readable || launches.value != 0L || denied.value != 0L) {
                return attributed.copy(status = LedgerRowStatus.CORRUPT)
            }
        }
        return attributed
    }

    private companion object { val INVALID_UUID = UUID(0L, 0L) }
}
