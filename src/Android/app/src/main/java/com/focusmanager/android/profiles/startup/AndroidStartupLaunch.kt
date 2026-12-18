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

internal suspend fun handleStartupLaunch(app: FocusManagerApplication, visibleEntry: (() -> Boolean)? = null) {
    val clock = AndroidProtectedClock(app.contentResolver)
    var establishedBoot: Int? = null
    AndroidStartupLaunch(
        bootCount = { withContext(Dispatchers.IO) { clock.readBootCount() } },
        applyBootStartup = { if (app.profileRepository.applyBootStartupDecision(it)) establishedBoot = it },
        recover = { recoverActiveSessions(app, visibleEntry, establishedBoot) },
    ).handle()
}

/** Restore only validated existing sessions, including any just committed by the opt-in policy. */
internal suspend fun recoverActiveSessions(
    app: FocusManagerApplication,
    visibleEntry: (() -> Boolean)? = null,
    establishedBoot: Int? = null,
) {
    recoverExistingSessions(
        prepareManualTimers = { app.manualProfileTimers.beginStartupRecovery() },
        hasActiveSessions = { app.profileRepository.activeSet().sessions.isNotEmpty() },
        requestForeground = {
            if (visibleEntry?.invoke() != false) {
                FocusSessionService.start(app)
            }
        },
    )
    // Receiver and background paths stop above. Optional schedule work never delays the existing
    // ordinary request, and the known boot avoids a provider call under the schedule gate.
    if (visibleEntry == null || establishedBoot == null || !visibleEntry()) return
    app.schedules.refreshFromVisibleEntry(establishedBoot, visibleEntry)
    if (!visibleEntry()) return
    // Do not infer this request was covered by an earlier ordinary start: its service could
    // already be stopping. The same service path rechecks the combined authority and start ID.
    val activeSchedule = app.schedules.currentActiveSet().verifiedSchedules.isNotEmpty()
    if (activeSchedule && visibleEntry()) FocusSessionService.start(app)
}
