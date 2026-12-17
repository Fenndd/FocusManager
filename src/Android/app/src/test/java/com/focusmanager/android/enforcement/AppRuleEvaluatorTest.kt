package com.focusmanager.android.enforcement

import com.focusmanager.android.apps.AppListMode
import com.focusmanager.android.apps.AppRules
import com.focusmanager.android.apps.DefaultException
import com.focusmanager.android.apps.DefaultFunction
import com.focusmanager.android.apps.ProtectedComponent
import com.focusmanager.android.apps.ProtectedReason
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Test

class AppRuleEvaluatorTest {
    private fun rules(mode: AppListMode, vararg packages: String) = AppRuleEvaluator(
        AppRules(mode, packages.toList(), isReadOnly = true),
        listOf(ProtectedComponent("org.phone", setOf(ProtectedReason.DIALER))),
        listOf(
            DefaultException(DefaultFunction.CLOCK, "org.clock", isRemoved = false),
            DefaultException(DefaultFunction.CALCULATOR, "org.calc", isRemoved = true),
        ),
    )

    @Test
    fun allowlistUsesExactPackageNamesOnly() {
        val rules = rules(AppListMode.ALLOWLIST, "org.chat")
        assertNull(rules.denial("org.chat"))
        for (unrelated in listOf("org.chat.plus", "chat", "ORG.CHAT", "alt.chat")) {
            assertEquals(DenialReason.OUTSIDE_ALLOWLIST, rules.denial(unrelated))
        }
        assertNull(rules.denial("org.phone"))
        assertNull(rules.denial("org.clock"))
        assertEquals(DenialReason.OUTSIDE_ALLOWLIST, rules.denial("org.calc"))
    }

    @Test
    fun blocklistNeverOverridesEssentialsOrEnabledDefaults() {
        val rules = rules(AppListMode.BLOCKLIST, "org.chat", "org.phone", "org.clock", "org.calc")
        assertEquals(DenialReason.BLOCKLIST, rules.denial("org.chat"))
        assertNull(rules.denial("org.chat.plus"))
        assertNull(rules.denial("org.phone"))
        assertNull(rules.denial("org.clock"))
        assertEquals(DenialReason.BLOCKLIST, rules.denial("org.calc"))
    }

    @Test
    fun emptySelectionIsNotARestrictionInEitherMode() {
        AppListMode.entries.forEach {
            val empty = rules(it)
            assertFalse(empty.hasRestrictions)
            assertNull(empty.denial("com.example.any"))
        }
    }

    @Test
    fun activeSnapshotDoesNotReadChangesToTheSourceLists() {
        val packages = mutableListOf("org.chat")
        val defaults = mutableListOf(DefaultException(DefaultFunction.CLOCK, "org.clock", isRemoved = false))
        val protectedComponents = mutableListOf(ProtectedComponent("org.phone", setOf(ProtectedReason.DIALER)))
        val snapshot = AppRuleEvaluator(
            AppRules(AppListMode.ALLOWLIST, packages, true), protectedComponents, defaults,
        )
        packages.clear()
        defaults.clear()
        protectedComponents.clear()
        assertNull(snapshot.denial("org.chat"))
        assertNull(snapshot.denial("org.clock"))
        assertNull(snapshot.denial("org.phone"))
        assertEquals(DenialReason.OUTSIDE_ALLOWLIST, snapshot.denial("org.other"))
    }

    @Test
    fun removedDefaultReturnsToNormalRulesRatherThanAlwaysBeingDenied() {
        val explicitlyAllowed = rules(AppListMode.ALLOWLIST, "org.calc")
        val notBlocked = rules(AppListMode.BLOCKLIST, "org.game")
        assertNull(explicitlyAllowed.denial("org.calc"))
        assertNull(notBlocked.denial("org.calc"))
    }

    @Test
    fun unknownForegroundAppIsNotEvidenceOfADenial() {
        assertNull(rules(AppListMode.ALLOWLIST, "org.chat").denial(""))
    }
}
