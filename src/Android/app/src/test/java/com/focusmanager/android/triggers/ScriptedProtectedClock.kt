package com.focusmanager.android.triggers

import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import java.time.Instant

/** Fake clock: a null initial boot ID stays unavailable even when the clock is rebooted. */
internal class ScriptedProtectedClock(
    bootId: String? = "boot-0",
    monotonicMillis: Long? = 0,
    wallUtc: Instant = Instant.EPOCH,
    var wallTrusted: Boolean = false,
) : ProtectedClock {
    private val bootIdAvailable = bootId != null
    private var bootCount = 0
    var bootId = bootId
        private set
    var monotonicMillis = monotonicMillis
    var wallUtc = wallUtc
    var localOffsetMillis = 0L
        private set

    override fun read() = ProtectedTimeReading(monotonicMillis, bootId, WallClockReading(wallUtc, wallTrusted))

    fun advance(millis: Long) {
        require(millis >= 0)
        jumpMonotonic(millis)
        setWallClock(millis)
    }

    fun jumpMonotonic(millis: Long) {
        monotonicMillis = monotonicMillis?.let { Math.addExact(it, millis) }
    }

    fun setWallClock(millis: Long) {
        wallUtc = wallUtc.plusMillis(millis)
    }

    fun shiftDaylightSaving(millis: Long) {
        localOffsetMillis = Math.addExact(localOffsetMillis, millis)
    }

    fun reboot(wallDeltaMillis: Long, monotonicAfterMillis: Long) {
        bootId = if (bootIdAvailable) "scripted-reboot-${++bootCount}" else null
        monotonicMillis = monotonicAfterMillis
        setWallClock(wallDeltaMillis)
    }
}
