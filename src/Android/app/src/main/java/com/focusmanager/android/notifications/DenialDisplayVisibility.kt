package com.focusmanager.android.notifications

/** One blocking window's main-thread visibility epoch. No token, observation or window is stored. */
internal class DenialDisplayVisibility {
    private var epoch = Any()

    /** The caller supplies live checks for the exact already drawn token. */
    fun capture(checkLiveToken: () -> Boolean): () -> Boolean {
        val captured = epoch
        return { epoch === captured && checkLiveToken() }
    }

    /** Do not restore an old acknowledgement even if this window takes focus again. */
    fun invalidate() { epoch = Any() }
}
