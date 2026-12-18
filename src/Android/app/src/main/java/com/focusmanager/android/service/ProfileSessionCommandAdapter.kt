package com.focusmanager.android.service

import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.profiles.data.ProfileCloseResult
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.ui.profiles.ProfileSessionCommands
import com.focusmanager.android.ui.profiles.ProfileSessionEnd

/** The only session command port wired to the visible editor. Room remains authoritative. */
internal class ProfileSessionCommandAdapter(
    private val repository: ProfileRepository,
    private val refreshManualTimerWake: () -> Unit = {},
    private val ensureRuntime: () -> Unit,
) : ProfileSessionCommands {
    constructor(app: FocusManagerApplication) : this(
        app.profileRepository, { app.manualProfileTimers.refreshAfterManualEnd() }, { FocusSessionService.start(app) },
    )

    override suspend fun startManual(profileIds: List<String>): ProfileSessionStart {
        val result = repository.startNormalProfiles(profileIds)
        if (result is ProfileSessionStart.Applied) {
            try {
                ensureRuntime()
            } catch (_: IllegalStateException) {
                // App entry retries recovery. Persistence is real; availability remains unverified.
            } catch (_: SecurityException) {
                // Preserve the saved set, and do not claim blocking in the host without an ack.
            }
        }
        return result
    }

    override suspend fun end(sessionId: String): ProfileSessionEnd = when (repository.endNormalSession(sessionId)) {
        ProfileCloseResult.ENDED -> {
            try {
                refreshManualTimerWake()
            } catch (_: RuntimeException) {
                // An unavailable wake planner cannot change the committed manual End.
            }
            ProfileSessionEnd.ENDED
        }
        ProfileCloseResult.NOT_FOUND -> ProfileSessionEnd.NOT_FOUND
        ProfileCloseResult.PROTECTED -> ProfileSessionEnd.PROTECTED
        ProfileCloseResult.UNAVAILABLE -> ProfileSessionEnd.UNAVAILABLE
    }
}
