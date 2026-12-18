package com.focusmanager.android.triggers.data.schedule

import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DayOfWeek
import java.time.LocalTime

/** Device-local definitions; a candidate's revisions must both be verified before an effect. */
internal data class NormalProfileScheduleDefinition(
    val profileId: String,
    val profileRevision: Long,
    val definitionRevision: Long,
    val windows: List<ScheduleWindow>,
)

internal sealed interface NormalProfileScheduleRead {
    data class Defined(val definition: NormalProfileScheduleDefinition) : NormalProfileScheduleRead
    data object NotConfigured : NormalProfileScheduleRead
    data object Unavailable : NormalProfileScheduleRead
}

internal data class ScheduleDefinitionHeader(
    val version: Long,
    val revision: Long,
    val windowCount: Long,
)

internal data class SavedScheduleWindow(
    val id: String,
    val revision: Long,
    val enabled: Long,
    val weekdayMask: Long,
    val startMinute: Long,
    val endMinute: Long,
    val allDay: Long,
)

/** Maps the versioned SQLite representation to the T150 weekly schedule contract. */
internal object ScheduleDefinitionCodec {
    const val VERSION = 1L
    private val weekdays = DayOfWeek.values()

    fun encode(revision: Long, windows: List<ScheduleWindow>): List<SavedScheduleWindow>? {
        if (revision < 1L || windows.map(ScheduleWindow::id).toSet().size != windows.size) return null
        return windows.map { window ->
            if (!validId(window.id) || window.days.isEmpty() || !wholeMinute(window.start) ||
                !wholeMinute(window.end) || (!window.allDay && window.start == window.end)
            ) return null
            SavedScheduleWindow(
                window.id,
                revision,
                if (window.enabled) 1L else 0L,
                window.days.fold(0L) { mask, day -> mask or (1L shl day.ordinal) },
                window.start.toSecondOfDay() / 60L,
                window.end.toSecondOfDay() / 60L,
                if (window.allDay) 1L else 0L,
            )
        }
    }

    fun decode(
        profileId: String,
        profileRevision: Long,
        header: ScheduleDefinitionHeader?,
        rows: List<SavedScheduleWindow>,
    ): NormalProfileScheduleRead {
        if (profileId.isEmpty() || profileRevision < 1L) return NormalProfileScheduleRead.Unavailable
        if (header == null) {
            return if (rows.isEmpty()) NormalProfileScheduleRead.NotConfigured else NormalProfileScheduleRead.Unavailable
        }
        if (header.version != VERSION || header.revision !in 1L..profileRevision ||
            header.windowCount != rows.size.toLong() || rows.map(SavedScheduleWindow::id).toSet().size != rows.size
        ) return NormalProfileScheduleRead.Unavailable

        val windows = rows.map { row ->
            if (!validId(row.id) || row.revision != header.revision ||
                row.enabled !in 0L..1L || row.allDay !in 0L..1L || row.weekdayMask !in 1L..127L ||
                row.startMinute !in 0L..1439L || row.endMinute !in 0L..1439L ||
                (row.allDay == 0L && row.startMinute == row.endMinute)
            ) return NormalProfileScheduleRead.Unavailable
            ScheduleWindow(
                row.id,
                weekdays.filterTo(linkedSetOf()) { day -> (row.weekdayMask and (1L shl day.ordinal)) != 0L },
                LocalTime.ofSecondOfDay(row.startMinute * 60L),
                LocalTime.ofSecondOfDay(row.endMinute * 60L),
                enabled = row.enabled == 1L,
                allDay = row.allDay == 1L,
            )
        }
        return NormalProfileScheduleRead.Defined(
            NormalProfileScheduleDefinition(profileId, profileRevision, header.revision, windows.sortedBy(ScheduleWindow::id)),
        )
    }

    private fun validId(id: String) = id.codePointCount(0, id.length) in 1..128
    private fun wholeMinute(value: LocalTime) = value.second == 0 && value.nano == 0
}
