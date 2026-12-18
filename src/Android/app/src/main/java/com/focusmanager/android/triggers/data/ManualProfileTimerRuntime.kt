package com.focusmanager.android.triggers.data

import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.CoalescedElapsedWake
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerExpiryDeferred
import com.focusmanager.android.triggers.core.TimerExpiryListener
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerResult
import com.focusmanager.android.triggers.core.observeForegroundTimerChecks
import java.util.UUID
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Deferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/**
 * One process-owned reconciler for already persisted, standalone Normal manual timers.
 * The existing foreground service runs repeated checks after entering the foreground; its
 * existing boot/app recovery routes may request one check when no other owner holds the gate.
 * Timer wakes request the same bounded authority check and never start sessions or services.
 */
internal class ManualProfileTimerRuntime(
    private val database: FocusManagerDatabase,
    repository: ProfileRepository,
    clock: ProtectedClock,
    private val alarm: CoalescedElapsedWake? = null,
) {
    private val foregroundOwner = Mutex()
    private val reconciliation = Mutex()
    private val recoveryScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val store = RoomSessionTimerStore.forBoundManualSessions(database)
    private val engine = SessionTimerEngine(
        clock,
        store,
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

    /** Extend an existing Normal manual timer only. The caller must not replay an uncertain command. */
    suspend fun extend(sessionId: String, expectedGeneration: UUID, additionalMillis: Long): TimerResult {
        val timerId = ManualProfileTimerBinding.timerId(sessionId) ?: return TimerResult.NOT_FOUND
        if (expectedGeneration.version() != 4 || expectedGeneration.variant() != 2) return TimerResult.NOT_FOUND
        val identity = TimerIdentity(timerId, expectedGeneration)
        return withContext(Dispatchers.IO) {
            reconciliation.withLock {
                val result = engine.extendRunningNormal(
                    identity,
                    additionalMillis,
                    readOwned = { store.inspectExtension(identity) },
                    checkpointOf = { it.state },
                    compareAndSave = store::compareAndSaveExtension,
                )
                if (result == TimerResult.EXTENDED) requestAlarmRefreshAfterCommit()
                result
            }
        }
    }

    /** An unlocked boot/app entry may check once, never waiting on a live foreground worker. */
    fun beginStartupRecovery(): Deferred<Unit> = recoveryScope.async {
        if (!foregroundOwner.tryLock()) return@async
        try {
            reconcileStoredSessions()
            Unit
        } finally {
            foregroundOwner.unlock()
        }
    }

    // Distinct from the foreground-worker mailbox. Submitted means only inexact OS request.
    val alarmState get() = alarm?.state

    suspend fun reconcileStoredSessions() = reconcileAndUpdateAlarm()

    fun beginAlarmRecovery(): Deferred<Unit> = recoveryScope.async {
        reconcileAndUpdateAlarm(delivered = true)
        Unit
    }

    // The FGS can already be ending when Room publishes the removed owner.
    fun refreshAfterManualEnd() = requestAlarmRefreshAfterCommit()

    private fun requestAlarmRefreshAfterCommit() {
        recoveryScope.launch {
            try {
                reconcileStoredSessions()
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: RuntimeException) {
                // Storage failure is already reported by the alarm mailbox. The command remains saved.
            }
        }
    }

    private suspend fun reconcileAndUpdateAlarm(delivered: Boolean = false) = withContext(Dispatchers.IO) {
        reconciliation.withLock {
            if (delivered) alarm?.delivered()
            try {
                val hint = engine.tickWithWakeHint()
                if (alarm != null) {
                    val candidate = hint.alarmCandidate
                    val stillValid = candidate == null || engine.stillHasAlarmCandidate(candidate)
                    currentCoroutineContext().ensureActive()
                    if (!stillValid || candidate == null && hint.alarmEvidenceUnavailable) alarm.unavailable()
                    else alarm.update(candidate?.elapsedDeadlineMillis)
                }
                hint
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (failure: RuntimeException) {
                alarm?.unavailable()
                throw failure
            }
        }
    }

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
            ManualProfileTimerRuntime(
                app.database, app.profileRepository, AndroidProtectedClock(app.contentResolver),
                CoalescedElapsedWake(AndroidElapsedWake(app)),
            )
    }
}
