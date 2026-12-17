package com.focusmanager.android.enforcement

internal enum class Detection {
    EMPTY, MISSING_USAGE, MISSING_OVERLAY, USAGE, ACCESSIBILITY, ACCESSIBILITY_SWITCHES_ONLY, AWAITING_DISPLAY, UNAVAILABLE;

    companion object {
        fun choose(
            hasRules: Boolean,
            accessibility: Boolean,
            usageAccess: Boolean,
            api: Int,
            canDraw: Boolean,
        ): Detection = when {
            !hasRules -> EMPTY
            accessibility && !usageAccess -> ACCESSIBILITY_SWITCHES_ONLY
            accessibility -> ACCESSIBILITY
            !usageAccess -> MISSING_USAGE
            api >= 29 && !canDraw -> MISSING_OVERLAY
            else -> USAGE
        }
    }
}

/**
 * Fold UsageEvents in chronological order. Ignore a late pause of the previous activity after
 * a different package has resumed; never replay an app already left as a blocking attempt.
 */
internal class ForegroundApp {
    var current: String? = null
        private set

    fun resume(name: String) {
        current = name.takeIf { it.isNotBlank() }
    }

    fun pause(name: String) {
        if (current == name) clear()
    }

    fun clear() {
        current = null
    }
}
