package com.focusmanager.android.apps

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** AND-003 / APP-005 / APP-007 / L6 resolution rules on API 26-28 and API 29+ (no Android runtime). */
class SystemComponentResolverTest {

    @Test
    fun protectedComponents_onApi26_resolveEssentialSetWithoutSystemDialerApi() {
        val queries = FakeSystemPackageQueries(sdkInt = 26).apply {
            home = "launcher.pkg"
            defaultDialer = "dialer.pkg"
            systemDialerThrows = true // getSystemDialerPackage() does not exist before API 29
            emergency = listOf("emergency.pkg")
            keyboards = listOf("ime.pkg", "ime2.pkg")
        }
        val protectedByPackage = SystemComponentResolver(queries).resolveProtected()
            .associate { it.packageName to it.reasons }

        assertEquals(setOf(ProtectedReason.FOCUSMANAGER), protectedByPackage["own.pkg"])
        assertEquals(setOf(ProtectedReason.LAUNCHER), protectedByPackage["launcher.pkg"])
        assertEquals(setOf(ProtectedReason.SYSTEM_UI), protectedByPackage["com.android.systemui"])
        assertEquals(setOf(ProtectedReason.DIALER), protectedByPackage["dialer.pkg"])
        assertEquals(setOf(ProtectedReason.EMERGENCY_DIALER), protectedByPackage["emergency.pkg"])
        assertEquals(setOf(ProtectedReason.KEYBOARD), protectedByPackage["ime.pkg"])
        assertEquals(setOf(ProtectedReason.KEYBOARD), protectedByPackage["ime2.pkg"])
        assertFalse(queries.systemDialerCalled)
    }

    @Test
    fun protectedComponents_onApi29Plus_includeSystemDialerAndMergeReasons() {
        for (sdk in listOf(29, 33, 36)) {
            val queries = FakeSystemPackageQueries(sdkInt = sdk).apply {
                home = "launcher.pkg"
                defaultDialer = "dialer.pkg"
                systemDialer = "system.dialer.pkg"
                emergency = listOf("system.dialer.pkg")
            }
            val result = SystemComponentResolver(queries).resolveProtected().associate { it.packageName to it.reasons }
            assertTrue("sdk $sdk", queries.systemDialerCalled)
            assertEquals(
                setOf(ProtectedReason.DIALER, ProtectedReason.EMERGENCY_DIALER),
                result["system.dialer.pkg"],
            )
            assertTrue(result.containsKey("dialer.pkg"))
        }
    }

    @Test
    fun protectedComponents_withoutDefaultLauncher_useEveryHomeCandidate() {
        val queries = FakeSystemPackageQueries(sdkInt = 28).apply {
            home = null
            homeCandidates = listOf("home.a", "home.b")
        }
        val names = SystemComponentResolver(queries).resolveProtected().map { it.packageName }
        assertTrue("home.a" in names && "home.b" in names)
    }

    @Test
    fun protectedComponents_neverContainOrdinaryDefaultsOrSettingsStoreInstaller() {
        val queries = FakeSystemPackageQueries(sdkInt = 34).apply {
            home = "launcher.pkg"
            contacts = "contacts.pkg"
            clock = "clock.pkg"
            calculator = "calc.pkg"
            sms = "sms.pkg"
            smsReceivers = setOf("sms.pkg")
            // Handlers that must never be added automatically (K2/L6).
            emergency = listOf("settings.pkg", "emergency.pkg")
            homeCandidates = listOf("store.pkg")
            k2Packages = setOf("settings.pkg", "store.pkg", "installer.pkg")
        }
        val names = SystemComponentResolver(queries).resolveProtected().map { it.packageName }
        assertTrue("emergency.pkg" in names)
        for (excluded in listOf("settings.pkg", "store.pkg", "installer.pkg", "contacts.pkg", "clock.pkg")) {
            assertFalse("$excluded must not be protected", excluded in names)
        }
        assertFalse(names.any { it.startsWith("com.android.settings") || it == "com.android.vending" })
    }

    @Test
    fun defaults_resolveOnePackagePerFunctionOnEveryApiLevel() {
        for (sdk in listOf(26, 27, 28, 29, 30, 33, 36)) {
            val queries = FakeSystemPackageQueries(sdkInt = sdk).apply {
                contacts = "contacts.pkg"
                sms = "sms.pkg"
                smsReceivers = setOf("sms.pkg")
                clock = "clock.pkg"
                calculator = "calc.pkg"
            }
            val defaults = SystemComponentResolver(queries).resolve().defaults
            assertEquals("sdk $sdk", listOf(
                ResolvedDefault(DefaultFunction.CONTACTS, "contacts.pkg"),
                ResolvedDefault(DefaultFunction.MESSAGES, "sms.pkg"),
                ResolvedDefault(DefaultFunction.CLOCK, "clock.pkg"),
                ResolvedDefault(DefaultFunction.CALCULATOR, "calc.pkg"),
            ), defaults)
        }
    }

    @Test
    fun defaults_omitAbsentUtilitiesAndUnconfirmedSms() {
        val queries = FakeSystemPackageQueries(sdkInt = 27).apply {
            contacts = null
            sms = "sms.pkg"
            smsReceivers = emptySet() // no SMS_DELIVER receiver: not a usable default handler
            clock = null
            calculator = "calc.pkg"
        }
        assertEquals(
            listOf(ResolvedDefault(DefaultFunction.CALCULATOR, "calc.pkg")),
            SystemComponentResolver(queries).resolve().defaults,
        )
    }

    @Test
    fun defaults_doNotRepeatContactsIntegratedIntoProtectedPhone() {
        val queries = FakeSystemPackageQueries(sdkInt = 30).apply {
            defaultDialer = "phone.pkg"
            contacts = "phone.pkg"
            clock = "clock.pkg"
        }
        val resolution = SystemComponentResolver(queries).resolve()
        assertTrue(resolution.protectedComponents.any { it.packageName == "phone.pkg" })
        assertTrue(resolution.defaults.none { it.function == DefaultFunction.CONTACTS })
        assertEquals(listOf(DefaultFunction.CLOCK), resolution.defaults.map { it.function })
    }

    @Test
    fun defaults_neverIncludeSettingsStoreOrInstaller() {
        val queries = FakeSystemPackageQueries(sdkInt = 36).apply {
            contacts = "settings.pkg"
            clock = "store.pkg"
            calculator = "calc.pkg"
            k2Packages = setOf("settings.pkg", "store.pkg")
        }
        assertEquals(
            listOf(ResolvedDefault(DefaultFunction.CALCULATOR, "calc.pkg")),
            SystemComponentResolver(queries).resolve().defaults,
        )
    }

    @Test
    fun failingPlatformQuery_doesNotHideOtherComponents() {
        val queries = FakeSystemPackageQueries(sdkInt = 33).apply {
            throwOnKeyboards = true
            home = "launcher.pkg"
            clock = "clock.pkg"
        }
        val resolution = SystemComponentResolver(queries).resolve()
        assertTrue(resolution.protectedComponents.any { it.packageName == "launcher.pkg" })
        assertEquals(listOf(DefaultFunction.CLOCK), resolution.defaults.map { it.function })
    }

    @Test
    fun chooserActivities_areNeverTreatedAsAFunctionOwner() {
        assertTrue(AndroidSystemPackageQueries.isChooser("android", "com.android.internal.app.ResolverActivity"))
        assertTrue(AndroidSystemPackageQueries.isChooser("com.android.intentresolver", "com.android.intentresolver.ChooserActivity"))
        assertFalse(AndroidSystemPackageQueries.isChooser("com.example.clock", "com.example.clock.MainActivity"))
    }
}
