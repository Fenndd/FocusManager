package com.focusmanager.android.apps

/** In-memory [InstalledAppSource] with icon-less applications. */
internal class FakeInstalledAppSource(vararg apps: Pair<String, String>) : InstalledAppSource {
    private val installed = apps.map { (name, label) -> InstalledApp(name, label, null) }

    override suspend fun listLaunchable(): List<InstalledApp> = InstalledAppLists.distinctSorted(installed)

    override suspend fun isLaunchable(packageName: String): Boolean =
        installed.any { it.packageName == packageName }

    override suspend fun labelFor(packageName: String): String? =
        installed.firstOrNull { it.packageName == packageName }?.label
}
