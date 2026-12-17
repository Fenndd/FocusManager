package com.focusmanager.android.profiles.composition

import com.focusmanager.android.sites.SiteRuleMatcher

/** Restriction mode for one profile (PRF-002). */
enum class ProfileMode {
    ALLOWLIST,
    BLOCKLIST,
}

/** Rule inputs contributed by one active profile. Empty categories impose no restriction (PRF-004). */
data class ProfileRules(
    val profileId: String,
    val mode: ProfileMode,
    val applications: List<String> = emptyList(),
    val websites: List<String> = emptyList(),
)

/** Resolved application identities supplied by the platform (APP-005, APP-007). */
data class EssentialExceptions(
    /** Protected System Components are always allowed, even when another profile blocklists them. */
    val protectedSystemComponents: Set<String> = emptySet(),
    /** Enabled ordinary defaults supplement every nonempty application allowlist. */
    val enabledDefaultExceptions: Set<String> = emptySet(),
) {
    companion object {
        val NONE = EssentialExceptions()
    }
}

enum class AppRestrictionKind { BLOCKLIST, OUTSIDE_ALLOWLIST }

/** Result of evaluating one candidate against all active profiles. */
data class ProfileRuleDecision(
    val isAllowed: Boolean,
    val reason: String,
    val appRestriction: AppRestrictionKind? = null,
) {
    companion object {
        fun allow(reason: String = "Allowed by active profiles.") = ProfileRuleDecision(true, reason)
        fun deny(reason: String, appRestriction: AppRestrictionKind? = null) =
            ProfileRuleDecision(false, reason, appRestriction)
    }
}

/**
 * Combines active application and website rules with the PRF-005 semantics.
 *
 * Each category is independent. Nonempty allowlists intersect, nonempty blocklists union, and any
 * block takes precedence. Application identities are compared exactly as Android package names.
 * Website matching delegates to the existing SITE-002 [SiteRuleMatcher].
 */
class ProfileCompositionEvaluator {

    /** Decides whether [packageName] may start. */
    fun evaluateApplicationStart(
        packageName: String,
        activeProfiles: Iterable<ProfileRules>,
        essentials: EssentialExceptions = EssentialExceptions.NONE,
    ): ProfileRuleDecision {
        val profiles = activeProfiles.toList()

        if (packageName in essentials.protectedSystemComponents) {
            return ProfileRuleDecision.allow("Protected system component.")
        }

        for (profile in profiles) {
            if (profile.mode == ProfileMode.BLOCKLIST &&
                profile.applications.isNotEmpty() &&
                packageName in profile.applications
            ) {
                return ProfileRuleDecision.deny(
                    "Application is blocked by profile '${profile.profileId}'.", AppRestrictionKind.BLOCKLIST,
                )
            }
        }

        for (profile in profiles) {
            if (profile.mode == ProfileMode.ALLOWLIST && profile.applications.isNotEmpty()) {
                val permitted = packageName in profile.applications ||
                    packageName in essentials.enabledDefaultExceptions
                if (!permitted) {
                    return ProfileRuleDecision.deny(
                        "Application is not allowed by profile '${profile.profileId}'.", AppRestrictionKind.OUTSIDE_ALLOWLIST,
                    )
                }
            }
        }

        return ProfileRuleDecision.allow()
    }

    /** Decides whether [urlOrHost] may open. */
    fun evaluateSiteOpen(
        urlOrHost: String,
        activeProfiles: Iterable<ProfileRules>,
    ): ProfileRuleDecision {
        val profiles = activeProfiles.toList()

        for (profile in profiles) {
            if (profile.mode == ProfileMode.BLOCKLIST &&
                profile.websites.isNotEmpty() &&
                SiteRuleMatcher.matchesAny(urlOrHost, profile.websites)
            ) {
                return ProfileRuleDecision.deny("Site is blocked by profile '${profile.profileId}'.")
            }
        }

        for (profile in profiles) {
            if (profile.mode == ProfileMode.ALLOWLIST && profile.websites.isNotEmpty() &&
                !SiteRuleMatcher.matchesAny(urlOrHost, profile.websites)
            ) {
                return ProfileRuleDecision.deny("Site is not allowed by profile '${profile.profileId}'.")
            }
        }

        return ProfileRuleDecision.allow()
    }

    /** Whether any active profile restricts websites, in either mode (SITE-006). */
    fun restrictsWebsites(activeProfiles: Iterable<ProfileRules>): Boolean =
        activeProfiles.any { it.websites.isNotEmpty() }
}
