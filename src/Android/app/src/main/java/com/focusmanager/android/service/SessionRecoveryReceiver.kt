package com.focusmanager.android.service

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.focusmanager.android.FocusManagerApplication
import kotlinx.coroutines.CancellationException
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
            } catch (e: CancellationException) {
                throw e
            } catch (_: RuntimeException) {
                // Storage or Android could not confirm a restart. Leave Room unchanged; the
                // visible activity retries and independently reports protection availability.
            } finally {
                pending.finish()
            }
        }
    }

    internal suspend fun recover(app: FocusManagerApplication) {
        if (app.profileRepository.activeSet().sessions.isNotEmpty()) {
            FocusSessionService.start(app)
        }
    }
}
