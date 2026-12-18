package com.focusmanager.android

import android.app.Application
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.apps.AndroidSystemPackageQueries
import com.focusmanager.android.apps.AppRuleRepository
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.apps.PackageManagerInstalledAppSource
import com.focusmanager.android.apps.SystemComponentResolver
import com.focusmanager.android.notifications.OwnBlockedNoticeRuntime
import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.CoalescedElapsedWake
import com.focusmanager.android.triggers.core.TimerWorkerMailbox
import com.focusmanager.android.triggers.data.AndroidElapsedWake
import com.focusmanager.android.triggers.data.ElapsedWakeSource
import com.focusmanager.android.triggers.data.ManualProfileTimerRuntime
import com.focusmanager.android.triggers.data.AndroidProtectedClock
import com.focusmanager.android.triggers.data.schedule.activation.VisibleScheduleRuntime
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map

class FocusManagerApplication : Application() {
    internal val ownBlockedNotices by lazy { OwnBlockedNoticeRuntime.forApplication(this) }
    internal val timerWorker = TimerWorkerMailbox() // independent of lazy Room initialization
    internal val manualProfileTimers by lazy { ManualProfileTimerRuntime.forApplication(this) }
    internal val schedules by lazy {
        val clock = AndroidProtectedClock(contentResolver)
        VisibleScheduleRuntime(
            profileRepository, clock::readInVerifiedProcessBoot,
            expiryWake = CoalescedElapsedWake(AndroidElapsedWake(this, ElapsedWakeSource.SCHEDULE_EXPIRY)),
            readCurrentBoot = clock::readBootCount,
        )
    }

    val database: FocusManagerDatabase by lazy {
        FocusManagerDatabase.create(this)
    }

    val installedAppSource: InstalledAppSource by lazy {
        PackageManagerInstalledAppSource(this)
    }

    val profileRepository: ProfileRepository by lazy {
        ProfileRepository(database, installedAppSource)
    }

    /**
     * Effective website category only. This does not start a filter, read a URL, or alter browser
     * settings; T143 consumes the same active profile source when its own adoption is implemented.
     */
    fun observeWebsiteRestrictions() = schedules.observe()
        .map { ProfileCompositionEvaluator().restrictsWebsites(it.activeSet.rules) }.distinctUntilChanged()

    val appRuleRepository: AppRuleRepository by lazy {
        AppRuleRepository(
            database = database,
            installedApps = installedAppSource,
            resolver = SystemComponentResolver(AndroidSystemPackageQueries(this)),
            activeProfiles = profileRepository,
        )
    }
}
