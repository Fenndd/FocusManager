package com.focusmanager.android.triggers.data

import android.content.ContentResolver
import android.os.SystemClock
import android.provider.Settings
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant
import java.util.concurrent.CancellationException

/**
 * Local clock evidence (API 26+). elapsedRealtime includes deep sleep, but cannot identify a boot.
 * The system wall clock is adjustable; it is never evidence of protected elapsed time across boots.
 * Reads involving the Settings provider belong on a worker thread.
 */
internal class AndroidProtectedClock(
    private val elapsed: () -> Long,
    private val bootCount: () -> Int?,
    private val wall: () -> Instant,
) : ProtectedClock {
    constructor(resolver: ContentResolver) : this(
        elapsed = SystemClock::elapsedRealtime,
        bootCount = {
            try {
                Settings.Global.getInt(resolver, Settings.Global.BOOT_COUNT)
            } catch (_: Settings.SettingNotFoundException) {
                null // Do not synthesize a zero: the first actual boot can be zero.
            }
        },
        wall = Instant::now,
    )

    /** Startup needs only its existing numeric claim; don't sample any unrelated clocks. */
    fun readBootCount(): Int? = evidenceOrNull(bootCount)?.takeIf { it >= 0 }

    override fun read(): ProtectedTimeReading = ProtectedTimeReading(
        monotonicMillis = evidenceOrNull(elapsed)?.takeIf { it >= 0 },
        bootId = readBootCount()?.let { "android-boot:$it" },
        wallClock = evidenceOrNull(wall)?.let { WallClockReading(it, trusted = false) },
    )

    private inline fun <T> evidenceOrNull(read: () -> T): T? = try {
        read()
    } catch (cancelled: CancellationException) {
        throw cancelled
    } catch (_: RuntimeException) {
        null
    }
}
