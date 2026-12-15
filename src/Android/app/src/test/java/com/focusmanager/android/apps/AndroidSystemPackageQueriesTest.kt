package com.focusmanager.android.apps

import android.content.Context
import android.content.Intent
import android.content.pm.ActivityInfo
import android.content.pm.ApplicationInfo
import android.content.pm.ResolveInfo
import android.net.Uri
import android.provider.AlarmClock
import android.provider.Settings
import androidx.test.core.app.ApplicationProvider
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

/** Public `PackageManager` resolution used by the AND-003 technical mapping, on a Robolectric device. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class AndroidSystemPackageQueriesTest {

    private val context: Context = ApplicationProvider.getApplicationContext()
    private val shadow = shadowOf(context.packageManager)
    private val queries = AndroidSystemPackageQueries(context)

    @Test
    fun functionResolution_usesTheDefaultActivityPackageAndNothingElse() {
        shadow.addResolveInfoForIntent(
            Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_CONTACTS),
            resolve("vendor.contacts", "vendor.contacts.Main"),
        )
        shadow.addResolveInfoForIntent(Intent(AlarmClock.ACTION_SHOW_ALARMS), resolve("vendor.clock", "vendor.clock.Alarms"))

        assertEquals("vendor.contacts", queries.defaultContactsPackage())
        assertEquals("vendor.clock", queries.defaultClockPackage())
        assertNull("absent utility must be omitted, not guessed", queries.defaultCalculatorPackage())
    }

    @Test
    fun functionResolution_ignoresTheSystemChooser() {
        shadow.addResolveInfoForIntent(
            Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_CALCULATOR),
            resolve("android", "com.android.internal.app.ResolverActivity"),
        )
        assertNull(queries.defaultCalculatorPackage())
    }

    @Test
    fun emergencyDialerResolution_keepsOnlySystemOrPreloadedHandlers() {
        shadow.addResolveInfoForIntent(
            Intent("android.intent.action.DIAL_EMERGENCY"),
            resolve("preloaded.emergency", "preloaded.emergency.Dial", flags = ApplicationInfo.FLAG_SYSTEM),
        )
        shadow.addResolveInfoForIntent(
            Intent("android.intent.action.DIAL_EMERGENCY"),
            resolve("user.installed.app", "user.installed.app.Dial", flags = 0),
        )
        assertEquals(listOf("preloaded.emergency"), queries.emergencyDialerPackages())
    }

    @Test
    fun k2Guard_flagsSettingsStoreAndInstallerHandlersOnly() {
        shadow.addResolveInfoForIntent(Intent(Settings.ACTION_SETTINGS), resolve("vendor.settings", "vendor.settings.Main"))
        shadow.addResolveInfoForIntent(
            Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=com.example.k2probe")),
            resolve("vendor.store", "vendor.store.Details"),
        )
        shadow.addResolveInfoForIntent(
            Intent(Intent.ACTION_INSTALL_PACKAGE).setDataAndType(
                Uri.parse("content://com.example.k2probe/probe.apk"),
                "application/vnd.android.package-archive",
            ),
            resolve("vendor.installer", "vendor.installer.Install"),
        )
        assertTrue(queries.isSettingsStoreOrInstaller("vendor.settings"))
        assertTrue(queries.isSettingsStoreOrInstaller("vendor.store"))
        assertTrue(queries.isSettingsStoreOrInstaller("vendor.installer"))
        assertFalse(queries.isSettingsStoreOrInstaller("vendor.clock"))
    }

    private fun resolve(packageName: String, activity: String, flags: Int = 0): ResolveInfo =
        ResolveInfo().apply {
            activityInfo = ActivityInfo().apply {
                this.packageName = packageName
                name = activity
                applicationInfo = ApplicationInfo().apply {
                    this.packageName = packageName
                    this.flags = flags
                }
            }
        }
}
