package com.focusmanager.android.permissions

import android.app.AppOpsManager
import android.app.NotificationManager
import android.content.pm.PackageManager
import com.focusmanager.android.R
import com.focusmanager.android.permissions.Advisory.NO_KNOWN_RESTRICTION
import com.focusmanager.android.permissions.Advisory.RESTRICTED
import com.focusmanager.android.permissions.Advisory.UNKNOWN
import com.focusmanager.android.permissions.FeatureUse.ACTIVE
import com.focusmanager.android.permissions.Prerequisite.AVAILABLE
import com.focusmanager.android.permissions.Prerequisite.NOT_NEEDED
import java.util.concurrent.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertSame
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

class AndroidPermissionSnapshotTest {
    @Test
    fun eachApiOnlyReadsItsApplicableOwnAppFacts() {
        for (api in listOf(26, 28, 29, 32, 33, 36)) {
            val fake = FakeReads()
            val observed = AndroidPermissionSnapshot(api, fake).capture()
            assertEquals(api, observed.api)
            assertEquals(true, observed.usageAccess)
            assertEquals(if (api >= 29) true else null, observed.overlayAllowed)
            assertEquals(if (api >= 33) true else null, observed.notificationPermission)
            assertEquals(if (api < 33) true else null, observed.notificationsEnabled)
            assertEquals(true, observed.sessionNotificationChannelEnabled)
            assertEquals(true, observed.batteryOptimizationExempt)
            assertNull(observed.appAccessibilityConsent)
            assertNull(observed.appAccessibilityConnected)
            assertEquals(buildList {
                add(Fact.USAGE)
                if (api >= 29) add(Fact.OVERLAY)
                add(if (api >= 33) Fact.POST else Fact.LEGACY_APP_NOTICES)
                add(Fact.CHANNEL)
                add(Fact.BATTERY)
            }, fake.calls)
        }
    }

    @Test
    fun usageAppOpAllowsOnlyItsConfirmedPositiveAndRecognizedNegativeModes() {
        val fake = FakeReads()
        val snapshot = AndroidPermissionSnapshot(36, fake)
        for ((mode, result) in listOf(
            AppOpsManager.MODE_ALLOWED to true,
            AppOpsManager.MODE_IGNORED to false,
            AppOpsManager.MODE_ERRORED to null,
            AppOpsManager.MODE_DEFAULT to null,
            AppOpsManager.MODE_FOREGROUND to null,
            Int.MAX_VALUE to null,
            null to null,
        )) {
            fake.usageMode = mode
            assertEquals("mode $mode", result, snapshot.capture().usageAccess)
        }
    }

    @Test
    fun api33DrawerSeparatesConfirmedRuntimeDenialFromCategoryAndDoesNotInventLegacyState() {
        val fake = FakeReads(legacyNotices = false)
        val snapshot = AndroidPermissionSnapshot(33, fake)
        val granted = diagnosis(snapshot.capture())
        assertEquals(AVAILABLE, granted.notifications.permission)
        assertNull(granted.notifications.appSetting)
        assertEquals(NO_KNOWN_RESTRICTION, granted.sessionNotificationDrawer)
        assertFalse(Fact.LEGACY_APP_NOTICES in fake.calls)

        fake.postGrant = PackageManager.PERMISSION_DENIED
        val deniedFact = snapshot.capture()
        assertEquals(false, deniedFact.notificationPermission)
        assertNull(deniedFact.notificationsEnabled)
        assertEquals(RESTRICTED, diagnosis(deniedFact).sessionNotificationDrawer)

        fake.postGrant = Int.MAX_VALUE
        assertEquals(UNKNOWN, diagnosis(snapshot.capture()).sessionNotificationDrawer)
        fake.postGrant = null
        assertEquals(UNKNOWN, diagnosis(snapshot.capture()).sessionNotificationDrawer)
        assertEquals(NOT_NEEDED, diagnosis(AndroidPermissionSnapshot(32, fake).capture()).notifications.permission)
        assertEquals(RESTRICTED, diagnosis(AndroidPermissionSnapshot(32, fake).capture()).sessionNotificationDrawer)
    }

    @Test
    fun missingOrUnspecifiedChannelDoesNotReadAsBlockedAndRecaptureUsesNewFacts() {
        val fake = FakeReads(channelImportance = null)
        val snapshot = AndroidPermissionSnapshot(36, fake)
        assertNull(snapshot.capture().sessionNotificationChannelEnabled)
        assertEquals(UNKNOWN, diagnosis(snapshot.capture()).sessionNotificationDrawer)
        fake.channelImportance = NotificationManager.IMPORTANCE_UNSPECIFIED
        assertNull(snapshot.capture().sessionNotificationChannelEnabled)
        fake.channelImportance = Int.MAX_VALUE
        assertNull(snapshot.capture().sessionNotificationChannelEnabled)
        fake.channelImportance = NotificationManager.IMPORTANCE_NONE
        assertEquals(false, snapshot.capture().sessionNotificationChannelEnabled)
        assertEquals(RESTRICTED, diagnosis(snapshot.capture()).sessionNotificationDrawer)
        fake.channelImportance = NotificationManager.IMPORTANCE_LOW
        assertEquals(true, snapshot.capture().sessionNotificationChannelEnabled)
        assertEquals(NO_KNOWN_RESTRICTION, diagnosis(snapshot.capture()).sessionNotificationDrawer)
    }

    @Test
    fun errorsInOneProbeRemainUnknownWithoutOverwritingOtherKnownFacts() {
        val fake = FakeReads(channelImportance = NotificationManager.IMPORTANCE_NONE, batteryExempt = false)
        fake.failures[Fact.USAGE] = SecurityException("synthetic unavailable app-op")
        fake.failures[Fact.POST] = IllegalStateException("synthetic unavailable permission service")
        val facts = AndroidPermissionSnapshot(36, fake).capture()
        assertNull(facts.usageAccess)
        assertNull(facts.notificationPermission)
        assertEquals(true, facts.overlayAllowed)
        assertEquals(false, facts.sessionNotificationChannelEnabled)
        assertEquals(false, facts.batteryOptimizationExempt)
        val mapped = diagnosis(facts)
        assertEquals(AccessibilityStatus.UNKNOWN, mapped.appAccessibility)
        assertEquals(WebsiteStatus.UNAVAILABLE, mapped.website)
        assertEquals(RESTRICTED, mapped.sessionNotificationDrawer)
        assertEquals(RESTRICTED, mapped.batteryOptimization)
        assertTrue(Fact.BATTERY in fake.calls)
    }

    @Test
    fun cancellationIsNotSwallowedAsAnUnknownPlatformFact() {
        val fake = FakeReads()
        val cancelled = CancellationException("synthetic stopped read")
        fake.failures[Fact.USAGE] = cancelled
        try {
            AndroidPermissionSnapshot(36, fake).capture()
            fail("Cancellation must escape the snapshot")
        } catch (caught: CancellationException) {
            assertSame(cancelled, caught)
            assertEquals(listOf(Fact.USAGE), fake.calls)
        }
    }

    @Test
    fun batteryOnlyRefreshReadsNoOtherFactsAndDoesNotAssumeAChangeAfterSettings() {
        val fake = FakeReads(batteryExempt = false)
        val snapshot = AndroidPermissionSnapshot(36, fake)
        assertEquals(false, snapshot.captureBatteryExemption())
        assertEquals(false, snapshot.captureBatteryExemption())
        fake.failures[Fact.BATTERY] = SecurityException("synthetic battery query unavailable")
        assertNull(snapshot.captureBatteryExemption())
        fake.failures.clear()
        fake.batteryExempt = true
        assertEquals(true, snapshot.captureBatteryExemption())
        assertEquals(List(4) { Fact.BATTERY }, fake.calls)
    }

    @Test
    fun detectionOnlyRefreshReadsApplicableGrantsAndDistinguishesUnavailableFromMissing() {
        val fake = FakeReads(usageMode = AppOpsManager.MODE_DEFAULT, overlay = false)
        val snapshot = AndroidPermissionSnapshot(29, fake)
        val unknownUsage = snapshot.captureDetectionGrants()
        assertEquals(R.string.permission_status_unknown, unknownUsage.usageProblem)
        assertEquals(R.string.permission_status_overlay_missing, unknownUsage.overlayProblem(false))
        assertNull(unknownUsage.overlayProblem(true))

        fake.usageMode = AppOpsManager.MODE_IGNORED
        fake.failures[Fact.OVERLAY] = SecurityException("synthetic unreadable overlay")
        val missingUsage = snapshot.captureDetectionGrants()
        assertEquals(R.string.permission_status_usage_missing, missingUsage.usageProblem)
        assertEquals(R.string.permission_status_unknown, missingUsage.overlayProblem(false))
        assertNull(missingUsage.overlayProblem(true))

        fake.usageMode = AppOpsManager.MODE_ALLOWED
        fake.failures.clear()
        fake.overlay = true
        val granted = snapshot.captureDetectionGrants()
        assertNull(granted.usageProblem)
        assertNull(granted.overlayProblem(false))
        assertEquals(List(3) { listOf(Fact.USAGE, Fact.OVERLAY) }.flatten(), fake.calls)
    }

    @Test
    fun pre29DetectionRefreshNeverReadsOrAdvertisesOverlayEvenWhenUsageCannotBeRead() {
        val fake = FakeReads(overlay = false).apply {
            failures[Fact.USAGE] = IllegalStateException("synthetic usage service unavailable")
        }
        val grants = AndroidPermissionSnapshot(26, fake).captureDetectionGrants()
        assertEquals(R.string.permission_status_unknown, grants.usageProblem)
        assertNull(grants.overlayProblem(false))
        assertEquals(listOf(Fact.USAGE), fake.calls)
    }

    @Test
    fun mountedAppAccessibilityRequiresReadableConsentAndMatchingConnection() {
        val own = PermissionObservations(36, usageAccess = true, overlayAllowed = true)
        val connected = own.withOwnAppAccessibility(true) { true }
        val disconnected = own.withOwnAppAccessibility(false) { true }
        val notConsented = own.withOwnAppAccessibility(true) { false }
        val unreadable = own.withOwnAppAccessibility(true) { throw ClassCastException("synthetic malformed app consent") }

        assertSame(connected, connected.forCurrentAppAccessibilityConnection(true))
        val staleAfterLoss = connected.forCurrentAppAccessibilityConnection(false)
        assertNull(staleAfterLoss.appAccessibilityConsent)
        assertNull(staleAfterLoss.appAccessibilityConnected)
        assertEquals(own.usageAccess, staleAfterLoss.usageAccess)
        assertEquals(own.overlayAllowed, staleAfterLoss.overlayAllowed)
        for ((observed, expected) in listOf(
            connected to AccessibilityStatus.CONNECTED,
            disconnected to AccessibilityStatus.DISCONNECTED,
            notConsented to AccessibilityStatus.NO_CONSENT,
            unreadable to AccessibilityStatus.UNKNOWN,
            staleAfterLoss to AccessibilityStatus.UNKNOWN,
        )) {
            assertEquals(expected, diagnosis(observed).appAccessibility)
            assertEquals(WebsiteStatus.UNAVAILABLE, diagnosis(observed).website)
        }
    }

    @Test
    fun cancelledConsentReadDoesNotBecomeAReportedPermissionState() {
        val cancelled = CancellationException("synthetic stale resume observation")
        try {
            PermissionObservations(36).withOwnAppAccessibility(true) { throw cancelled }
            fail("Cancellation must escape the consent read")
        } catch (caught: CancellationException) {
            assertSame(cancelled, caught)
        }
    }


    private fun diagnosis(facts: PermissionObservations) = AndroidCapabilityDiagnostics.evaluate(ACTIVE, ACTIVE, facts)

    private enum class Fact { USAGE, OVERLAY, POST, LEGACY_APP_NOTICES, CHANNEL, BATTERY }

    private class FakeReads(
        var usageMode: Int? = AppOpsManager.MODE_ALLOWED,
        var overlay: Boolean? = true,
        var postGrant: Int? = PackageManager.PERMISSION_GRANTED,
        private val legacyNotices: Boolean? = true,
        var channelImportance: Int? = NotificationManager.IMPORTANCE_LOW,
        var batteryExempt: Boolean? = true,
    ) : OwnPermissionReads {
        val calls = mutableListOf<Fact>()
        val failures = mutableMapOf<Fact, RuntimeException>()

        override fun usageAccessMode() = read(Fact.USAGE, usageMode)
        override fun overlayAllowed() = read(Fact.OVERLAY, overlay)
        override fun postNotificationsGrant() = read(Fact.POST, postGrant)
        override fun legacyAppNotificationsEnabled() = read(Fact.LEGACY_APP_NOTICES, legacyNotices)
        override fun sessionChannelImportance() = read(Fact.CHANNEL, channelImportance)
        override fun batteryOptimizationExempt() = read(Fact.BATTERY, batteryExempt)

        private fun <T> read(fact: Fact, value: T?): T? {
            calls.add(fact)
            failures[fact]?.let { throw it }
            return value
        }
    }
}
