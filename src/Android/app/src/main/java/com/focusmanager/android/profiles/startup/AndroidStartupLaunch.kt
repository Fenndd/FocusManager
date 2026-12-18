package com.focusmanager.android.profiles.startup

import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.triggers.data.AndroidProtectedClock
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

internal suspend fun handleStartupLaunch(app: FocusManagerApplication) {
    val clock = AndroidProtectedClock(app.contentResolver)
    AndroidStartupLaunch(
        bootCount = { withContext(Dispatchers.IO) { clock.readBootCount() } },
        applyBootStartup = { app.profileRepository.applyBootStartup(it) },
        recover = { recoverActiveSessions(app) },
    ).handle()
}

/** Restore only validated existing sessions, including any just committed by the opt-in policy. */
internal suspend fun recoverActiveSessions(app: FocusManagerApplication) = recoverExistingSessions(
    prepareManualTimers = { app.manualProfileTimers.beginStartupRecovery() },
    hasActiveSessions = { app.profileRepository.activeSet().sessions.isNotEmpty() },
    requestForeground = { FocusSessionService.start(app) },
)
