package com.focusmanager.android.statistics

import com.focusmanager.android.triggers.SharedTriggerVectorLoader
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneId
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class StatisticsAggregationVectorsTest {
    @Test
    fun verifiesEverySharedV1CaseAndExpectation() {
        val cases = SharedTriggerVectorLoader.load("statistics-aggregation.json", "statistics-aggregation")
            .getValue("cases")
        var checked = 0
        for ((id, vector) in cases) {
            val zone = ZoneId.of(vector.getString("zone"))
            val readZone = ZoneId.of(vector.optString("readZone", zone.id))
            val data = snapshot(vector.getJSONObject("input"), zone)
            val restDates = vector.optJSONArray("restDays")?.let { rest ->
                List(rest.length()) { LocalDate.parse(rest.getString(it)) }.toSet()
            }.orEmpty()
            val expectations = vector.getJSONObject("expect")
            assertTrue("$id has no expectations", expectations.length() > 0)
            for (group in expectations.keys()) {
                val entries = expectations.getJSONArray(group).objects()
                assertTrue("$id.$group is empty", entries.isNotEmpty())
                for (entry in entries) {
                    val (locator, actual) = when (group) {
                        "days" -> "date" to dayJson(StatisticsCalculator.day(data, entry.date("date"), readZone))
                        "dayComparisons" -> "date" to comparisonJson(
                            StatisticsCalculator.dayComparison(data, entry.date("date"), readZone),
                        )
                        "weekComparisons" -> "anyDay" to comparisonJson(
                            StatisticsCalculator.weekComparison(data, entry.date("anyDay"), readZone),
                        )
                        "progress" -> "asOf" to progressJson(
                            StatisticsCalculator.progress(data, entry.date("asOf"), readZone, restDates),
                        )
                        else -> error("$id: unexpected expectation group $group")
                    }
                    assertSubset("$id.$group[${entry.getString(locator)}]", entry, actual, locator)
                    checked++
                }
            }
        }
        assertTrue("All checked-in shared cases must execute", cases.size >= 21 && checked >= 39)
    }

    private fun snapshot(input: JSONObject, zone: ZoneId): StatisticsData {
        val sessions = input.getJSONArray("sessions").objects().map { row ->
            val start = row.instant("startedAtUtc")
            SessionRecord(
                row.getString("sessionId"), row.getString("profileId"), start, row.instant("endedAtUtc"),
                row.getInt("actualDurationSeconds"),
                if (row.isNull("plannedDurationSeconds")) null else row.getInt("plannedDurationSeconds"),
                when (val outcome = row.getString("outcome")) {
                    "completed" -> SessionOutcome.COMPLETED
                    "endedEarly" -> SessionOutcome.ENDED_EARLY
                    "emergencyExit" -> SessionOutcome.EMERGENCY_EXIT
                    "interrupted" -> SessionOutcome.INTERRUPTED
                    else -> error("Unknown outcome $outcome")
                },
                RecordingZone.at(zone, start),
            )
        }.associateBy { it.sessionId }.values.toList() // Shared snapshot keeps the last session write.
        val usage = input.getJSONArray("usage").objects().map { row ->
            val date = row.date("date")
            UsageRecord(
                date, enumValueOf<UsageCategory>(row.getString("category").uppercase()),
                row.getString("target"), Duration.ofSeconds(row.getLong("durationSeconds")), RecordingZone.onDate(zone, date),
            )
        }
        val attempts = input.getJSONArray("attempts").objects().map { row ->
            val instant = row.instant("attemptedAtUtc")
            BlockedAttemptRecord(
                row.getString("eventId"), enumValueOf<AttemptCategory>(row.getString("category").uppercase()),
                row.getString("target"), instant, RecordingZone.at(zone, instant),
            )
        }
        return StatisticsData(sessions, usage, attempts)
    }

    private fun JSONObject.date(key: String): LocalDate = LocalDate.parse(getString(key))
    private fun JSONObject.instant(key: String): Instant = OffsetDateTime.parse(getString(key)).toInstant()
    private fun JSONArray.objects(): List<JSONObject> = List(length()) { getJSONObject(it) }

    private fun dayJson(day: DayStatistics): JSONObject = JSONObject()
        .put("focusedSeconds", day.focusedSeconds)
        .put("completedSessionCount", day.completedSessionCount)
        .put("endedEarlySessionCount", day.endedEarlySessionCount)
        .put("emergencyExitSessionCount", day.emergencyExitSessionCount)
        .put("interruptedSessionCount", day.interruptedSessionCount)
        .put("qualifyingDay", day.qualifyingDay)
        .put("usage", JSONArray(day.usage.map { item ->
            JSONObject().put("category", item.category.name.lowercase())
                .put("target", item.target).put("durationSeconds", item.durationSeconds)
        }))
        .put("blockedAttempts", JSONArray(day.blockedAttempts.map { item ->
            JSONObject().put("category", item.category.name.lowercase())
                .put("target", item.target).put("count", item.count)
        }))

    private fun periodJson(period: PeriodSummary): JSONObject = JSONObject()
        .put("focusedSeconds", period.focusedSeconds)
        .put("completedSessionCount", period.completedSessionCount)
        .put("endedEarlySessionCount", period.endedEarlySessionCount)
        .put("qualifyingDayCount", period.qualifyingDayCount)
        .put("usageSeconds", period.usageSeconds)
        .put("blockedAttemptCount", period.blockedAttemptCount)

    private fun comparisonJson(comparison: PeriodComparison): JSONObject = JSONObject()
        .put("current", periodJson(comparison.current))
        .put("previous", periodJson(comparison.previous))

    private fun progressJson(progress: ProgressSummary): JSONObject = JSONObject()
        .put("totalFocusedSeconds", progress.totalFocusedSeconds)
        .put("completedSessionCount", progress.completedSessionCount)
        .put("endedEarlySessionCount", progress.endedEarlySessionCount)
        .put("currentStreakDays", progress.currentStreakDays)
        .put("bestStreakDays", progress.bestStreakDays)

    private fun assertSubset(path: String, expected: Any, actual: Any, topLevelLocator: String? = null) {
        when (expected) {
            is JSONObject -> {
                assertTrue("$path: expected an object", actual is JSONObject)
                actual as JSONObject
                for (key in expected.keys()) {
                    if (key == topLevelLocator || key == "note") continue
                    assertTrue("$path.$key: no such result field", actual.has(key))
                    assertSubset("$path.$key", expected.get(key), actual.get(key))
                }
            }
            is JSONArray -> {
                assertTrue("$path: expected an array", actual is JSONArray)
                actual as JSONArray
                assertEquals("$path: array length", expected.length(), actual.length())
                for (index in 0 until expected.length()) {
                    assertSubset("$path[$index]", expected.get(index), actual.get(index))
                }
            }
            is Number -> {
                assertTrue("$path: expected a number", actual is Number)
                assertEquals(path, expected.toString(), actual.toString())
            }
            else -> assertEquals(path, expected, actual)
        }
    }
}
