package com.focusmanager.android.profiles

import com.focusmanager.android.profiles.composition.ActiveProfileEditGuard
import com.focusmanager.android.profiles.composition.ProfileMutation
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ActiveProfileEditGuardTest {

    @Test
    fun activeProfileMutationsAreRejectedAtEveryProtectionLevel() {
        var checked = 0
        for (level in ProfileProtectionLevel.entries) {
            for (mutation in ProfileMutation.entries) {
                assertFalse(
                    "$mutation must reject active profiles at $level",
                    ActiveProfileEditGuard.canMutate("study", setOf("study"), mutation, level),
                )
                checked++
            }
        }
        assertEquals("four levels times three mutation kinds", 12, checked)
    }

    @Test
    fun profileMutationsAreAcceptedAfterDeactivationAtEveryProtectionLevel() {
        var checked = 0
        for (level in ProfileProtectionLevel.entries) {
            for (mutation in ProfileMutation.entries) {
                assertTrue(
                    "$mutation must accept an inactive profile at $level",
                    ActiveProfileEditGuard.canMutate("study", setOf("other"), mutation, level),
                )
                checked++
            }
        }
        assertEquals("four levels times three mutation kinds", 12, checked)
    }

    @Test
    fun profileIdsAreComparedExactly() {
        assertTrue(
            ActiveProfileEditGuard.canMutate(
                "Study",
                setOf("study"),
                ProfileMutation.REPLACE,
                ProfileProtectionLevel.STRICT,
            ),
        )
        assertTrue(
            ActiveProfileEditGuard.canMutate(
                "study",
                setOf("Study"),
                ProfileMutation.DELETE,
                ProfileProtectionLevel.NORMAL,
            ),
        )
    }
}
