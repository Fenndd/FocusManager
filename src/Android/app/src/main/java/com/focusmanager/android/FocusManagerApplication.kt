package com.focusmanager.android

import android.app.Application
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.data.SessionStateRepository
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
}
