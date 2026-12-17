package com.focusmanager.android.statistics

import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Upsert
import androidx.room.withTransaction
import com.focusmanager.android.data.FocusManagerDatabase
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/**
 * Statistics deliberately have no foreign key to the current profiles or runtime sessions.
 * Deleting a profile or ending a session does not delete its personal history.
 */
@Entity(tableName = "statistics_sessions")
internal data class StatisticsSessionRow(
    @PrimaryKey @ColumnInfo(name = "session_id") val sessionId: String,
    @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "started_at_utc") val startedAtUtc: String,
    @ColumnInfo(name = "ended_at_utc") val endedAtUtc: String,
    @ColumnInfo(name = "actual_seconds") val actualSeconds: Int,
    @ColumnInfo(name = "planned_seconds") val plannedSeconds: Int?,
    val outcome: String,
    @ColumnInfo(name = "zone_id") val zoneId: String,
    @ColumnInfo(name = "offset_minutes") val offsetMinutes: Int,
)

@Entity(
    tableName = "statistics_app_usage",
    primaryKeys = ["device_date", "package_name", "zone_id", "offset_minutes"],
)
internal data class StatisticsAppUsageRow(
    @ColumnInfo(name = "device_date") val date: String,
    @ColumnInfo(name = "package_name") val packageName: String,
    @ColumnInfo(name = "zone_id") val zoneId: String,
    @ColumnInfo(name = "offset_minutes") val offsetMinutes: Int,
    @ColumnInfo(name = "elapsed_ms") val elapsedMs: Long,
)

@Entity(tableName = "statistics_app_attempts")
internal data class StatisticsAppAttemptRow(
    @PrimaryKey @ColumnInfo(name = "event_id") val eventId: String,
    @ColumnInfo(name = "package_name") val packageName: String,
    @ColumnInfo(name = "attempted_at_utc") val attemptedAtUtc: String,
    @ColumnInfo(name = "zone_id") val zoneId: String,
    @ColumnInfo(name = "offset_minutes") val offsetMinutes: Int,
)

/** Only the opaque ID of a nonempty committed batch; no interval, permission or activity trace. */
@Entity(tableName = "statistics_usage_receipts")
internal data class StatisticsUsageReceiptRow(@PrimaryKey @ColumnInfo(name = "capture_id") val captureId: String)

@Dao
internal interface StatisticsDao {
    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun insertSession(row: StatisticsSessionRow): Long

    @Query(
        """UPDATE statistics_sessions SET ended_at_utc = :ended, actual_seconds = :actual,
            planned_seconds = :planned, outcome = :outcome
            WHERE session_id = :id AND profile_id = :profileId AND started_at_utc = :started""",
    )
    suspend fun updateSession(id: String, profileId: String, started: String, ended: String,
        actual: Int, planned: Int?, outcome: String): Int

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun insertAppAttempt(row: StatisticsAppAttemptRow): Long

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun insertUsageReceipt(row: StatisticsUsageReceiptRow): Long

    @Query("SELECT EXISTS(SELECT 1 FROM statistics_usage_receipts WHERE capture_id = :id)")
    suspend fun hasUsageReceipt(id: String): Boolean

    @Query(
        """SELECT elapsed_ms FROM statistics_app_usage
            WHERE device_date = :date AND package_name = :app AND zone_id = :zone AND offset_minutes = :offset""",
    )
    suspend fun usageMillis(date: String, app: String, zone: String, offset: Int): Long?

    @Upsert
    suspend fun putUsage(row: StatisticsAppUsageRow)

    @Query("SELECT * FROM statistics_sessions ORDER BY session_id")
    suspend fun sessions(): List<StatisticsSessionRow>

    @Query("SELECT * FROM statistics_app_usage ORDER BY device_date, package_name, zone_id, offset_minutes")
    suspend fun usage(): List<StatisticsAppUsageRow>

    @Query("SELECT * FROM statistics_app_attempts ORDER BY event_id")
    suspend fun attempts(): List<StatisticsAppAttemptRow>

    @Query("DELETE FROM statistics_sessions")
    suspend fun clearSessions()

    @Query("DELETE FROM statistics_app_usage")
    suspend fun clearUsage()

    @Query("DELETE FROM statistics_app_attempts")
    suspend fun clearAttempts()

    @Query("DELETE FROM statistics_usage_receipts")
    suspend fun clearUsageReceipts()
}

internal enum class SessionHistoryWrite { APPLIED, IDENTITY_CONFLICT }

internal sealed interface AppUsageWrite {
    /** Proven empty is a successful observation, distinct from unknown, denied or revoked. */
    data object CoveredEmpty : AppUsageWrite
    data object Applied : AppUsageWrite
    data object AlreadyRecorded : AppUsageWrite
    /** Work belongs to another or invalidated capture generation; do not retry under a new lease. */
    data object StaleCapture : AppUsageWrite
    data class Unavailable(val reason: UsageUnavailableReason) : AppUsageWrite
}

/**
 * An opaque lease obtained before collecting usage. In-memory identity, never persisted or refreshed
 * for work that was already started. This is separate from the observer's monotonic clock epoch.
 */
internal class StatisticsCaptureLease

/** One fence per Room database instance, shared by every StatisticsStore using that instance. */
internal class StatisticsCaptureFence {
    private val gate = Mutex()
    private var current = StatisticsCaptureLease()

    suspend fun begin(): StatisticsCaptureLease = gate.withLock { current }

    suspend fun write(
        lease: StatisticsCaptureLease,
        persist: suspend () -> AppUsageWrite,
    ): AppUsageWrite = gate.withLock {
        if (lease !== current) AppUsageWrite.StaleCapture else persist()
    }

    suspend fun clear(erase: suspend () -> Unit) = gate.withLock {
        // Fail closed on cancellation or rollback as well. A failed clear is still reported to
        // its caller; it does not reopen the previous generation or let a queued capture replay.
        current = StatisticsCaptureLease()
        erase()
    }
}

/** Local-only statistics repository. No app/service, permission, sync, or deletion UI is bound here. */
internal class StatisticsStore(private val database: FocusManagerDatabase) {
    private val dao = database.statisticsDao()

    suspend fun recordSession(
        sessionId: UUID,
        profileId: UUID,
        startedAtUtc: Instant,
        endedAtUtc: Instant,
        actualSeconds: Int,
        plannedSeconds: Int?,
        outcome: SessionOutcome,
        capturedZone: ZoneId,
    ): SessionHistoryWrite {
        require(validUuid(sessionId) && validUuid(profileId))
        require(actualSeconds >= 0 && (plannedSeconds == null || plannedSeconds >= 0))
        val stamp = RecordingZone.at(capturedZone, startedAtUtc)
        val row = StatisticsSessionRow(
            sessionId.toString(), profileId.toString(), startedAtUtc.toString(), endedAtUtc.toString(),
            actualSeconds, plannedSeconds, outcome.name, stamp.id, stamp.offsetMinutes,
        )
        return database.withTransaction {
            if (dao.insertSession(row) != -1L) return@withTransaction SessionHistoryWrite.APPLIED
            // Original start determines whether the saved zone rules agree with its offset.
            // A conflicting ID cannot change the identity/calendar or claim termination of that record.
            val changed = dao.updateSession(row.sessionId, row.profileId, row.startedAtUtc, row.endedAtUtc,
                row.actualSeconds, row.plannedSeconds, row.outcome)
            if (changed == 1) SessionHistoryWrite.APPLIED else SessionHistoryWrite.IDENTITY_CONFLICT
        }
    }

    /** True only for a new app attempt. The first delivery wins, even if a retry's payload differs. */
    suspend fun recordAppAttempt(
        eventId: UUID,
        app: StatisticsAppId,
        attemptedAtUtc: Instant,
        capturedZone: ZoneId,
    ): Boolean {
        require(validUuid(eventId))
        val stamp = RecordingZone.at(capturedZone, attemptedAtUtc)
        return dao.insertAppAttempt(StatisticsAppAttemptRow(
            eventId.toString(), app.packageName, attemptedAtUtc.toString(), stamp.id, stamp.offsetMinutes,
        )) != -1L
    }

    /** Take a lease before observing an interval; keep the same lease and capture ID for a retry. */
    suspend fun beginUsageCapture(): StatisticsCaptureLease = database.statisticsCaptureFence.begin()

    suspend fun recordUsage(lease: StatisticsCaptureLease, observation: CapturedAppUsage): AppUsageWrite {
        val result = AppUsageCollector.measure(observation)
        return database.statisticsCaptureFence.write(lease) { persistUsage(observation, result) }
    }

    private suspend fun persistUsage(observation: CapturedAppUsage, result: AppUsageMeasurement): AppUsageWrite {
        return when (result) {
            is AppUsageMeasurement.Unavailable -> AppUsageWrite.Unavailable(result.reason)
            is AppUsageMeasurement.Measured -> {
                val captureId = observation.captureId.toString()
                if (result.increments.isEmpty()) {
                    return if (dao.hasUsageReceipt(captureId)) AppUsageWrite.AlreadyRecorded else AppUsageWrite.CoveredEmpty
                }
                database.withTransaction {
                    val receipt = StatisticsUsageReceiptRow(captureId)
                    if (dao.insertUsageReceipt(receipt) == -1L) return@withTransaction AppUsageWrite.AlreadyRecorded
                    for (item in result.increments) {
                        val day = item.date.toString()
                        val pkg = item.app.packageName
                        val zone = item.zone.id
                        val offset = item.zone.offsetMinutes
                        val prior = dao.usageMillis(day, pkg, zone, offset) ?: 0L
                        dao.putUsage(StatisticsAppUsageRow(day, pkg, zone, offset, Math.addExact(prior, item.elapsedMs)))
                    }
                    AppUsageWrite.Applied
                }
            }
        }
    }

    suspend fun snapshot(): StatisticsData = database.withTransaction {
        StatisticsData(
            sessions = dao.sessions().map {
                SessionRecord(it.sessionId, it.profileId, Instant.parse(it.startedAtUtc), Instant.parse(it.endedAtUtc),
                    it.actualSeconds, it.plannedSeconds, SessionOutcome.valueOf(it.outcome),
                    RecordingZone(it.zoneId, it.offsetMinutes))
            },
            usage = dao.usage().map {
                UsageRecord(LocalDate.parse(it.date), UsageCategory.APP, it.packageName, Duration.ofMillis(it.elapsedMs),
                    RecordingZone(it.zoneId, it.offsetMinutes))
            },
            attempts = dao.attempts().map {
                BlockedAttemptRecord(it.eventId, AttemptCategory.APP, it.packageName, Instant.parse(it.attemptedAtUtc),
                    RecordingZone(it.zoneId, it.offsetMinutes))
            },
        )
    }

    /** Only call for an explicit local statistics clear. Other Room tables are not touched. */
    suspend fun clearAllLocalStatistics() = database.statisticsCaptureFence.clear {
        database.withTransaction {
            dao.clearSessions()
            dao.clearUsage()
            dao.clearAttempts()
            dao.clearUsageReceipts()
        }
    }
}
