package com.focusmanager.android.triggers.core.limits

import com.focusmanager.android.triggers.core.ProtectedClock
import java.time.LocalDate
import java.time.ZoneId
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Captures device-local foreground usage even without any matching limit. */
class TimeBudgetEngine(
    private val clock: ProtectedClock,
    private val zone: () -> ZoneId,
    private val events: UsageEventPort,
    private val store: LimitLedgerStore,
    supportedKinds: Set<LimitTargetKind>,
) {
    private val supported = supportedKinds.toSet()
    private val gate = Mutex()
    private val pending = mutableListOf<Observation>()

    @Volatile
    private var cached = emptyMap<String, TimeBudgetStatus>()

    fun status(id: String): TimeBudgetStatus? = cached[id]

    /** Retire a policy view, never erase the target's retained history. */
    suspend fun removeLimit(id: String) {
        require(id.isNotEmpty())
        gate.withLock { cached = cached - id }
    }

    suspend fun tick(input: List<TimeBudgetLimit>): List<TimeBudgetStatus> {
        val limits = input.map { it.copy(members = it.members.distinct()) }
        require(limits.distinctBy(TimeBudgetLimit::id).size == limits.size)
        for (limit in limits) {
            require(limit.id.isNotEmpty() && limit.profileId.isNotEmpty() && limit.allowanceMillis > 0)
            require(limit.members.isNotEmpty() && limit.members.all(LimitTarget::valid))
            require(limit.kind == LimitTargetKind.GROUP || limit.members.singleOrNull()?.kind == limit.kind)
        }

        return gate.withLock {
            for (event in events.drain()) {
                pending += UsageCoverage.attribute(event).map { Observation(event.target, it) }
            }
            val today = clock.read().deviceDate(zone())
            val (retained, statuses) = store.transaction { tx ->
                val retained = mutableListOf<Observation>()
                for (item in pending) {
                    val old = tx.readTouches(item.target, item.span)
                    if (!old.status.readable) {
                        retained += item
                    } else {
                        val merged = UsageCoverage.add(item.span, old.spans)
                        if (merged !== old.spans) tx.updateUsage(item.target, old.spans, merged)
                    }
                }
                retained to limits.map { evaluate(tx, it, today, retained) }
            }

            // A commit failure must never discard a drained observation or update the policy cache.
            pending.clear()
            pending += retained
            cached = statuses.associateBy(TimeBudgetStatus::limitId)
            statuses
        }
    }

    private fun evaluate(
        tx: LimitLedgerTransaction,
        limit: TimeBudgetLimit,
        today: LocalDate?,
        retained: List<Observation>,
    ): TimeBudgetStatus {
        fun result(state: TimeBudgetState, consumed: Long = 0) =
            TimeBudgetStatus(limit.id, limit.profileId, state, today, consumed, limit.allowanceMillis, limit.members)

        if (limit.kind !in supported || limit.members.any { it.kind !in supported }) return result(TimeBudgetState.UNSUPPORTED)
        if (today == null) return result(TimeBudgetState.UNAVAILABLE)

        val spans = mutableListOf<UsageSpan>()
        for (member in limit.members) {
            val row = tx.readTargetUsage(member, today)
            if (!row.status.readable) return result(TimeBudgetState.UNAVAILABLE)
            spans += row.spans
        }
        val consumed = UsageCoverage.total(spans)
        if (consumed >= limit.allowanceMillis) return result(TimeBudgetState.EXHAUSTED, consumed)

        // A retained observation may touch unreadable history from another date. It cannot
        // reduce already verified coverage, but below the threshold it still prevents a trusted allowance.
        if (retained.any { it.span.date == today && it.target in limit.members }) {
            return result(TimeBudgetState.UNAVAILABLE)
        }

        // A legacy pool did not identify individual targets. Neither attribute it nor treat it as zero.
        val legacy = tx.readLegacyCounter(limit.id, today, LegacyCounter.USAGE)
        val state = if (!legacy.status.readable || legacy.value != 0L) TimeBudgetState.UNAVAILABLE else TimeBudgetState.RUNNING
        return result(state, consumed)
    }

    private data class Observation(val target: LimitTarget, val span: UsageSpan)
}
