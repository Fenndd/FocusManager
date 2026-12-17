package com.focusmanager.android.service

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.profiles.startup.handleStartupLaunch
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch

/** Only unlocked boot. Launch policy and recovery share the visible app's coordinator. */
class SessionRecoveryReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.action != Intent.ACTION_BOOT_COMPLETED) return
        val app = context.applicationContext as FocusManagerApplication
        val pending = goAsync()
        CoroutineScope(Dispatchers.IO).launch {
            try {
                handleStartupLaunch(app)
            } catch (e: CancellationException) {
                throw e
            } catch (_: RuntimeException) {
                // A failed service reconciliation does not undo committed rows. The visible
                // activity retries and independently reports protection availability.
            } finally {
                pending.finish()
            }
        }
    }
}
