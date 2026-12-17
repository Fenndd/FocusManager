package com.focusmanager.android.profiles.startup

import android.content.ContentResolver
import android.provider.Settings
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.service.FocusSessionService
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** Both authorized entry points run this coordinator; service and process starts do not. */
internal class AndroidStartupLaunch(
    private val bootCount: suspend () -> Int?,
    private val applyBootStartup: suspend (Int) -> Unit,
    private val recover: suspend () -> Unit,
) {
    suspend fun handle() {
        try {
            bootCount()?.takeIf { it >= 0 }?.let { applyBootStartup(it) }
        } catch (e: CancellationException) {
            throw e
        } catch (_: RuntimeException) {
            // A settings/provider or storage failure is not a new launch. Keep recovery separate.
        }
        recover()
    }
}

/** No default: an actual zero is trusted; absent, malformed or unreadable values are not. */
internal fun readAndroidBootCount(resolver: ContentResolver): Int? =
    try {
        Settings.Global.getInt(resolver, Settings.Global.BOOT_COUNT).takeIf { it >= 0 }
    } catch (_: Settings.SettingNotFoundException) {
        null
    }

internal suspend fun handleStartupLaunch(app: FocusManagerApplication) {
    AndroidStartupLaunch(
        bootCount = { withContext(Dispatchers.IO) { readAndroidBootCount(app.contentResolver) } },
        applyBootStartup = { app.profileRepository.applyBootStartup(it) },
        recover = { recoverActiveSessions(app) },
    ).handle()
}

/** Restore only validated existing sessions, including any just committed by the opt-in policy. */
internal suspend fun recoverActiveSessions(app: FocusManagerApplication) {
    if (app.profileRepository.activeSet().sessions.isNotEmpty()) {
        FocusSessionService.start(app)
    }
}
