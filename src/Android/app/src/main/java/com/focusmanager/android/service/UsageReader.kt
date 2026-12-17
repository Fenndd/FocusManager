package com.focusmanager.android.service

import android.app.AppOpsManager
import android.app.usage.UsageEvents.Event
import android.app.usage.UsageStatsManager
import android.content.Context
import android.os.Build
import android.os.Process
import android.os.SystemClock
import android.provider.Settings
import com.focusmanager.android.enforcement.Detection
import com.focusmanager.android.enforcement.ForegroundApp

internal fun Context.hasUsageAccess(): Boolean {
    val ops = getSystemService(AppOpsManager::class.java) ?: return false
    @Suppress("DEPRECATION")
    val mode = if (Build.VERSION.SDK_INT >= 29) {
        ops.unsafeCheckOpNoThrow(AppOpsManager.OPSTR_GET_USAGE_STATS, Process.myUid(), packageName)
    } else {
        ops.checkOpNoThrow(AppOpsManager.OPSTR_GET_USAGE_STATS, Process.myUid(), packageName)
    }
    return mode == AppOpsManager.MODE_ALLOWED
}

internal fun Context.detector(hasRules: Boolean): Detection = Detection.choose(
    hasRules, AppDetectionService.connected != null, hasUsageAccess(), Build.VERSION.SDK_INT,
    Build.VERSION.SDK_INT < 29 || Settings.canDrawOverlays(this),
)

/** Confined to a single worker. Holds only the foreground package, never a usage history. */
internal class UsageReader(context: Context) {
    private val usage = context.getSystemService(UsageStatsManager::class.java)
    private var cursor = 0L
    private val foreground = ForegroundApp()

    fun read(): String? {
        val now = System.currentTimeMillis()
        if (cursor == 0L || now < cursor) {
            foreground.clear()
            // Find the last lifecycle signal without routinely reading a whole day of events.
            // Most sessions open in FocusManager itself; one short query is enough in that case.
            val earliest = now - minOf(SystemClock.elapsedRealtime(), 86_400_000L)
            var end = now
            var window = 15_000L
            while (end > earliest) {
                val start = maxOf(earliest, end - window)
                if (fold(start, end)) break
                end = start
                window *= 8
            }
        } else {
            fold(cursor, now)
        }
        // Overlap one polling interval to tolerate late publication at a bucket boundary.
        cursor = now - 250L
        return foreground.current
    }

    // Shared integer IDs on 26-28 (MOVE_TO_FOREGROUND/BACKGROUND) and 29+ (RESUMED/PAUSED).
    @Suppress("DEPRECATION")
    private fun fold(start: Long, end: Long): Boolean {
        val events = usage?.queryEvents(start, end) ?: throw IllegalStateException("Usage unavailable")
        var observed = false
        val event = Event()
        while (events.hasNextEvent()) {
            events.getNextEvent(event)
            when (event.eventType) {
                Event.MOVE_TO_FOREGROUND -> event.packageName?.let(foreground::resume)
                Event.MOVE_TO_BACKGROUND -> event.packageName?.let(foreground::pause)
                Event.SCREEN_NON_INTERACTIVE, Event.DEVICE_SHUTDOWN -> foreground.clear()
                else -> continue
            }
            observed = true
        }
        return observed
    }
}
