package com.focusmanager.android.triggers.data

import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryDeferred
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.observeForegroundTimerChecks
import java.util.UUID
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/**
 * One process-owned reconciler for already persisted, standalone Normal manual timers.
 * Only the existing foreground service runs it, after entering the foreground. It does
 * not start sessions/services, observe alarms, change startup selection, or assure delivery.
 */
internal class ManualProfileTimerRuntime(
    private val database: FocusManagerDatabase,
    repository: ProfileRepository,
    clock: ProtectedClock,
) {
    private val foregroundOwner = Mutex()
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

    /** Exact persisted timer status, deliberately independent of current process-worker health. */
    suspend fun status(sessionId: String, expectedGeneration: UUID): BoundManualTimerStatus =
        withContext(Dispatchers.IO) { readBoundManualTimerStatus(database, engine, sessionId, expectedGeneration) }

    suspend fun reconcileStoredSessions() = withContext(Dispatchers.IO) { engine.tickWithWakeHint() }

    suspend fun runWhileForeground(
        onHealthy: () -> Unit,
        onUnavailable: () -> Unit,
        onFailure: (RuntimeException) -> Unit,
    ) = foregroundOwner.withLock {
        observeForegroundTimerChecks(
            database.profileDao().observeBoundTimerWakeKeys(ManualProfileTimerBinding.V1_PREFIX),
            ::reconcileStoredSessions, onHealthy, onUnavailable, onFailure,
        )
    }

    companion object {
        fun forApplication(app: FocusManagerApplication) =
            ManualProfileTimerRuntime(app.database, app.profileRepository, AndroidProtectedClock(app.contentResolver))
    }
}
