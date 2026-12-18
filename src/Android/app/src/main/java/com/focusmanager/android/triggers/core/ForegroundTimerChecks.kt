package com.focusmanager.android.triggers.core

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.retryWhen
import kotlinx.coroutines.flow.asStateFlow

/** In-process worker evidence only. None of these states certifies a particular timer or OS wake. */
internal enum class TimerWorkerState { UNKNOWN, STARTING, RUNNING, UNAVAILABLE, STOPPED }

internal class TimerWorkerMailbox {
    // Opaque object identity is never recycled or persisted, even if Android reuses a startId.
    class Lease internal constructor()

    private val current = MutableStateFlow(TimerWorkerState.UNKNOWN)
    val state = current.asStateFlow()
    private var owner: Lease? = null

    @Synchronized fun enter(): Lease = Lease().also {
        owner = it
        current.value = TimerWorkerState.STARTING
    }

    @Synchronized fun healthy(lease: Lease) {
        if (owner === lease) current.value = TimerWorkerState.RUNNING
    }

    @Synchronized fun unavailable(lease: Lease) {
        if (owner === lease) current.value = TimerWorkerState.UNAVAILABLE
    }

    @Synchronized fun stop(lease: Lease) {
        if (owner === lease) {
            owner = null
            current.value = TimerWorkerState.STOPPED
        }
    }
}

/** Advisory elapsed time until another check, never evidence that an expiry occurred. */
internal data class TimerWakeHint(
    val runningRemainingMillis: Long?,
    val deferredExpiry: Boolean,
    val alarmCandidate: ManualTimerAlarmCandidate? = null,
    val alarmEvidenceUnavailable: Boolean = false,
)

internal const val TIMER_FAULT_RETRY_MILLIS = 5_000L
private const val TIMER_RECHECK_CAP_MILLIS = 15_000L

/**
 * No platform wake. The service owns this coroutine; a delay is only an opportunity
 * to sample the real elapsed clock again while the process can run.
 */
internal suspend fun runForegroundTimerChecks(
    reconcile: suspend () -> TimerWakeHint,
    onFailure: (RuntimeException) -> Unit,
    wait: suspend (Long) -> Unit = { delay(it) },
) {
    var reportedFailure = false
    while (true) {
        currentCoroutineContext().ensureActive()
        val waitMillis = try {
            val hint = reconcile()
            reportedFailure = false
            val runningDelay = hint.runningRemainingMillis?.coerceIn(1, TIMER_RECHECK_CAP_MILLIS)
            if (hint.deferredExpiry) minOf(runningDelay ?: TIMER_FAULT_RETRY_MILLIS, TIMER_FAULT_RETRY_MILLIS)
            else runningDelay
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (fault: RuntimeException) {
            // Unlike an expected detach, an actual fault is reported and retried.
            if (!reportedFailure) {
                reportedFailure = true
                onFailure(fault)
            }
            TIMER_FAULT_RETRY_MILLIS
        }
        if (waitMillis == null) return
        wait(waitMillis)
    }
}

/** Cancel/join the previous check before publishing the next query result or fault. */
internal suspend fun <K> observeForegroundTimerChecks(
    ownerKeys: Flow<List<K>>,
    reconcile: suspend () -> TimerWakeHint,
    onHealthy: () -> Unit,
    onUnavailable: () -> Unit,
    onFailure: (RuntimeException) -> Unit,
    waitForQueryRetry: suspend () -> Unit = { delay(TIMER_FAULT_RETRY_MILLIS) },
) {
    var reportedFault = false
    fun failed(failure: RuntimeException) {
        onUnavailable()
        if (!reportedFault) {
            reportedFault = true
            onFailure(failure)
        }
    }
    ownerKeys
        .distinctUntilChanged()
        .map<List<K>, RuntimeException?> { null }
        .retryWhen { failure, _ ->
            if (failure !is RuntimeException || failure is CancellationException) return@retryWhen false
            // Route query faults through collectLatest: cancel the previous scan before it
            // can overwrite UNAVAILABLE with an obsolete healthy callback.
            emit(failure)
            waitForQueryRetry()
            true
        }
        .collectLatest { queryFault ->
            if (queryFault != null) {
                failed(queryFault)
            } else {
                // An empty selection gets one read-only no-owner scan (no clock). Healthy
                // means the worker completed a scan, not that any specific timer is armed.
                runForegroundTimerChecks(
                    reconcile = {
                        reconcile().also {
                            reportedFault = false
                            onHealthy()
                        }
                    },
                    onFailure = ::failed,
                )
            }
        }
}
