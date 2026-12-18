package com.focusmanager.android.triggers.data

import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Upsert

@Entity(tableName = "session_timers")
internal data class SessionTimerRow(
    @PrimaryKey @ColumnInfo(name = "timer_id") val timerId: String,
    @ColumnInfo(name = "state_version") val stateVersion: Long,
    val generation: String,
    val protection: String,
    val phase: String,
    @ColumnInfo(name = "duration_ms") val durationMillis: Long,
    @ColumnInfo(name = "consumed_ms") val consumedMillis: Long,
    @ColumnInfo(name = "monotonic_ms") val monotonicMillis: Long?,
    @ColumnInfo(name = "boot_id") val bootId: String?,
    @ColumnInfo(name = "wall_utc") val wallUtc: String?,
    @ColumnInfo(name = "wall_trusted") val wallTrusted: Long?,
    @ColumnInfo(name = "elapsed_unverified") val elapsedUnverified: Long,
    @ColumnInfo(name = "expiry_reported") val expiryReported: Long,
)

// Do not let a cursor coerce malformed SQLite values (such as text or REAL) into clock credit.
// Keep invalid rows in the result rather than filtering them into apparently missing timers.
private const val READ_TIMER_ROWS = """
        SELECT
            CASE WHEN typeof(timer_id) = 'text' THEN timer_id END AS timerId,
            CASE WHEN typeof(state_version) = 'integer' THEN state_version END AS stateVersion,
            CASE WHEN typeof(generation) = 'text' THEN generation END AS generation,
            CASE WHEN typeof(protection) = 'text' THEN protection END AS protection,
            CASE WHEN typeof(phase) = 'text' THEN phase END AS phase,
            CASE WHEN typeof(duration_ms) = 'integer' THEN duration_ms END AS durationMillis,
            CASE WHEN typeof(consumed_ms) = 'integer' THEN consumed_ms END AS consumedMillis,
            CASE WHEN typeof(monotonic_ms) = 'integer' THEN monotonic_ms END AS monotonicMillis,
            CASE WHEN typeof(boot_id) = 'text' THEN boot_id END AS bootId,
            CASE WHEN typeof(wall_utc) = 'text' THEN wall_utc END AS wallUtc,
            CASE WHEN typeof(wall_trusted) = 'integer' THEN wall_trusted END AS wallTrusted,
            CASE WHEN typeof(elapsed_unverified) = 'integer' THEN elapsed_unverified END AS elapsedUnverified,
            CASE WHEN typeof(expiry_reported) = 'integer' THEN expiry_reported END AS expiryReported,
            CASE WHEN typeof(monotonic_ms) IN ('null', 'integer')
                AND typeof(boot_id) IN ('null', 'text')
                AND typeof(wall_utc) IN ('null', 'text')
                AND typeof(wall_trusted) IN ('null', 'integer')
                THEN 1 ELSE 0 END AS checkpointTypesValid
        FROM session_timers """

internal data class StoredSessionTimer(
    val timerId: String?,
    val stateVersion: Long?,
    val generation: String?,
    val protection: String?,
    val phase: String?,
    val durationMillis: Long?,
    val consumedMillis: Long?,
    val monotonicMillis: Long?,
    val bootId: String?,
    val wallUtc: String?,
    val wallTrusted: Long?,
    val elapsedUnverified: Long?,
    val expiryReported: Long?,
    val checkpointTypesValid: Int,
)

@Dao
internal interface SessionTimerDao {
    @Query(READ_TIMER_ROWS + "ORDER BY timer_id")
    suspend fun loadAll(): List<StoredSessionTimer>

    @Query(READ_TIMER_ROWS + "WHERE timer_id = :timerId")
    suspend fun load(timerId: String): StoredSessionTimer?

    @Insert
    suspend fun insert(row: SessionTimerRow): Long

    @Upsert
    suspend fun save(row: SessionTimerRow)

    @Query("DELETE FROM session_timers WHERE timer_id = :timerId AND generation = :generation")
    suspend fun deleteGeneration(timerId: String, generation: String): Int

    @Query("DELETE FROM session_timers WHERE timer_id = :timerId")
    suspend fun delete(timerId: String): Int
}
