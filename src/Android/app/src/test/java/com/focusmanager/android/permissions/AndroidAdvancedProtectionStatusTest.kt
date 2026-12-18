package com.focusmanager.android.permissions

import com.focusmanager.android.permissions.AdvancedProtectionStatus.DISABLED
import com.focusmanager.android.permissions.AdvancedProtectionStatus.ENABLED
import com.focusmanager.android.permissions.AdvancedProtectionStatus.NOT_APPLICABLE
import com.focusmanager.android.permissions.AdvancedProtectionStatus.UNKNOWN
import java.util.concurrent.CancellationException
import org.junit.Assert.assertEquals
import org.junit.Assert.assertSame
import org.junit.Assert.fail
import org.junit.Test

class AndroidAdvancedProtectionStatusTest {
    @Test
    fun constructionAndPre37ReadsDoNotProbeThePlatform() {
        for (api in listOf(26, 29, 36)) {
            val reader = AndroidAdvancedProtectionStatus(
                api,
                hasQueryPermission = { error("Must not check the grant below Android 17") },
                queryEnabled = { error("Must not query the service below Android 17") },
            )
            assertEquals(NOT_APPLICABLE, reader.read())
        }

        val reads = FakeReads()
        reads.reader(37)
        assertEquals(emptyList<Probe>(), reads.calls)
    }

    @Test
    fun missingGrantDoesNotQueryTheService() {
        val reads = FakeReads(permission = false)
        assertEquals(UNKNOWN, reads.reader(37).read())
        assertEquals(listOf(Probe.PERMISSION), reads.calls)
    }

    @Test
    fun aSuccessfulResultIsNotCachedAndAMissingServiceRemainsUnknown() {
        val reads = FakeReads(enabled = true)
        val reader = reads.reader(37)
        assertEquals(ENABLED, reader.read())
        reads.enabled = false
        assertEquals(DISABLED, reader.read())
        reads.enabled = null
        assertEquals(UNKNOWN, reader.read())
        assertEquals(List(3) { listOf(Probe.PERMISSION, Probe.STATUS) }.flatten(), reads.calls)
    }

    @Test
    fun permissionObservationFailureStopsAndServiceFailureRemainsUnknown() {
        val reads = FakeReads()
        reads.failures[Probe.PERMISSION] = SecurityException("Synthetic grant service denied access")
        assertEquals(UNKNOWN, reads.reader(37).read())
        assertEquals(listOf(Probe.PERMISSION), reads.calls)

        reads.failures.clear()
        reads.calls.clear()
        reads.failures[Probe.STATUS] = SecurityException("Synthetic binder denied access")
        assertEquals(UNKNOWN, reads.reader(37).read())
        reads.failures[Probe.STATUS] = IllegalStateException("Synthetic manager failure")
        assertEquals(UNKNOWN, reads.reader(37).read())
        assertEquals(List(2) { listOf(Probe.PERMISSION, Probe.STATUS) }.flatten(), reads.calls)
    }

    @Test
    fun cancellationIsNotConvertedToUnknown() {
        for (probe in Probe.entries) {
            val cancelled = CancellationException("Synthetic cancelled query")
            val reads = FakeReads()
            reads.failures[probe] = cancelled
            try {
                reads.reader(37).read()
                fail("Cancellation must escape the reader")
            } catch (caught: CancellationException) {
                assertSame(cancelled, caught)
                assertEquals(Probe.entries.take(probe.ordinal + 1), reads.calls)
            }
        }
    }

    private enum class Probe { PERMISSION, STATUS }

    private class FakeReads(var permission: Boolean = true, var enabled: Boolean? = null) {
        val calls = mutableListOf<Probe>()
        val failures = mutableMapOf<Probe, RuntimeException>()

        private fun <T> read(probe: Probe, sample: T): T {
            calls.add(probe)
            failures[probe]?.let { throw it }
            return sample
        }

        fun reader(api: Int) = AndroidAdvancedProtectionStatus(
            api,
            hasQueryPermission = { read(Probe.PERMISSION, permission) },
            queryEnabled = { read(Probe.STATUS, enabled) },
        )
    }
}
