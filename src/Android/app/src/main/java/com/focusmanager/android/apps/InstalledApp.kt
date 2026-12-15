package com.focusmanager.android.apps

import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.content.pm.ResolveInfo
import android.graphics.drawable.Drawable
import java.text.Collator
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** A launchable installed application: exact package name, localized label and launcher icon. */
class InstalledApp(
    val packageName: String,
    val label: String,
    val icon: Drawable?,
)

/** Source of the installed-application list (AND-002, APP-006). */
interface InstalledAppSource {
    /** Launchable applications, one entry per package, sorted by label. */
    suspend fun listLaunchable(): List<InstalledApp>

    /** `true` when [packageName] is one of the launchable applications. */
    suspend fun isLaunchable(packageName: String): Boolean

    /** Localized label of any visible installed package, or `null` when it is not visible. */
    suspend fun labelFor(packageName: String): String?
}

/** Pure ordering/deduplication shared by [InstalledAppSource] implementations. */
object InstalledAppLists {
    /** Keeps the first entry for each exact package name and sorts by label, then package. */
    fun distinctSorted(apps: List<InstalledApp>): List<InstalledApp> {
        val collator = Collator.getInstance().apply { strength = Collator.SECONDARY }
        return apps
            .distinctBy { it.packageName }
            .sortedWith { a, b ->
                collator.compare(a.label, b.label).takeIf { it != 0 }
                    ?: a.packageName.compareTo(b.packageName)
            }
    }
}

/**
 * Discovers launchable applications through `ACTION_MAIN`/`CATEGORY_LAUNCHER` resolution, which the
 * manifest `<queries>` declaration makes visible without `QUERY_ALL_PACKAGES` (ADR-0010).
 */
class PackageManagerInstalledAppSource(
    context: Context,
) : InstalledAppSource {
    private val packageManager: PackageManager = context.applicationContext.packageManager

    override suspend fun listLaunchable(): List<InstalledApp> = withContext(Dispatchers.IO) {
        val intent = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        val apps = queryActivities(intent).mapNotNull(::toInstalledApp)
        InstalledAppLists.distinctSorted(apps)
    }

    override suspend fun isLaunchable(packageName: String): Boolean =
        listLaunchable().any { it.packageName == packageName }

    override suspend fun labelFor(packageName: String): String? = withContext(Dispatchers.IO) {
        try {
            packageManager.getApplicationInfo(packageName, 0).loadLabel(packageManager).toString()
        } catch (_: PackageManager.NameNotFoundException) {
            null
        }
    }

    private fun toInstalledApp(info: ResolveInfo): InstalledApp? {
        val activity = info.activityInfo ?: return null
        val label = info.loadLabel(packageManager)?.toString()?.takeIf { it.isNotBlank() }
            ?: activity.packageName
        val icon = try {
            info.loadIcon(packageManager)
        } catch (_: RuntimeException) {
            null
        }
        return InstalledApp(packageName = activity.packageName, label = label, icon = icon)
    }

    private fun queryActivities(intent: Intent): List<ResolveInfo> =
        if (android.os.Build.VERSION.SDK_INT >= 33) {
            packageManager.queryIntentActivities(intent, PackageManager.ResolveInfoFlags.of(0L))
        } else {
            @Suppress("DEPRECATION")
            packageManager.queryIntentActivities(intent, 0)
        }
}
