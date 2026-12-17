package com.focusmanager.android.statistics

import java.time.DateTimeException
import java.time.DayOfWeek
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.time.ZoneOffset

internal enum class SessionOutcome { COMPLETED, ENDED_EARLY, EMERGENCY_EXIT, INTERRUPTED }
internal enum class UsageCategory { APP, WEBSITE }
internal enum class AttemptCategory { APP, WEBSITE, FOLDER, CONTENT }

/** Recorded device zone and its portable fallback, neither read from the current device here. */
internal data class RecordingZone(val id: String, val offsetMinutes: Int) {
    init {
        require(id.isNotBlank())
        require(offsetMinutes in -14 * 60..14 * 60)
    }

    fun resolve(recordedAt: Instant): ZoneId {
        val fallback = ZoneOffset.ofTotalSeconds(offsetMinutes * 60)
        val known = try {
            ZoneId.of(id)
        } catch (_: DateTimeException) {
            return fallback
        }
        return if (known.rules.getOffset(recordedAt) == fallback) known else fallback
    }

    companion object {
        fun at(zone: ZoneId, instant: Instant): RecordingZone =
            RecordingZone(zone.id, zone.rules.getOffset(instant).totalSeconds / 60)

        // Usage is already assigned a device date, so the noon offset is provenance only.
        fun onDate(zone: ZoneId, day: LocalDate): RecordingZone =
            RecordingZone(zone.id, zone.rules.getOffset(day.atTime(LocalTime.NOON)).totalSeconds / 60)
    }
}

internal data class SessionRecord(
    val sessionId: String,
    val profileId: String,
    val startedAtUtc: Instant,
    val endedAtUtc: Instant,
    val actualDurationSeconds: Int,
    val plannedDurationSeconds: Int?,
    val outcome: SessionOutcome,
    val zone: RecordingZone? = null,
)

internal data class UsageRecord(
    val date: LocalDate,
    val category: UsageCategory,
    val target: String,
    val elapsed: Duration,
    val zone: RecordingZone? = null,
)

internal data class BlockedAttemptRecord(
    val eventId: String,
    val category: AttemptCategory,
    val target: String,
    val attemptedAtUtc: Instant,
    val zone: RecordingZone? = null,
)

/** Null weekdays retire the profile; an empty set is a participating profile with no weekly rest. */
internal data class ProfileRestSchedule(
    val profileId: String,
    val effectiveDate: LocalDate,
    val weekdays: Set<DayOfWeek>?,
)

/**
 * Read-only input snapshot, with one current record per session ID. Usage rows are increments and an
 * attempt can be delivered more than once. Missing legacy stamps use the explicit query zone.
 *
 * Only an actual live reader may supply a persisted [liveProgressFloor]. This pure calculator
 * does not infer observation dates, rewrite past schedules, or perform any reads/writes itself.
 */
internal data class StatisticsData(
    val sessions: List<SessionRecord> = emptyList(),
    val usage: List<UsageRecord> = emptyList(),
    val attempts: List<BlockedAttemptRecord> = emptyList(),
    val restHistory: List<ProfileRestSchedule> = emptyList(),
    val liveProgressFloor: LocalDate? = null,
)

internal data class UsageTotal(val category: UsageCategory, val target: String, val durationSeconds: Long)

internal data class BlockedAttemptTotal(
    val category: AttemptCategory,
    val target: String,
    val count: Int,
    val lastAttemptAtUtc: Instant,
)

internal data class DayStatistics(
    val date: LocalDate,
    val focusedSeconds: Long,
    val completedSessionCount: Int,
    val endedEarlySessionCount: Int,
    val emergencyExitSessionCount: Int,
    val interruptedSessionCount: Int,
    val qualifyingDay: Boolean,
    val usage: List<UsageTotal>,
    val blockedAttempts: List<BlockedAttemptTotal>,
    val sessions: List<SessionRecord>,
)

internal data class PeriodSummary(
    val startDate: LocalDate,
    val endDate: LocalDate,
    val focusedSeconds: Long,
    val completedSessionCount: Int,
    val endedEarlySessionCount: Int,
    val qualifyingDayCount: Int,
    val usageSeconds: Long,
    val blockedAttemptCount: Int,
)

internal data class PeriodComparison(val current: PeriodSummary, val previous: PeriodSummary)

internal data class ProgressSummary(
    val asOfDate: LocalDate,
    val totalFocusedSeconds: Long,
    val completedSessionCount: Int,
    val endedEarlySessionCount: Int,
    val currentStreakDays: Int,
    val bestStreakDays: Int,
)
