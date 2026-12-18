package com.focusmanager.android.triggers.data.schedule.activation

import java.time.Instant
import org.junit.Assert.*
import org.junit.Test

class OrdinaryScheduleParticipationTest {
    private val morning = Instant.parse("2026-03-16T09:00:00Z")
    private val later = morning.plusSeconds(7 * 24 * 60 * 60L)
    private val raw = OrdinaryParticipationIdentity("p", "ordinary-a", 9L, 7L, morning.toString())

    @Test
    fun maintenanceCannotOpenAndNeitherIntentCanRetargetAnOccurrence() {
        val maintenance = ScheduleParticipationIntent.MaintainExact(morning)
        val admission = ScheduleParticipationIntent.AdmitExact(morning)
        assertFalse(maintenance.canOpen())
        assertTrue(admission.canOpen())
        for (intent in listOf(maintenance, admission)) {
            assertTrue(intent.accepts(morning.toString()))
            assertFalse(intent.accepts(later.toString()))
        }
    }

    @Test
    fun stableIdentityRetainsOrdinarySessionAndBothEpochsRatherThanMatchingByProfileAlone() {
        val key = checkNotNull(raw.keyOrNull())
        assertEquals(OrdinaryScheduleParticipationKey("p", "ordinary-a", 9L, 7L, morning), key)
        assertEquals(VisibleScheduleOpportunity("p", 7L, morning), key.opportunity())
        assertNotEquals(key, raw.copy(sessionId = "ordinary-replacement").keyOrNull())
        assertNotEquals(key, raw.copy(profileRevision = 10L).keyOrNull())
        assertNotEquals(key, raw.copy(definitionRevision = 8L).keyOrNull())
    }

    @Test
    fun malformedIdentityIsNotABackgroundMaintenanceCandidate() {
        assertNull(raw.copy(occurrenceStartUtc = "invalid").keyOrNull())
        assertNull(raw.copy(occurrenceStartUtc = "2026-03-16T09:00:00.000Z").keyOrNull())
        assertNull(raw.copy(definitionRevision = 0L).keyOrNull())
        assertNull(raw.copy(profileRevision = 6L).keyOrNull())
        assertNull(raw.copy(sessionId = "").keyOrNull())
    }
}
