package com.focusmanager.android.enforcement

import com.focusmanager.android.profiles.composition.AppRestrictionKind
import com.focusmanager.android.profiles.composition.EssentialExceptions
import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.profiles.data.ActiveProfileSet

/** Immutable view of one Room session-set generation; a switch/recovery creates a new view. */
internal class ComposedProfileEnforcement(
    private val set: ActiveProfileSet,
    private val enabledDefaults: Set<String>,
) {
    private val evaluator = ProfileCompositionEvaluator()

    val restrictsApplications: Boolean get() = set.rules.any { it.applications.isNotEmpty() }
    val restrictsWebsites: Boolean get() = evaluator.restrictsWebsites(set.rules)

    /** Run against an observed package; do not infer foreground or replay unobserved app launches. */
    fun denial(observedPackage: String?, protectedPackages: Set<String> = emptySet()): DenialReason? {
        val pkg = observedPackage?.takeIf(String::isNotBlank) ?: return null
        return classify(pkg, set.rules, protectedPackages)
    }

    /** A recorded denial is attributed only to independently applicable ordinary rules. */
    fun ordinaryDenialForRecordedPackage(packageName: String): DenialReason? {
        val ordinaryIds = set.sessions.mapTo(hashSetOf()) { it.profileId }
        return classify(packageName, set.rules.filter { it.profileId in ordinaryIds }, emptySet())
    }

    private fun classify(
        pkg: String,
        rules: List<ProfileRules>,
        protectedPackages: Set<String>,
    ): DenialReason? {
        val decision = evaluator.evaluateApplicationStart(pkg, rules, EssentialExceptions(protectedPackages, enabledDefaults))
        return when (decision.appRestriction) {
            AppRestrictionKind.BLOCKLIST -> DenialReason.BLOCKLIST
            AppRestrictionKind.OUTSIDE_ALLOWLIST -> DenialReason.OUTSIDE_ALLOWLIST
            null -> null
        }
    }
}

/** UsageStats captures an already-running app at activation, if the selected source permits it. */
internal fun shouldReadUsage(source: Detection, enteringSource: Boolean): Boolean =
    source == Detection.USAGE || source == Detection.ACCESSIBILITY && enteringSource
