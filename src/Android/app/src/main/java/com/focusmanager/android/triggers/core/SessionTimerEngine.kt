package com.focusmanager.android.triggers.core

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import java.util.UUID
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** TRG-001 protected elapsed timer: all clock evidence, persistence and delivery are injected. */
class SessionTimerEngine(
    private val clock: ProtectedClock,
    private val store: SessionTimerStore,
    private val listener: TimerExpiryListener,
    private val newGeneration: () -> UUID = UUID::randomUUID,
) {
    private val gate = Mutex()
    private val ownCheckpoints = mutableMapOf<TimerIdentity, ProtectedTimeReading>()
    private val reporting = mutableSetOf<TimerIdentity>()

    suspend fun start(timerId: String, durationMillis: Long, protection: ProfileProtectionLevel): TimerResult {
        require(timerId.isNotEmpty())
        return gate.withLock {
            if (store.load(timerId) != null) return@withLock TimerResult.ALREADY_EXISTS
            if (durationMillis !in MINIMUM_MILLIS..MAXIMUM_MILLIS) return@withLock TimerResult.INVALID_DURATION

            val started = save(
                TimerState(
                    TimerIdentity(timerId, newGeneration()),
                    protection,
                    TimerPhase.RUNNING,
                    durationMillis,
                    consumedMillis = 0,
                    checkpoint = clock.read(),
                ),
            )
            if (started) TimerResult.STARTED else TimerResult.UNAVAILABLE
        }
    }

    /** Sample an already inspected checkpoint with this engine's own continuity evidence.
     * The caller must bracket this read with authoritative, equal owner/checkpoint observations.
     */
    internal suspend fun sampleCheckpointStatus(state: TimerState): TimerStatus = gate.withLock {
        reconcile(state, clock.read()).status()
    }

    /** Computes status without changing the store or performing delivery. */
    suspend fun status(timerId: String): TimerStatus {
        require(timerId.isNotEmpty())
        return gate.withLock {
            when (val row = store.load(timerId)) {
                null -> TimerStatus(TimerStatusKind.NOT_FOUND)
                is TimerRecord.Valid -> reconcile(row.state, clock.read()).status()
                TimerRecord.Corrupt, TimerRecord.UnsupportedVersion -> TimerStatus(TimerStatusKind.UNAVAILABLE)
            }
        }
    }

    /**
     * Save expiry before delivering it, then mark it reported. Delivery can re-enter the engine;
     * never call it with the gate held. A failure or crash before acknowledgement allows retry.
     */
    suspend fun tick() {
        tickWithWakeHint()
    }

    /** Timing hint for a live process: neither this value nor its delivery authorizes expiry. */
    internal suspend fun tickWithWakeHint(): TimerWakeHint {
        val pending = mutableListOf<TimerIdentity>()
        var runningRemaining: Long? = null
        var alarmCandidate: ManualTimerAlarmCandidate? = null
        var alarmEvidenceUnavailable = false
        var deferredExpiry = false
        try {
            gate.withLock {
                val rows = store.loadAll()
                val eligible = rows.filterIsInstance<TimerRecord.Valid>()
                alarmEvidenceUnavailable = rows.size != eligible.size
                ownCheckpoints.keys.retainAll(eligible.mapTo(hashSetOf()) { it.state.identity })
                if (eligible.isEmpty()) return@withLock
                val now = clock.read()
                for (record in eligible) {
                    // A synchronous clock provider can return after startup recovery timed out.
                    currentCoroutineContext().ensureActive()
                    val state = reconcile(record.state, now)
                    if (!save(state)) {
                        alarmEvidenceUnavailable = true
                        continue
                    }
                    if (state.phase == TimerPhase.RUNNING) {
                        runningRemaining = minOf(runningRemaining ?: Long.MAX_VALUE, state.remainingMillis)
                        if (state.protection == ProfileProtectionLevel.NORMAL) {
                            val candidate = state.alarmCandidate()
                            val previous = alarmCandidate
                            if (candidate == null) alarmEvidenceUnavailable = true
                            else if (previous == null || candidate.elapsedDeadlineMillis < previous.elapsedDeadlineMillis) {
                                alarmCandidate = candidate
                            }
                        }
                    }
                    if (state.phase == TimerPhase.EXPIRED && !state.expiryReported && reporting.add(state.identity)) {
                        pending += state.identity
                    }
                }
            }

            for (identity in pending) {
                // A preceding callback may already have removed this timer.
                if (!gate.withLock { unreportedExpiry(identity) != null }) continue
                currentCoroutineContext().ensureActive()
                try {
                    listener.onExpired(identity)
                } catch (_: TimerExpiryDeferred) {
                    // An explicit refusal isn't delivery. Leave it unacknowledged without
                    // starving other expired timers in the same scan.
                    deferredExpiry = true
                    continue
                }
                gate.withLock {
                    // Do not resurrect a removed timer or mark its replacement as reported.
                    unreportedExpiry(identity)?.let { save(it.copy(expiryReported = true)) }
                }
            }
        } finally {
            if (pending.isNotEmpty()) {
                withContext(NonCancellable) { gate.withLock { reporting.removeAll(pending.toSet()) } }
            }
        }
        return TimerWakeHint(runningRemaining, deferredExpiry, alarmCandidate, alarmEvidenceUnavailable)
    }

    /** The bound store revalidates the live owner and generation in its own read transaction. */
    internal suspend fun stillHasAlarmCandidate(candidate: ManualTimerAlarmCandidate): Boolean = gate.withLock {
        val checkpoint = store.load(candidate.state.identity.timerId) as? TimerRecord.Valid
        checkpoint?.state == candidate.state
    }

    /**
     * A command for an already active standalone Normal owner. [compareAndSave] must atomically
     * revalidate the exact owner and full checkpoint captured by [readOwned] before writing.
     * Unavailable is not an invitation to replay: generation identifies the timer, not the command.
     */
    internal suspend fun <T : Any> extendRunningNormal(
        expected: TimerIdentity,
        millis: Long,
        readOwned: suspend () -> T?,
        checkpointOf: (T) -> TimerState,
        compareAndSave: suspend (T, TimerState) -> Boolean,
    ): TimerResult = gate.withLock {
        val snapshot = readOwned() ?: return@withLock TimerResult.UNAVAILABLE
        val state = checkpointOf(snapshot)
        if (state.identity != expected) return@withLock TimerResult.NOT_FOUND
        if (state.protection != ProfileProtectionLevel.NORMAL) return@withLock TimerResult.UNAVAILABLE
        if (state.phase == TimerPhase.EXPIRED) return@withLock TimerResult.EXPIRED
        if (state.phase != TimerPhase.RUNNING) return@withLock TimerResult.NOT_RUNNING
        if (state.elapsedUnverified) return@withLock TimerResult.UNAVAILABLE

        val now = clock.read()
        val previous = state.checkpoint.monotonicMillis
        val next = now.monotonicMillis
        // This fresh sample is the command's timing decision under the engine gate. The original
        // checkpoint and owner then have to survive CAS. Never lengthen an ambiguous timer.
        if (state.checkpoint.bootId == null || state.checkpoint.bootId != now.bootId ||
            previous == null || next == null || previous < 0 || next < previous
        ) return@withLock TimerResult.UNAVAILABLE
        val elapsed = next - previous
        if (elapsed >= state.remainingMillis) return@withLock TimerResult.EXPIRED
        if (millis <= 0 || millis > MAXIMUM_MILLIS - state.durationMillis) {
            return@withLock TimerResult.INVALID_DURATION
        }

        val updated = state.copy(
            durationMillis = state.durationMillis + millis,
            consumedMillis = state.consumedMillis + elapsed,
            checkpoint = now,
        )
        currentCoroutineContext().ensureActive()
        if (!compareAndSave(snapshot, updated)) return@withLock TimerResult.UNAVAILABLE
        ownCheckpoints[state.identity] = now
        TimerResult.EXTENDED
    }

    suspend fun extend(timerId: String, millis: Long, confirmed: Boolean): TimerResult = change(timerId) { state ->
        when {
            millis <= 0 || millis > MAXIMUM_MILLIS - state.durationMillis -> TimerResult.INVALID_DURATION to state
            state.protection != ProfileProtectionLevel.NORMAL && !confirmed -> TimerResult.CONFIRMATION_REQUIRED to state
            else -> TimerResult.EXTENDED to state.copy(durationMillis = state.durationMillis + millis)
        }
    }

    suspend fun shorten(timerId: String, millis: Long, earlyExitCheckPassed: Boolean): TimerResult =
        change(timerId) { state ->
            val denied = denyEarlyExit(state, earlyExitCheckPassed)
            when {
                denied != null -> denied to state
                millis <= 0 || millis > state.remainingMillis - MINIMUM_MILLIS -> TimerResult.INVALID_DURATION to state
                else -> TimerResult.SHORTENED to state.copy(durationMillis = state.durationMillis - millis)
            }
        }

    suspend fun pause(timerId: String, earlyExitCheckPassed: Boolean): TimerResult = change(timerId) { state ->
        val denied = denyEarlyExit(state, earlyExitCheckPassed)
        when {
            denied != null -> denied to state
            state.phase != TimerPhase.RUNNING -> TimerResult.NOT_RUNNING to state
            else -> TimerResult.PAUSED to state.copy(phase = TimerPhase.PAUSED)
        }
    }

    suspend fun resume(timerId: String): TimerResult = change(timerId) { state ->
        if (state.phase != TimerPhase.PAUSED) {
            TimerResult.NOT_PAUSED to state
        } else {
            TimerResult.RESUMED to state.copy(phase = TimerPhase.RUNNING)
        }
    }

    /** For use after the owning session ends, even if no supported timer row can be read. */
    suspend fun remove(timerId: String): TimerResult {
        require(timerId.isNotEmpty())
        return gate.withLock {
            ownCheckpoints.keys.removeAll { it.timerId == timerId }
            if (store.delete(timerId)) TimerResult.REMOVED else TimerResult.NOT_FOUND
        }
    }

    private suspend fun change(
        timerId: String,
        action: (TimerState) -> Pair<TimerResult, TimerState>,
    ): TimerResult {
        require(timerId.isNotEmpty())
        return gate.withLock {
            val record = store.load(timerId) ?: return@withLock TimerResult.NOT_FOUND
            if (record !is TimerRecord.Valid) return@withLock TimerResult.UNAVAILABLE

            val current = reconcile(record.state, clock.read())
            if (current.phase == TimerPhase.EXPIRED) {
                return@withLock if (save(current)) TimerResult.EXPIRED else TimerResult.NOT_FOUND
            }
            val (result, changed) = action(current)
            if (save(changed)) result else TimerResult.NOT_FOUND
        }
    }

    private fun denyEarlyExit(state: TimerState, passed: Boolean): TimerResult? = when (state.protection) {
        ProfileProtectionLevel.STRICT -> TimerResult.NOT_ALLOWED_AT_STRICT
        ProfileProtectionLevel.NORMAL -> null
        else -> if (passed) null else TimerResult.EARLY_EXIT_CHECK_REQUIRED
    }

    private suspend fun unreportedExpiry(identity: TimerIdentity): TimerState? =
        (store.load(identity.timerId) as? TimerRecord.Valid)?.state?.takeIf {
            it.identity == identity && it.phase == TimerPhase.EXPIRED && !it.expiryReported
        }

    private suspend fun save(state: TimerState): Boolean {
        try {
            store.save(state)
        } catch (_: TimerCheckpointDetached) {
            ownCheckpoints.remove(state.identity)
            return false
        }
        if (state.checkpoint.monotonicMillis == null) {
            ownCheckpoints.remove(state.identity)
        } else {
            ownCheckpoints[state.identity] = state.checkpoint
        }
        return true
    }

    private fun reconcile(state: TimerState, now: ProtectedTimeReading): TimerState {
        if (state.phase != TimerPhase.RUNNING) return state.copy(checkpoint = now)

        val delta = timedSessionCredit(state.checkpoint, now, ownCheckpoints[state.identity] == state.checkpoint)
        val expired = delta.millis >= state.remainingMillis
        return state.copy(
            phase = if (expired) TimerPhase.EXPIRED else TimerPhase.RUNNING,
            consumedMillis = if (expired) state.durationMillis else state.consumedMillis + delta.millis,
            checkpoint = now,
            elapsedUnverified = state.elapsedUnverified || delta.unverified,
        )
    }

    private fun TimerState.status(): TimerStatus {
        val kind = when (phase) {
            TimerPhase.RUNNING -> TimerStatusKind.RUNNING
            TimerPhase.PAUSED -> TimerStatusKind.PAUSED
            TimerPhase.EXPIRED -> TimerStatusKind.EXPIRED
        }
        return TimerStatus(kind, remainingMillis, elapsedUnverified, expiryReported)
    }

    companion object {
        const val MINIMUM_MILLIS: Long = 60_000
        const val MAXIMUM_MILLIS: Long = 7L * 24 * 60 * 60 * 1_000
    }
}
