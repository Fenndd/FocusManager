package com.focusmanager.android.apps

import android.content.Context
import android.content.Intent
import android.content.pm.ActivityInfo
import android.content.pm.ApplicationInfo
import android.content.pm.ResolveInfo
import androidx.test.core.app.ApplicationProvider
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Shadows.shadowOf
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class InstalledAppSourceTest {

    private val context: Context = ApplicationProvider.getApplicationContext()

    @Test
    fun distinctSorted_deduplicatesByExactPackageAndSortsByLabel() {
        val apps = listOf(
            InstalledApp("com.b", "Browser", null),
            InstalledApp("com.a", "alpha", null),
            InstalledApp("com.b", "Browser (second launcher activity)", null),
            InstalledApp("com.A", "Alpha upper", null),
        )
        val result = InstalledAppLists.distinctSorted(apps)
        assertEquals(listOf("com.A", "com.a", "com.b").sorted(), result.map { it.packageName }.sorted())
        assertEquals(3, result.size)
        assertEquals("Browser", result.first { it.packageName == "com.b" }.label)
        assertEquals("Browser", result.last().label)
    }

    @Test
    fun listLaunchable_returnsOneEntryPerPackageWithLabelAndIcon() = runTest {
        val shadow = shadowOf(context.packageManager)
        val launcher = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        shadow.addResolveInfoForIntent(launcher, resolve("com.example.zeta", "Zeta", "Zeta.Main"))
        shadow.addResolveInfoForIntent(launcher, resolve("com.example.alpha", "Alpha", "Alpha.Main"))
        shadow.addResolveInfoForIntent(launcher, resolve("com.example.alpha", "Alpha 2", "Alpha.Second"))

        val source = PackageManagerInstalledAppSource(context)
        val apps = source.listLaunchable()

        assertEquals(
            listOf("com.example.alpha", "com.example.zeta"),
            apps.map { it.packageName }.filter { it.startsWith("com.example.") },
        )
        assertEquals("Alpha", apps.first().label)
        assertTrue(apps.all { it.icon != null })
        assertTrue(source.isLaunchable("com.example.zeta"))
        assertFalse(source.isLaunchable("com.example.missing"))
        assertFalse(source.isLaunchable("com.example.ZETA"))
        assertNull(source.labelFor("com.example.missing"))
    }

    private fun resolve(packageName: String, label: String, activity: String): ResolveInfo =
        ResolveInfo().apply {
            nonLocalizedLabel = label
            activityInfo = ActivityInfo().apply {
                this.packageName = packageName
                name = activity
                applicationInfo = ApplicationInfo().apply { this.packageName = packageName }
            }
        }
}
