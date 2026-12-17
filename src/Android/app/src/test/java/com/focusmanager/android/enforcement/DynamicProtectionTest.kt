package com.focusmanager.android.enforcement

import com.focusmanager.android.apps.CallingSupport
import com.focusmanager.android.apps.FakeSystemPackageQueries
import com.focusmanager.android.apps.SystemComponentResolver
import com.focusmanager.android.apps.SystemPackageQueries
import org.junit.Assert.*
import org.junit.Test

class DynamicProtectionTest {
    private val roles = FakeSystemPackageQueries(36).apply {
        home = "org.homeA"
        defaultDialer = "org.callA"
        systemDialer = "org.systemcall"
        keyboards = listOf("org.imeA")
    }
    private var capability = CallingSupport.ADVERTISED
    private val resolver = SystemComponentResolver(object : SystemPackageQueries by roles {
        override fun callingSupport() = capability
    })

    @Test
    fun freshRoleSnapshotReflectsChangesAtDenialTime() {
        val original = checkNotNull(resolver.resolveCurrentProtected()).map { it.packageName }
        roles.home = "org.homeB"
        roles.defaultDialer = "org.callB"
        roles.keyboards = listOf("org.imeB")
        val next = checkNotNull(resolver.resolveCurrentProtected()).map { it.packageName }
        assertTrue(next.containsAll(listOf("org.homeB", "org.callB", "org.imeB")))
        assertTrue(original.containsAll(listOf("org.homeA", "org.callA", "org.imeA")))
        assertFalse(next.any { it in listOf("org.homeA", "org.callA", "org.imeA") })
    }

    @Test
    fun indeterminateRolesNeverAuthorizeDenialButPickerStillShowsKnownExceptions() {
        roles.throwOnKeyboards = true
        assertNull(resolver.resolveCurrentProtected())
        assertTrue(resolver.resolveProtected().any { it.packageName == roles.home })
        roles.throwOnKeyboards = false
        roles.home = null
        assertNull(resolver.resolveCurrentProtected())
        roles.homeCandidates = listOf("org.homeB")
        assertTrue(checkNotNull(resolver.resolveCurrentProtected()).any { it.packageName == "org.homeB" })
    }

    @Test
    fun previouslyKnownDefaultDialerReturningNullCannotAuthorizeADenial() {
        assertTrue(checkNotNull(resolver.resolveCurrentProtected()).any { it.packageName == "org.callA" })
        roles.defaultDialer = null
        assertNull(resolver.resolveCurrentProtected())
        // The tolerant projection can still show the surviving system route.
        assertTrue(resolver.resolveProtected().any { it.packageName == "org.systemcall" })
        capability = CallingSupport.NOT_ADVERTISED
        roles.systemDialer = null
        assertNull(resolver.resolveCurrentProtected()) // absence cannot erase earlier role evidence
    }

    @Test
    fun genuinelyNonCallingTabletDoesNotRequireDialersButUnknownCapabilityDoes() {
        roles.defaultDialer = null
        roles.systemDialer = null
        capability = CallingSupport.NOT_ADVERTISED
        assertTrue(checkNotNull(resolver.resolveCurrentProtected()).any { it.packageName == "org.imeA" })
        capability = CallingSupport.UNKNOWN
        assertNull(resolver.resolveCurrentProtected())
        capability = CallingSupport.ADVERTISED
        assertNull(resolver.resolveCurrentProtected())
    }

    @Test
    fun contradictoryRoleEvidenceRequiresACompleteProtectedRoute() {
        capability = CallingSupport.NOT_ADVERTISED
        roles.systemDialer = null
        assertNull(resolver.resolveCurrentProtected()) // feature flags absent but default dialer advertised
        roles.emergency = listOf("org.emergency")
        roles.k2Packages = setOf("org.emergency")
        assertNull(resolver.resolveCurrentProtected()) // K2-excluded component is not a trusted route
        roles.k2Packages = emptySet()
        assertTrue(checkNotNull(resolver.resolveCurrentProtected()).any { it.packageName == "org.emergency" })
        roles.defaultDialer = null
        assertNull(resolver.resolveCurrentProtected()) // lone emergency evidence also disproves no-calling
    }

    @Test
    fun beforeApi29TrustedEmergencyHandlerSubstitutesForUnavailableSystemDialerApi() {
        val older = FakeSystemPackageQueries(26).apply {
            home = "org.homeA"
            keyboards = listOf("org.imeA")
            defaultDialer = "org.callA"
            systemDialerThrows = true
            emergency = listOf("org.emergency")
        }
        val resolver = SystemComponentResolver(object : SystemPackageQueries by older {
            override fun callingSupport() = CallingSupport.ADVERTISED
        })
        assertTrue(checkNotNull(resolver.resolveCurrentProtected()).any { it.packageName == "org.emergency" })
        assertFalse(older.systemDialerCalled)
        older.emergency = emptyList()
        assertNull(resolver.resolveCurrentProtected())
    }
}
