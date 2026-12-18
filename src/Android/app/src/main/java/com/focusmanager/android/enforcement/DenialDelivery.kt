package com.focusmanager.android.enforcement

internal data class DenialTicket(val token: String, val packageName: String, val reason: DenialReason)

/** Main-thread state for one enforcement loop. No repeat launch on an unchanged observation. */
internal class DenialDelivery(
    private val now: () -> Long,
    private val token: () -> String,
) {
    var foreground: String? = null
        private set
    var request: DenialTicket? = null
        private set
    var confirmed = false
        private set
    private var attempted = false
    private var lastLaunch: Long? = null
    private var deadline = 0L

    fun observe(name: String?): Boolean {
        if (name == foreground) return false
        reset()
        foreground = name
        return true
    }

    fun canPrepare(): Boolean = foreground != null && !attempted
    fun waitBeforeLaunch(): Long = lastLaunch?.let { (COOLDOWN_MS - (now() - it)).coerceAtLeast(0L) } ?: 0L
    fun canAttempt(): Boolean = canPrepare() && waitBeforeLaunch() == 0L

    fun launch(reason: DenialReason): DenialTicket? {
        if (!canAttempt()) return null
        val time = now()
        attempted = true
        lastLaunch = time
        deadline = time + ACK_TIMEOUT_MS
        return DenialTicket(token(), checkNotNull(foreground), reason).also { request = it }
    }

    /** Recheck this draw's visibility after any async session lookup, before consuming the ticket. */
    fun acknowledge(token: String, stillVisible: () -> Boolean): DenialTicket? {
        val current = request ?: return null
        if (current.token != token || confirmed || now() >= deadline || !stillVisible()) return null
        confirmed = true
        return current
    }

    fun expire(): Boolean {
        if (request == null || confirmed || now() < deadline) return false
        invalidate()
        return true
    }

    /** The same observation may not retry after a silent denial or an indeterminate role query. */
    fun invalidate() {
        request = null
        confirmed = false
        attempted = true
    }

    fun reset() {
        request = null
        confirmed = false
        attempted = false
        foreground = null
        // Keep the rate limit across observations, source changes and the Home escape.
    }

    companion object {
        const val ACK_TIMEOUT_MS = 1_500L
        const val COOLDOWN_MS = 500L
    }
}
