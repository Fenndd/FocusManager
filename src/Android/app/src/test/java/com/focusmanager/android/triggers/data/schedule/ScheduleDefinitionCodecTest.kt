package com.focusmanager.android.triggers.data.schedule

import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek.MONDAY
import java.time.DayOfWeek.SUNDAY
import java.time.LocalTime
import org.junit.Assert.*
import org.junit.Test

class ScheduleDefinitionCodecTest {
    private val enabled = ScheduleWindow("overnight", setOf(MONDAY), LocalTime.of(22, 0), LocalTime.of(6, 0))
    private val disabled = ScheduleWindow(
        "all-day", setOf(MONDAY, SUNDAY), LocalTime.MIDNIGHT, LocalTime.MIDNIGHT, enabled = false, allDay = true,
    )

    @Test
    fun omittedEmptyAndValidDefinitionsAreDistinct() {
        assertEquals(NormalProfileScheduleRead.NotConfigured, decode(null, emptyList()))
        val empty = decode(ScheduleDefinitionHeader(1, 4, 0), emptyList()) as NormalProfileScheduleRead.Defined
        assertTrue(empty.definition.windows.isEmpty())
        val encoded = checkNotNull(ScheduleDefinitionCodec.encode(4, listOf(enabled, disabled)))
        assertEquals(65L, encoded[1].weekdayMask)
        val definition = (decode(ScheduleDefinitionHeader(1, 4, 2), encoded) as NormalProfileScheduleRead.Defined).definition
        assertEquals(NormalProfileScheduleDefinition("p", 8, 4, listOf(disabled, enabled)), definition)
    }

    @Test
    fun malformedOrPartialReadNeverLooksLikeAnEmptyDefinition() {
        val window = checkNotNull(ScheduleDefinitionCodec.encode(4, listOf(enabled))).single()
        val header = ScheduleDefinitionHeader(1, 4, 1)
        for ((badHeader, rows) in listOf(
            null to listOf(window),
            header to emptyList(),
            header.copy(version = 2L) to listOf(window),
            header.copy(revision = 9L) to listOf(window.copy(revision = 9L)),
            header.copy(windowCount = 2L) to listOf(window, window),
            header to listOf(window.copy(revision = 3L)),
            header to listOf(window.copy(weekdayMask = 128L)),
            header to listOf(window.copy(startMinute = Long.MAX_VALUE)),
            header to listOf(window.copy(enabled = 2L)),
            header to listOf(window.copy(allDay = 2L)),
            header to listOf(window.copy(endMinute = window.startMinute)),
        )) assertEquals(NormalProfileScheduleRead.Unavailable, decode(badHeader, rows))
    }

    @Test
    fun rejectedEditsCannotMakeLossyMinutesDaysOrIds() {
        for (invalid in listOf(
            enabled.copy(id = ""),
            enabled.copy(id = "a".repeat(129)),
            enabled.copy(days = emptySet()),
            enabled.copy(start = enabled.start.withSecond(2)),
            enabled.copy(end = enabled.start),
        )) assertNull(ScheduleDefinitionCodec.encode(4, listOf(invalid)))
        assertNull(ScheduleDefinitionCodec.encode(4, listOf(enabled, enabled.copy(enabled = false))))
        assertNotNull(ScheduleDefinitionCodec.encode(4, listOf(enabled.copy(id = "\uD801\uDC28".repeat(128)))))
    }

    private fun decode(header: ScheduleDefinitionHeader?, rows: List<SavedScheduleWindow>) =
        ScheduleDefinitionCodec.decode("p", 8, header, rows)
}
