package com.focusmanager.android.profiles.startup

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Deferred
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.withTimeoutOrNull

/** Recover through the existing route even if opportunistic timer preparation cannot finish. */
internal suspend fun recoverExistingSessions(
    prepareManualTimers: () -> Deferred<Unit>,
    hasActiveSessions: suspend () -> Boolean,
    requestForeground: () -> Unit,
    waitMillis: Long = 400L,
) {
    currentCoroutineContext().ensureActive()
    try {
        // This is process-owned work, not a child of the receiver. The timeout bounds waiting for
        // it, rather than trying to join a potentially blocked provider call after cancellation.
        val preparation = prepareManualTimers()
        try {
            withTimeoutOrNull(waitMillis) { preparation.await() }
        } finally {
            preparation.cancel()
        }
    } catch (_: CancellationException) {
        // A cancelled optional task cannot stop ordinary recovery; caller cancellation must.
        currentCoroutineContext().ensureActive()
    } catch (_: RuntimeException) {
        // Timer storage/clock failure is not authority to discard ordinary active sessions.
    }
    currentCoroutineContext().ensureActive()
    val stillActive = hasActiveSessions()
    currentCoroutineContext().ensureActive()
    if (stillActive) requestForeground()
}
