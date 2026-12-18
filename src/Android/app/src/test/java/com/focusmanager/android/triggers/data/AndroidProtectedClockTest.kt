package com.focusmanager.android.triggers.data

import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.timedSessionCredit
import java.time.Instant
import java.util.concurrent.CancellationException
import org.junit.Assert.*
import org.junit.Test

class AndroidProtectedClockTest {
    @Test
    fun startupReadsOnlyBootCountAndKeepsRealZeroDistinctFromUnavailable() {
        var count: Int? = 0
        val clock = AndroidProtectedClock({ throw AssertionError("unexpected elapsed read") }, { count }, { throw AssertionError("unexpected wall read") })
        assertEquals(0, clock.readBootCount())
        count = -1
        assertNull(clock.readBootCount())
        count = null
        assertNull(clock.readBootCount())
    }

    @Test
    fun sameBootUsesElapsedEvenIfWallRewindsAndRebootCannotSpendAdjustableWallTime() {
        var boot = 0
        var elapsed = 40L
        var wall = Instant.parse("2026-01-03T00:00:00Z")
        val clock = AndroidProtectedClock({ elapsed }, { boot }, { wall })
        val first = clock.read()
        elapsed = 140
        wall = Instant.EPOCH
        val same = clock.read()
        assertEquals(WallClockReading(wall, trusted = false), same.wallClock)
        assertEquals(100L, timedSessionCredit(first, same, ownCheckpoint = false).millis)
        assertFalse(timedSessionCredit(first, same, ownCheckpoint = false).unverified)

        boot++
        elapsed = 200
        wall = wall.plusSeconds(10_000_000L)
        val next = clock.read()
        assertNotEquals(first.bootId, next.bootId)
        val credit = timedSessionCredit(same, next, ownCheckpoint = true)
        assertEquals(0L, credit.millis)
        assertTrue(credit.unverified)
    }

    @Test
    fun sourcesFailIndependentlyAndNeverInventTrust() {
        val noBoot = AndroidProtectedClock({ 9 }, { throw SecurityException() }, { Instant.EPOCH }).read()
        assertEquals(ProtectedTimeReading(9, null, WallClockReading(Instant.EPOCH, trusted = false)), noBoot)
        val noTime = AndroidProtectedClock({ -1L }, { 7 }, { throw IllegalStateException() }).read()
        assertNull(noTime.wallClock)
        assertNull(noTime.monotonicMillis)
        assertNotNull(noTime.bootId)
        val failing = AndroidProtectedClock({ throw IllegalStateException() }, { null }, { throw IllegalArgumentException() }).read()
        assertEquals(ProtectedTimeReading(), failing)
    }

    @Test
    fun verificationInsideAdmittedProcessReusesBootWithoutCallingAProvider() {
        val clock = AndroidProtectedClock({ 99L }, { throw AssertionError("unexpected Settings provider read") }, { Instant.EPOCH })
        assertEquals(
            ProtectedTimeReading(99L, "android-boot:7", WallClockReading(Instant.EPOCH, trusted = false)),
            clock.readInVerifiedProcessBoot(7),
        )
        assertNull(clock.readInVerifiedProcessBoot(-1).bootId)
    }

    @Test(expected = CancellationException::class)
    fun cancelledClockReadIsNotMissingEvidence() {
        AndroidProtectedClock({ 1L }, { throw CancellationException() }, { Instant.EPOCH }).read()
    }
}
