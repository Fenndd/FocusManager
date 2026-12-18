package com.focusmanager.android.statistics

import java.time.DayOfWeek
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZoneOffset
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class StatisticsCalendarTest {
    private val utc = ZoneOffset.UTC
    private val monday = LocalDate.parse("2026-12-14")
    private val tuesday = monday.plusDays(1)
    private val wednesday = monday.plusDays(2)
    private val thursday = monday.plusDays(3)

    @Test
    fun savedOffsetWinsForMissingOrDisagreeingZoneAndUsageDateNeverMoves() {
        val start = "2026-12-14T23:50:00Z"
        val offsetStamps = listOf(RecordingZone("Unavailable/Zone", -300), RecordingZone("Europe/Bratislava", -300))
        for (stamp in offsetStamps) {
            val session = session("session", "profile", start, zone = stamp)
            val attempt = BlockedAttemptRecord("event", AttemptCategory.APP, "synthetic.app", Instant.parse(start), stamp)
            val usage = UsageRecord(tuesday, UsageCategory.APP, "synthetic.app", Duration.ofSeconds(120), stamp)
            val data = StatisticsData(listOf(session), listOf(usage), listOf(attempt))
            val mondayStats = StatisticsCalculator.day(data, monday, ZoneId.of("Asia/Tokyo"))
            val tuesdayStats = StatisticsCalculator.day(data, tuesday, ZoneId.of("Asia/Tokyo"))
            assertEquals(900L, mondayStats.focusedSeconds)
            assertEquals(1, mondayStats.completedSessionCount)
            assertEquals(1, mondayStats.blockedAttempts.single().count)
            assertTrue(mondayStats.usage.isEmpty())
            assertEquals(120L, tuesdayStats.usage.single().durationSeconds)
            assertEquals(0L, tuesdayStats.focusedSeconds)
            assertTrue(tuesdayStats.blockedAttempts.isEmpty())
        }
    }

    @Test
    fun elapsedTimeNotWallEndPlacesCompletionAndKnownZoneFollowsDstTransition() {
        val zone = ZoneId.of("America/Sao_Paulo")
        val start = "2018-11-04T02:50:00Z" // This date started at 01:00 local.
        val stamp = RecordingZone.at(zone, Instant.parse(start))
        val record = session("gap", "profile", start, 1200, stamp)
            .copy(endedAtUtc = Instant.parse("2018-11-03T22:00:00Z"))
        val data = StatisticsData(sessions = listOf(record))
        val gapDay = LocalDate.parse("2018-11-04")
        val before = StatisticsCalculator.day(data, gapDay.minusDays(1), utc)
        val after = StatisticsCalculator.day(data, gapDay, utc)
        assertEquals(600L, before.focusedSeconds)
        assertFalse(before.qualifyingDay)
        assertEquals(600L, after.focusedSeconds)
        assertTrue(after.qualifyingDay)
        assertEquals(listOf(record), after.sessions)
    }

    @Test
    fun repeatedMidnightBelongsToEarlierInstantAndKeepsBothElapsedOccurrences() {
        val zone = ZoneId.of("America/Havana")
        val start = "2020-11-01T03:50:00Z" // Midnight first at 04:00Z, repeated at 05:00Z.
        val record = session("fold", "profile", start, 4800, RecordingZone.at(zone, Instant.parse(start)))
        val data = StatisticsData(sessions = listOf(record))
        val foldDay = LocalDate.parse("2020-11-01")
        assertEquals(600L, StatisticsCalculator.day(data, foldDay.minusDays(1), utc).focusedSeconds)
        assertEquals(4200L, StatisticsCalculator.day(data, foldDay, utc).focusedSeconds)
        assertTrue(StatisticsCalculator.day(data, foldDay, utc).qualifyingDay)
    }

    @Test
    fun midnightRollbackToYesterdayAttributesBothVisitsToEachDateWithoutDoubleCounting() {
        val zone = ZoneId.of("America/St_Johns")
        val date = LocalDate.parse("2009-11-01")
        val start = Instant.parse("2009-11-01T02:29:30Z")
        // Two entrances into Nov 1: 02:30Z (00:00 DST) and 03:30Z (00:00 standard).
        // In between, the rollback at 02:31Z goes to yesterday at 23:01.
        val record = session("first", "study", start.toString(), 3660, RecordingZone.at(zone, start))
        val overlapStart = start.plusSeconds(60)
        val overlap = session("second", "work", overlapStart.toString(), 60, RecordingZone.at(utc, overlapStart))
        val data = StatisticsData(sessions = listOf(overlap, record))

        assertEquals(90L, StatisticsCalculator.day(data, date, utc).focusedSeconds)
        assertEquals(3570L, StatisticsCalculator.day(data, date.minusDays(1), utc).focusedSeconds)
        val dayComparison = StatisticsCalculator.dayComparison(data, date, utc)
        assertEquals(90L, dayComparison.current.focusedSeconds)
        assertEquals(3570L, dayComparison.previous.focusedSeconds)
        assertEquals(3660L, StatisticsCalculator.weekComparison(data, date, utc).current.focusedSeconds)
        assertEquals(3660L, StatisticsCalculator.progress(data, date, utc).totalFocusedSeconds)
    }

    @Test
    fun twoFractionalVisitsAcrossARepeatedMidnightSumBeforeRounding() {
        val zone = ZoneId.of("America/St_Johns")
        val date = LocalDate.parse("2009-11-01")
        fun recorded(id: String, start: String) = session(id, "study", start, 1, RecordingZone.at(zone, Instant.parse(start)))
        val data = StatisticsData(sessions = listOf(
            recorded("first", "2009-11-01T02:29:59.250Z"),
            recorded("second", "2009-11-01T03:29:59.250Z"),
        ))

        assertEquals(0L, StatisticsCalculator.day(data, date, utc).focusedSeconds)
        assertEquals(1L, StatisticsCalculator.day(data, date.minusDays(1), utc).focusedSeconds)
        // Each separate day rounds down, but over the whole selected range all elapsed time is retained.
        assertEquals(2L, StatisticsCalculator.period(data, date.minusDays(1), date, utc).focusedSeconds)
    }

    @Test
    fun overlapUsesOrdinalFirstOwnerBeforeClippingAndKeepsOnlyUncoveredTail() {
        val start = "2026-12-15T00:05:00Z"
        val west = session("A-west", "first", start, 1200, RecordingZone("Unknown/West", -300))
        val east = session("a-east", "second", start, 1800, RecordingZone("Unknown/East", 300))
        // Input intentionally reversed. A sequence-sorted or clipped-first implementation miscounts.
        val data = StatisticsData(sessions = listOf(east, west))
        assertEquals(1200L, StatisticsCalculator.day(data, monday, utc).focusedSeconds)
        assertEquals(600L, StatisticsCalculator.day(data, tuesday, utc).focusedSeconds)
        assertEquals(1800L, StatisticsCalculator.progress(data, tuesday, utc).totalFocusedSeconds)
    }

    @Test
    fun twoSubsecondClipsSumBeforeRoundingAndShortSessionsDoNotPoolForStreak() {
        val atBeginning = session("beginning", "work", "2026-12-14T23:59:59.750Z", 1)
        val atEnd = session("end", "work", "2026-12-15T23:59:59.250Z", 1)
        val data = StatisticsData(sessions = listOf(atBeginning, atEnd))
        val day = StatisticsCalculator.day(data, tuesday, utc)
        assertEquals(1L, day.focusedSeconds) // Two disjoint 750 ms clips.
        assertFalse(day.qualifyingDay)
        assertEquals(2L, StatisticsCalculator.progress(data, tuesday, utc).totalFocusedSeconds)
        val short = StatisticsData(sessions = listOf(
            session("short1", "work", "2026-12-15T08:00:00Z", 600),
            session("short2", "work", "2026-12-15T09:00:00Z", 600),
        ))
        assertEquals(1200L, StatisticsCalculator.day(short, tuesday, utc).focusedSeconds)
        assertEquals(0, StatisticsCalculator.progress(short, tuesday, utc).currentStreakDays)
    }

    @Test
    fun weeklyRestUsesAllRepresentedProfilesAndNeverAddsUnqualifiedCredit() {
        val work = session("work-session", "work", "2026-12-14T08:00:00Z")
        val short = session("short", "other", "2026-12-14T09:00:00Z", 30)
            .copy(outcome = SessionOutcome.INTERRUPTED)
        val rest = ProfileRestSchedule("work", monday, setOf(DayOfWeek.TUESDAY))
        val unused = ProfileRestSchedule("unused", monday, emptySet())
        val single = StatisticsData(sessions = listOf(work), restHistory = listOf(rest, unused))
        assertEquals(1, StatisticsCalculator.progress(single, wednesday, utc).currentStreakDays)
        val conflict = single.copy(sessions = listOf(work, short))
        assertEquals(0, StatisticsCalculator.progress(conflict, wednesday, utc).currentStreakDays)
        val both = conflict.copy(restHistory = conflict.restHistory + rest.copy(profileId = "other"))
        assertEquals(1, StatisticsCalculator.progress(both, wednesday, utc).currentStreakDays)
        val qualifiesOnRest = both.copy(sessions = both.sessions + session("rest-work", "work", "2026-12-15T08:00:00Z"))
        assertEquals(2, StatisticsCalculator.progress(qualifiesOnRest, wednesday, utc).currentStreakDays)
    }

    @Test
    fun absentOrLateSchedulesCannotBackfillAndTombstoneNeverBecomesAnEmptySchedule() {
        val sessions = listOf(
            session("work", "work", "2026-12-14T08:00:00Z"),
            session("other", "retired", "2026-12-14T09:00:00Z"),
        )
        val work = ProfileRestSchedule("work", monday, setOf(DayOfWeek.TUESDAY))
        val initialTombstone = ProfileRestSchedule("retired", monday, null)
        val data = StatisticsData(sessions, restHistory = listOf(work, initialTombstone))
        assertEquals(1, StatisticsCalculator.progress(data, wednesday, utc).currentStreakDays)

        val twoChanges = data.copy(restHistory = listOf(
            initialTombstone, work, work.copy(effectiveDate = wednesday, weekdays = emptySet()),
        ))
        assertEquals(1, StatisticsCalculator.progress(twoChanges, wednesday, utc).currentStreakDays)
        assertEquals(0, StatisticsCalculator.progress(twoChanges, thursday, utc).currentStreakDays)
        val lateRest = data.copy(restHistory = listOf(initialTombstone, work.copy(effectiveDate = wednesday)))
        assertEquals(0, StatisticsCalculator.progress(lateRest, wednesday, utc).currentStreakDays)
    }

    @Test
    fun unfinishedCurrentDateOnlyResetsWhenClosedAndFutureFloorDoesNotGrowRange() {
        val data = StatisticsData(sessions = listOf(
            session("work", "work", "2026-12-14T08:00:00Z"),
            session("later", "work", "2026-12-17T08:00:00Z"),
        ))
        assertEquals(1, StatisticsCalculator.progress(data, tuesday, utc).currentStreakDays)
        val closed = data.copy(liveProgressFloor = LocalDate.MAX)
        val progress = StatisticsCalculator.progress(closed, tuesday, utc)
        assertEquals(tuesday, progress.asOfDate)
        assertEquals(0, progress.currentStreakDays)
        assertEquals(1, progress.bestStreakDays)
        assertEquals(1800L, progress.totalFocusedSeconds) // The totals, unlike the streak, cover all history.
        assertEquals(1, StatisticsCalculator.progress(closed, tuesday, utc, setOf(tuesday)).currentStreakDays)
        assertEquals(1, StatisticsCalculator.progress(closed, monday, utc).currentStreakDays)
    }

    @Test
    fun onlyExactAttemptIdsDeduplicateAndUnknownActivityIsNotSynthesized() {
        val first = BlockedAttemptRecord("first", AttemptCategory.APP, "same.target", Instant.parse("2026-12-14T08:00:00Z"))
        val second = first.copy(eventId = "second", attemptedAtUtc = first.attemptedAtUtc.plusMillis(1))
        val folder = first.copy(eventId = "folder", category = AttemptCategory.FOLDER)
        val conflictingRetry = first.copy(attemptedAtUtc = first.attemptedAtUtc.plusSeconds(24 * 3600L))
        val data = StatisticsData(attempts = listOf(first, second, folder, conflictingRetry))
        val day = StatisticsCalculator.day(data, monday, utc)
        assertEquals(listOf(AttemptCategory.APP, AttemptCategory.FOLDER), day.blockedAttempts.map { it.category })
        assertEquals(BlockedAttemptTotal(AttemptCategory.APP, "same.target", 2, second.attemptedAtUtc), day.blockedAttempts.first())
        assertTrue(day.sessions.isEmpty())
        assertTrue(day.usage.isEmpty())
        assertTrue(StatisticsCalculator.day(data, tuesday, utc).blockedAttempts.isEmpty())
    }

    private fun session(
        id: String,
        profile: String,
        start: String,
        seconds: Int = 900,
        zone: RecordingZone? = null,
    ): SessionRecord {
        val instant = Instant.parse(start)
        return SessionRecord(id, profile, instant, instant.plusSeconds(seconds.toLong()), seconds, null, SessionOutcome.COMPLETED, zone)
    }
}
