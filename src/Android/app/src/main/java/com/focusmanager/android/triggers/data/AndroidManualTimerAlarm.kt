package com.focusmanager.android.triggers.data

import android.app.AlarmManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.triggers.core.ElapsedWakePort
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull

private const val ACTION_MANUAL_TIMER_WAKE = "com.focusmanager.android.action.MANUAL_TIMER_WAKE"

internal enum class ElapsedWakeSource(val action: String) {
    MANUAL_TIMER(ACTION_MANUAL_TIMER_WAKE), SCHEDULE_EXPIRY("com.focusmanager.android.action.SCHEDULE_EXPIRY_WAKE"),
}

/** A distinct private token per source, never per profile. No session identity or authority in an intent. */
internal class AndroidElapsedWake(
    private val context: Context,
    private val source: ElapsedWakeSource = ElapsedWakeSource.MANUAL_TIMER,
) : ElapsedWakePort {
    override fun submitBestEffort(elapsedDeadlineMillis: Long) {
        val manager = checkNotNull(context.getSystemService(AlarmManager::class.java))
        val operation = checkNotNull(pendingIntent(0))
        manager.setAndAllowWhileIdle(AlarmManager.ELAPSED_REALTIME_WAKEUP, elapsedDeadlineMillis, operation)
    }

    override fun cancel() {
        val operation = pendingIntent(PendingIntent.FLAG_NO_CREATE) ?: return
        val manager = checkNotNull(context.getSystemService(AlarmManager::class.java))
        manager.cancel(operation)
        operation.cancel()
    }

    private fun pendingIntent(flags: Int): PendingIntent? = PendingIntent.getBroadcast(
        context, 0,
        Intent(context, ManualTimerWakeReceiver::class.java).setAction(source.action),
        flags or PendingIntent.FLAG_IMMUTABLE,
    )
}

/** A wake only permits a fresh, bounded Room/clock check; never start an activity or service. */
class ManualTimerWakeReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val source = ElapsedWakeSource.entries.firstOrNull { it.action == intent.action } ?: return
        val pending = goAsync()
        CoroutineScope(Dispatchers.IO).launch {
            try {
                val app = context.applicationContext as FocusManagerApplication
                val recovery = when (source) {
                    ElapsedWakeSource.MANUAL_TIMER -> app.manualProfileTimers.beginAlarmRecovery()
                    ElapsedWakeSource.SCHEDULE_EXPIRY -> app.schedules.beginExpiryWake()
                }
                try {
                    // Bound only the receiver's wait, not a possibly blocked platform provider.
                    withTimeoutOrNull(4_000) { recovery.await() }
                } finally {
                    recovery.cancel()
                }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: RuntimeException) {
                // No retry alarm or service launch on unreadability. Existing entry routes recover.
            } finally {
                pending.finish()
            }
        }
    }
}
