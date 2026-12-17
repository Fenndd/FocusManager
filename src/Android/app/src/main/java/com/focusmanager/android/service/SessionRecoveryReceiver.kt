package com.focusmanager.android.service

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.focusmanager.android.FocusManagerApplication
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch

/** Only unlocked boot, only a session already active in Room. Never starts a new session. */
class SessionRecoveryReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action != Intent.ACTION_BOOT_COMPLETED) return
        val app = context.applicationContext as FocusManagerApplication
        val pending = goAsync()
        CoroutineScope(Dispatchers.IO).launch {
            try {
                recover(app)
            } catch (_: IllegalStateException) {
                // A background-start restriction must not clear Room. Retry on the next app launch.
            } catch (_: SecurityException) {
                // OEM policy or permissions prevented startup. Preserve the active session.
            } finally {
                pending.finish()
            }
        }
    }

    internal suspend fun recover(app: FocusManagerApplication) {
        if (app.sessionStateRepository.getState().isSessionActive) {
            FocusSessionService.start(app)
        }
    }
}
