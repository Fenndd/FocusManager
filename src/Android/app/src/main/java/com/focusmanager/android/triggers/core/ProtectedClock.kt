package com.focusmanager.android.triggers.core

import java.time.Duration
import java.time.Instant

/** A source must distinguish an adjustable wall clock from a separately verified reading. */
data class WallClockReading(val utc: Instant, val trusted: Boolean = false)

/**
 * One sampling of a boot-scoped, suspend-inclusive monotonic clock. Null means unavailable.
 * A boot ID must differ on each reboot. Its value is opaque and must not be synchronized.
 */
data class ProtectedTimeReading(
    val monotonicMillis: Long? = null,
    val bootId: String? = null,
    val wallClock: WallClockReading? = null,
) {
    init {
        require(bootId == null || bootId.isNotBlank())
    }
}

/** Injected time source. This module does not obtain or establish trust in a device clock. */
fun interface ProtectedClock {
    fun read(): ProtectedTimeReading
}

internal data class ElapsedCredit(val millis: Long, val unverified: Boolean)

/** C1 for timed sessions. Visibility-limited exit waits only consume the clock port, not this policy. */
internal fun timedSessionCredit(
    from: ProtectedTimeReading,
    to: ProtectedTimeReading,
    ownCheckpoint: Boolean,
): ElapsedCredit {
    val earlier = from.monotonicMillis
    val later = to.monotonicMillis
    val bothBootIds = from.bootId != null && to.bootId != null
    val sameBoot = bothBootIds && from.bootId == to.bootId
    val continuous = earlier != null && later != null &&
        (sameBoot || (!bothBootIds && ownCheckpoint))

    if (continuous && earlier != null && later != null) {
        return if (later < earlier) {
            ElapsedCredit(0, unverified = true)
        } else {
            val millis = if (earlier < 0L && later > Long.MAX_VALUE + earlier) Long.MAX_VALUE else later - earlier
            ElapsedCredit(millis, unverified = false)
        }
    }

    val oldWall = from.wallClock
    val newWall = to.wallClock
    if (oldWall?.trusted == true && newWall?.trusted == true) {
        val delta = Duration.between(oldWall.utc, newWall.utc)
        val millis = when {
            delta.isNegative -> 0L
            delta >= Duration.ofMillis(Long.MAX_VALUE) -> Long.MAX_VALUE
            else -> delta.toMillis()
        }
        return ElapsedCredit(millis, unverified = false)
    }
    return ElapsedCredit(0, unverified = true)
}
