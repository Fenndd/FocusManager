package com.focusmanager.android.triggers.data

import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryDeferred
import com.focusmanager.android.triggers.core.TimerExpiryListener
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/**
 * One owner's reconciliation step for already persisted, standalone Normal manual timers.
 * The application must keep one instance when startup and service adoption are decided. This
 * port does not start sessions, observe alarms, choose startup policy, or prove delivery.
 */
internal class ManualProfileTimerRuntime(
    database: FocusManagerDatabase,
    repository: ProfileRepository,
    clock: ProtectedClock,
) {
    private val engine = SessionTimerEngine(
        clock,
        RoomSessionTimerStore.forBoundManualSessions(database),
        TimerExpiryListener { timer ->
            when (repository.expireNormalTimedProfile(timer)) {
                ProfileCloseResult.ENDED, ProfileCloseResult.NOT_FOUND -> Unit
                // An ineligible or unreadable owner cannot consume the expiry. It might later
                // become readable or eligible again; never acknowledge this refused delivery.
                ProfileCloseResult.PROTECTED, ProfileCloseResult.UNAVAILABLE -> throw TimerExpiryDeferred()
            }
        },
    )

    suspend fun reconcileStoredSessions() = withContext(Dispatchers.IO) { engine.tick() }

    companion object {
        fun forApplication(app: FocusManagerApplication) =
            ManualProfileTimerRuntime(app.database, app.profileRepository, AndroidProtectedClock(app.contentResolver))
    }
}
