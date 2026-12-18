package com.focusmanager.android.triggers.data.schedule

import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import com.focusmanager.android.triggers.core.WallClockReading
import com.focusmanager.android.triggers.core.combination.ActivationState
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek.MONDAY
import java.time.Instant
import java.time.LocalTime
import java.time.ZoneOffset
import kotlinx.coroutines.runBlocking
import org.junit.Assert.*
import org.junit.Test

class ProfileScheduleObservationSourceTest {
    @Test
    fun acceptsOnlyAvailableMatchingEpochsAndRetainsSameOccurrenceAcrossProfileRevisionChanges() {
        runBlocking {
            val window = ScheduleWindow("day", setOf(MONDAY), LocalTime.of(9, 0), LocalTime.of(10, 0))
            val current = NormalProfileScheduleDefinition("p", 3, 3, listOf(window))
            var stored: NormalProfileScheduleRead = NormalProfileScheduleRead.NotConfigured
            var clockReads = 0
            var time = ProtectedTimeReading(1_000L, "boot", WallClockReading(Instant.parse("2026-03-16T09:30:00Z")))
            val source = ProfileScheduleObservationSource("p", { stored }, ProtectedClock { clockReads++; time }) {
                ZoneOffset.UTC
            }

            assertEquals(ProfileScheduleObservation.NotConfigured, source.observe())
            stored = NormalProfileScheduleRead.Defined(current.copy(profileId = "not-p"))
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            assertEquals(0, clockReads)

            stored = NormalProfileScheduleRead.Defined(current)
            val first = source.observe() as ProfileScheduleObservation.Candidate
            assertEquals(ActivationState.ACTIVE, first.report.state)
            assertEquals(1_800_000L, first.report.remainingMillis)

            stored = NormalProfileScheduleRead.Unavailable
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            assertEquals(1, clockReads)
            time = time.copy(monotonicMillis = 61_000L, wallClock = WallClockReading(Instant.parse("2026-03-16T08:30:00Z")))
            stored = NormalProfileScheduleRead.Defined(current.copy(profileRevision = 4))
            val kept = source.observe() as ProfileScheduleObservation.Candidate
            assertEquals(first.report.occurrenceId, kept.report.occurrenceId)
            assertEquals(1_740_000L, kept.report.remainingMillis)
            assertEquals(4L, kept.profileRevision)
            assertEquals(3L, kept.definitionRevision)

            stored = NormalProfileScheduleRead.NotConfigured
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            stored = NormalProfileScheduleRead.Defined(current)
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            stored = NormalProfileScheduleRead.Defined(current.copy(profileRevision = 4, windows = emptyList()))
            assertEquals(ProfileScheduleObservation.Unavailable, source.observe())
            stored = NormalProfileScheduleRead.Defined(current.copy(profileRevision = 5, definitionRevision = 5, windows = emptyList()))
            val disabled = source.observe() as ProfileScheduleObservation.Candidate
            assertEquals(ActivationState.INACTIVE, disabled.report.state)
        }
    }
}
