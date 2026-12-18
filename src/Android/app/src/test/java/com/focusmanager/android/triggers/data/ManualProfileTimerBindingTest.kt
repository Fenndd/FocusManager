package com.focusmanager.android.triggers.data

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.TimerIdentity
import com.focusmanager.android.triggers.core.TimerPhase
import com.focusmanager.android.triggers.core.TimerState
import java.util.UUID
import org.junit.Assert.*
import org.junit.Test

class ManualProfileTimerBindingTest {
    private val session = "1b52101e-70cb-4787-8cb6-177ec67dd451"
    private val generation = UUID.fromString("ffd2c394-0d5f-45db-bd29-b818569905db")

    @Test
    fun keyRoundTripsCanonicalRfc4122V4SessionIdWithoutRedefiningIt() {
        val key = ManualProfileTimerBinding.timerId(session)
        assertEquals("profile-manual/v1/1b52101e-70cb-4787-8cb6-177ec67dd451", key)
        assertEquals(session, ManualProfileTimerBinding.sessionId(checkNotNull(key)))
        assertNull(ManualProfileTimerBinding.sessionId(session))
    }

    @Test
    fun malformedKeysStayReservedButNeverIdentifyAProfileSession() {
        val invalidSuffixes = listOf(
            "", session.uppercase(), "1-1-4000-8000-1", "1b52101e-70cb-1787-8cb6-177ec67dd451",
            "1b52101e-70cb-4787-7cb6-177ec67dd451", " $session", "$session/other",
        )
        for (invalid in invalidSuffixes) {
            assertNull(ManualProfileTimerBinding.timerId(invalid))
            assertTrue(ManualProfileTimerBinding.reserves("profile-manual/v1/$invalid"))
            assertNull(ManualProfileTimerBinding.sessionId("profile-manual/v1/$invalid"))
        }
        assertTrue(ManualProfileTimerBinding.reserves("profile-manual/v10/$session"))
        assertNull(ManualProfileTimerBinding.sessionId("profile-manual/v10/$session"))
    }

    @Test
    fun bindingRecognizesOnlyNormalCheckpointsWithValidGeneration() {
        val state = TimerState(
            TimerIdentity(checkNotNull(ManualProfileTimerBinding.timerId(session)), generation),
            ProfileProtectionLevel.NORMAL, TimerPhase.RUNNING, 60_000, 0, ProtectedTimeReading(),
        )
        assertTrue(ManualProfileTimerBinding.isNormalCheckpoint(state))
        assertFalse(ManualProfileTimerBinding.isNormalCheckpoint(state.copy(protection = ProfileProtectionLevel.STRICT)))
        assertFalse(ManualProfileTimerBinding.isNormalCheckpoint(state.copy(identity = state.identity.copy(generation = UUID(0, 0)))))
        assertFalse(ManualProfileTimerBinding.isNormalCheckpoint(state.copy(identity = state.identity.copy(timerId = session))))
    }
}
