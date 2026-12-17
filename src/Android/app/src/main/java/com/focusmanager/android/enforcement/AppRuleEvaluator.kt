package com.focusmanager.android.enforcement

import com.focusmanager.android.apps.AppListMode
import com.focusmanager.android.apps.AppRules
import com.focusmanager.android.apps.DefaultException
import com.focusmanager.android.apps.ProtectedComponent

/** An immutable snapshot of the active local rules. No path, prefix or label matching. */
internal class AppRuleEvaluator(
    rules: AppRules,
    protectedComponents: List<ProtectedComponent>,
    defaults: List<DefaultException>,
) {
    private val mode = rules.mode
    private val selected = rules.packages.toSet()
    private val exceptions = buildSet {
        protectedComponents.forEach { add(it.packageName) }
        defaults.filter { it.isEnabled }.forEach { add(it.packageName) }
    }
    val hasRestrictions: Boolean get() = selected.isNotEmpty()

    fun denial(packageName: String): DenialReason? = when {
        !hasRestrictions || packageName.isBlank() || packageName in exceptions -> null
        mode == AppListMode.BLOCKLIST && packageName in selected -> DenialReason.BLOCKLIST
        mode == AppListMode.ALLOWLIST && packageName !in selected -> DenialReason.OUTSIDE_ALLOWLIST
        else -> null
    }
}

enum class DenialReason { BLOCKLIST, OUTSIDE_ALLOWLIST }

fun interface BlockedAttemptRecorder {
    fun onBlocked(packageName: String, reason: DenialReason, atEpochMs: Long)
}

interface SessionLifecycleListener {
    fun onEnforcementStarted(sessionStartedAtEpochMs: Long)
    fun onEnforcementStopped()
}
