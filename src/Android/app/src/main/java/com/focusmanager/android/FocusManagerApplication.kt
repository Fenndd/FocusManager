package com.focusmanager.android

import android.app.Application
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.data.SessionStateRepository
import com.focusmanager.android.apps.AndroidSystemPackageQueries
import com.focusmanager.android.apps.AppRuleRepository
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.apps.PackageManagerInstalledAppSource
import com.focusmanager.android.apps.SystemComponentResolver
import com.focusmanager.android.sites.SiteRuleRepository

class FocusManagerApplication : Application() {
    val database: FocusManagerDatabase by lazy {
        FocusManagerDatabase.create(this)
    }

    val sessionStateRepository: SessionStateRepository by lazy {
        SessionStateRepository(database.sessionStateDao())
    }

    val siteRuleRepository: SiteRuleRepository by lazy {
        SiteRuleRepository(database)
    }

    val installedAppSource: InstalledAppSource by lazy {
        PackageManagerInstalledAppSource(this)
    }

    val appRuleRepository: AppRuleRepository by lazy {
        AppRuleRepository(
            database = database,
            installedApps = installedAppSource,
            resolver = SystemComponentResolver(AndroidSystemPackageQueries(this)),
        )
    }
}
