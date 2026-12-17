package com.focusmanager.android.ui.protection

import com.focusmanager.android.protection.domain.ProtectionLevel
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Test

class StrictDisclosureTest {
    @Test
    fun bothOccasionsExposeTheSameCompleteLimitsForStrictOnly() {
        for (occasion in listOf(StrictDisclosure.INITIAL_SETUP, StrictDisclosure.MATERIAL_CHANGE)) {
            assertSame(occasion, occasion.forLevel(ProtectionLevel.Strict))
            assertEquals(StrictPath.entries.toList(), occasion.paths)
            assertNull(occasion.forLevel(ProtectionLevel.Normal))
            assertNull(occasion.forLevel(ProtectionLevel.Friction))
            assertNull(occasion.forLevel(ProtectionLevel.Password))
        }
    }

    @Test
    fun unsupportedSystemControlsAreNotUnverifiedInAppFeatures() {
        assertEquals(
            mapOf(
                StrictPath.PREVENT_REMOVAL to StrictEvidence.UNSUPPORTED,
                StrictPath.PREVENT_DISABLING to StrictEvidence.UNSUPPORTED,
                StrictPath.CONTROL_SYSTEM_SETTINGS to StrictEvidence.UNSUPPORTED,
                StrictPath.IN_APP_EXIT to StrictEvidence.UNVERIFIED,
                StrictPath.ELAPSED_TIMER to StrictEvidence.UNVERIFIED,
            ),
            StrictDisclosure.INITIAL_SETUP.paths.associateWith { it.evidence },
        )
    }
}
