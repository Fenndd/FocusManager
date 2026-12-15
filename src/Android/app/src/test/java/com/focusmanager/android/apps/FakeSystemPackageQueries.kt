package com.focusmanager.android.apps

/** Scriptable [SystemPackageQueries] for resolver and repository tests. */
internal class FakeSystemPackageQueries(override val sdkInt: Int) : SystemPackageQueries {
    override val ownPackage: String = "own.pkg"
    var home: String? = null
    var homeCandidates: List<String> = emptyList()
    var defaultDialer: String? = null
    var systemDialer: String? = null
    var systemDialerThrows = false
    var systemDialerCalled = false
    var emergency: List<String> = emptyList()
    var keyboards: List<String> = emptyList()
    var throwOnKeyboards = false
    var contacts: String? = null
    var sms: String? = null
    var smsReceivers: Set<String> = emptySet()
    var clock: String? = null
    var calculator: String? = null
    var k2Packages: Set<String> = emptySet()

    override fun defaultHomePackage() = home
    override fun homeCandidatePackages() = homeCandidates
    override fun defaultDialerPackage() = defaultDialer
    override fun systemDialerPackage(): String? {
        systemDialerCalled = true
        if (systemDialerThrows) throw NoSuchMethodError("API 29+")
        return systemDialer
    }
    override fun emergencyDialerPackages() = emergency
    override fun enabledKeyboardPackages(): List<String> {
        if (throwOnKeyboards) throw SecurityException("denied")
        return keyboards
    }
    override fun defaultContactsPackage() = contacts
    override fun defaultSmsPackage() = sms
    override fun hasSmsDeliverReceiver(packageName: String) = packageName in smsReceivers
    override fun defaultClockPackage() = clock
    override fun defaultCalculatorPackage() = calculator
    override fun isSettingsStoreOrInstaller(packageName: String) = packageName in k2Packages
}
