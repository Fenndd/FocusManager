package com.focusmanager.android.triggers

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.CoalescedElapsedWake
import com.focusmanager.android.triggers.core.ElapsedWakePort
import com.focusmanager.android.triggers.core.ElapsedWakeState
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.SessionTimerEngine
import com.focusmanager.android.triggers.core.TimerRecord
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class ManualTimerAlarmTest {
    @Test
    fun coalescesUnchangedSubmissionsThenRechecksAfterDeliveryOrCancelsWhenEmpty() {
        val port = RecordingAlarm()
        val alarm = CoalescedElapsedWake(port)
        alarm.update(60_000)
        alarm.update(60_000)
        assertEquals(ElapsedWakeState.SUBMITTED_BEST_EFFORT, alarm.state.value)
        alarm.delivered()
        alarm.update(120_000)
        alarm.update(null)
        alarm.update(null)
        assertEquals(listOf(60_000L, 120_000L, null), port.calls)
        assertEquals(ElapsedWakeState.NO_ELIGIBLE_DEADLINE, alarm.state.value)
    }

    @Test
    fun faultsAreNotSubmissionSuccessNorEvidenceThatNoTimerExists() {
        val port = RecordingAlarm()
        val alarm = CoalescedElapsedWake(port)
        alarm.update(60_000)
        alarm.unavailable()
        assertEquals(listOf(60_000L), port.calls)
        assertEquals(ElapsedWakeState.UNAVAILABLE, alarm.state.value)
        port.fail = true
        alarm.update(120_000)
        assertEquals(ElapsedWakeState.UNAVAILABLE, alarm.state.value)
        port.fail = false
        alarm.update(120_000)
        assertEquals(listOf(60_000L, 120_000L), port.calls)
        assertEquals(ElapsedWakeState.SUBMITTED_BEST_EFFORT, alarm.state.value)
    }

    @Test
    fun replacementInvalidatesOldProjectionAndUnreadableIsNotAnEmptyScan() = runBlocking {
        var clock = ProtectedTimeReading(1_000, "fixture-boot")
        val store = InMemoryTimerStore()
        val engine = SessionTimerEngine(ProtectedClock { clock }, store, {})
        engine.start("normal-fixture", 60_000, ProfileProtectionLevel.NORMAL)
        clock = clock.copy(monotonicMillis = 2_000)
        val candidate = checkNotNull(engine.tickWithWakeHint().alarmCandidate)
        assertEquals(61_000L, candidate.elapsedDeadlineMillis)
        assertTrue(engine.stillHasAlarmCandidate(candidate))
        engine.remove("normal-fixture")
        engine.start("normal-fixture", 60_000, ProfileProtectionLevel.NORMAL)
        assertFalse(engine.stillHasAlarmCandidate(candidate))

        store.rows["normal-fixture"] = TimerRecord.Corrupt
        val unreadable = engine.tickWithWakeHint()
        assertTrue(unreadable.alarmEvidenceUnavailable)
        assertNull(unreadable.alarmCandidate)
        store.rows.clear()
        assertFalse(engine.tickWithWakeHint().alarmEvidenceUnavailable)
    }

    @Test
    fun neverArmsMissingOrOverflowingElapsedClockPausedProtectedOrDueCheckpoints() = runBlocking {
        var clock = ProtectedTimeReading(Long.MAX_VALUE - 3, "fixture-boot")
        val store = InMemoryTimerStore()
        val engine = SessionTimerEngine(ProtectedClock { clock }, store, {})
        engine.start("overflow", 60_000, ProfileProtectionLevel.NORMAL)
        assertTrue(engine.tickWithWakeHint().alarmEvidenceUnavailable)
        engine.remove("overflow")

        clock = ProtectedTimeReading(0, null)
        engine.start("unknown", 60_000, ProfileProtectionLevel.NORMAL)
        assertTrue(engine.tickWithWakeHint().alarmEvidenceUnavailable)
        engine.remove("unknown")

        clock = ProtectedTimeReading(0, "fixture-boot")
        engine.start("paused", 60_000, ProfileProtectionLevel.NORMAL)
        engine.pause("paused", earlyExitCheckPassed = true)
        engine.start("protected", 120_000, ProfileProtectionLevel.STRICT)
        engine.start("due", 60_000, ProfileProtectionLevel.NORMAL)
        clock = clock.copy(monotonicMillis = 60_000)
        val result = engine.tickWithWakeHint()
        assertNull(result.alarmCandidate)
        assertFalse(result.alarmEvidenceUnavailable)
    }

    @Test
    fun incompleteScheduleEvidenceNeverPostponesEarlierReceiptButCanBringItForward() {
        val port = RecordingAlarm()
        val alarm = CoalescedElapsedWake(port)
        alarm.update(20_000)
        alarm.update(30_000, incomplete = true)
        alarm.update(null, incomplete = true)
        assertEquals(listOf(20_000L), port.calls)
        alarm.update(10_000, incomplete = true)
        assertEquals(listOf(20_000L, 10_000L), port.calls)
        alarm.delivered()
        alarm.update(30_000, incomplete = true)
        alarm.update(null)
        assertEquals(listOf(20_000L, 10_000L, 30_000L, null), port.calls)
    }

    private class RecordingAlarm : ElapsedWakePort {
        val calls = mutableListOf<Long?>()
        var fail = false

        override fun submitBestEffort(elapsedDeadlineMillis: Long) {
            check(!fail) { "fixture scheduling failure" }
            calls += elapsedDeadlineMillis
        }

        override fun cancel() {
            calls.add(null)
        }
    }
}
