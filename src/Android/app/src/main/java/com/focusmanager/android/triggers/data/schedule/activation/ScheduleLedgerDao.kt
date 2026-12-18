package com.focusmanager.android.triggers.data.schedule.activation

import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Entity
import androidx.room.ForeignKey
import androidx.room.Index
import androidx.room.Insert
import androidx.room.PrimaryKey
import androidx.room.Query
import com.focusmanager.android.profiles.data.ProfileRow
import com.focusmanager.android.profiles.data.ProfileSessionRow
import kotlinx.coroutines.flow.Flow

internal const val SCHEDULE_LEASE_CODEC_VERSION = 1L
internal const val SCHEDULE_TERMINAL_COMPLETED = "completed"
internal const val SCHEDULE_TERMINAL_SUPPRESSED = "suppressed"

@Entity(
    tableName = "profile_schedule_leases",
    foreignKeys = [
        ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE),
        ForeignKey(ProfileSessionRow::class, ["session_id"], ["live_session_id"], onDelete = ForeignKey.SET_NULL),
    ],
    indices = [Index(value = ["live_session_id"], unique = true), Index(value = ["claimed_session_uuid"])],
)
internal data class ScheduleLeaseRow(
    @PrimaryKey @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "claimed_session_uuid") val claimedSessionUuid: String,
    @ColumnInfo(name = "live_session_id") val liveSessionId: String?,
    @ColumnInfo(name = "codec_version") val codecVersion: Long,
    @ColumnInfo(name = "definition_revision") val definitionRevision: Long,
    @ColumnInfo(name = "profile_revision_at_open") val profileRevisionAtOpen: Long,
    @ColumnInfo(name = "occurrence_start_utc") val occurrenceStartUtc: String,
    @ColumnInfo(name = "occurrence_end_utc") val occurrenceEndUtc: String,
    @ColumnInfo(name = "opened_at_utc") val openedAtUtc: String,
    @ColumnInfo(name = "zone_id") val zoneId: String,
    @ColumnInfo(name = "boot_id") val bootId: String,
    @ColumnInfo(name = "opening_elapsed_ms") val openingElapsedMillis: Long,
    @ColumnInfo(name = "last_checked_elapsed_ms") val lastCheckedElapsedMillis: Long,
) {
    fun boundClock(expectedProfileId: String, expectedSessionId: String): FiniteScheduleLeaseClock? =
        boundClock(expectedProfileId, expectedSessionId, allowExtended = false)

    /** Only after checking the exact standalone Normal schedule session anchor and revisions. */
    fun boundScheduleOnlyClock(expectedProfileId: String, expectedSessionId: String): FiniteScheduleLeaseClock? =
        boundClock(expectedProfileId, expectedSessionId, allowExtended = true)

    private fun boundClock(
        expectedProfileId: String,
        expectedSessionId: String,
        allowExtended: Boolean,
    ): FiniteScheduleLeaseClock? {
        if (profileId != expectedProfileId || claimedSessionUuid != expectedSessionId ||
            liveSessionId != expectedSessionId || definitionRevision < 1L || profileRevisionAtOpen < definitionRevision
        ) return null
        val format = when {
            codecVersion == SCHEDULE_LEASE_CODEC_VERSION -> ScheduleLeaseFormat.V1
            allowExtended && codecVersion == ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2.codecVersion ->
                ScheduleLeaseFormat.EXTENDED_SCHEDULE_ONLY_V2
            else -> return null
        }
        return FiniteScheduleLeaseClock.fromStored(
            occurrenceStartUtc, occurrenceEndUtc, openedAtUtc, zoneId, bootId, openingElapsedMillis,
            lastCheckedElapsedMillis, format,
        )
    }

    // The terminal record's format and suppression key did not change.
    fun terminal(outcome: String) = ScheduleTerminalRow(
        profileId, occurrenceStartUtc, SCHEDULE_LEASE_CODEC_VERSION, definitionRevision, outcome,
    )
}

@Entity(
    tableName = "profile_schedule_terminal",
    primaryKeys = ["profile_id", "occurrence_start_utc"],
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ScheduleTerminalRow(
    @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "occurrence_start_utc") val occurrenceStartUtc: String,
    @ColumnInfo(name = "codec_version") val codecVersion: Long,
    @ColumnInfo(name = "definition_revision") val definitionRevision: Long,
    val outcome: String,
)

private const val CLAIM_SCOPE = """
    profile_id = :profileId OR live_session_id = :sessionId OR claimed_session_uuid = :sessionId
"""

@Dao
internal interface ScheduleLedgerDao {
    /** Stable identity only. Updating an elapsed checkpoint must not queue another tick. */
    @Query("""
        SELECT l.profile_id AS profileId, l.live_session_id AS sessionId,
            l.profile_revision_at_open AS profileRevision, l.definition_revision AS definitionRevision,
            l.occurrence_start_utc AS occurrenceStartUtc
        FROM profile_schedule_leases l
        INNER JOIN active_profile_sessions s ON s.session_id = l.live_session_id AND s.profile_id = l.profile_id
        WHERE l.claimed_session_uuid = s.session_id AND s.source IN ('manual', 'autoStart')
            AND typeof(l.profile_id) = 'text' AND typeof(l.live_session_id) = 'text'
            AND typeof(l.profile_revision_at_open) = 'integer' AND typeof(l.definition_revision) = 'integer'
            AND typeof(l.occurrence_start_utc) = 'text'
        ORDER BY l.profile_id, l.live_session_id
    """)
    fun observeOrdinaryParticipationIdentities(): Flow<List<OrdinaryParticipationIdentity>>

    @Query("SELECT * FROM profile_schedule_leases WHERE " + CLAIM_SCOPE)
    suspend fun leases(profileId: String, sessionId: String): List<ScheduleLeaseRow>

    // A corrupted custom SQLite value must not be coerced into a valid v1 owned checkpoint.
    @Query(
        """
        SELECT EXISTS(SELECT 1 FROM profile_schedule_leases WHERE (
        """ + CLAIM_SCOPE + """
        ) AND (
            typeof(profile_id) != 'text' OR typeof(claimed_session_uuid) != 'text'
            OR typeof(live_session_id) NOT IN ('null', 'text')
            OR typeof(codec_version) != 'integer' OR typeof(definition_revision) != 'integer'
            OR typeof(profile_revision_at_open) != 'integer' OR typeof(occurrence_start_utc) != 'text'
            OR typeof(occurrence_end_utc) != 'text' OR typeof(opened_at_utc) != 'text'
            OR typeof(zone_id) != 'text' OR typeof(boot_id) != 'text'
            OR typeof(opening_elapsed_ms) != 'integer' OR typeof(last_checked_elapsed_ms) != 'integer'
        ))
        """,
    )
    suspend fun hasMalformedLeaseStorage(profileId: String, sessionId: String): Boolean

    // A terminal hit is never overwritten, even if its payload is unreadable.
    @Query("""
        SELECT EXISTS(SELECT 1 FROM profile_schedule_terminal
            WHERE profile_id = :profileId AND occurrence_start_utc = :startUtc)
    """)
    suspend fun hasTerminal(profileId: String, startUtc: String): Boolean

    @Insert
    suspend fun insertLease(row: ScheduleLeaseRow)

    @Insert
    suspend fun insertTerminal(row: ScheduleTerminalRow)

    @Query("""
        UPDATE profile_schedule_leases SET last_checked_elapsed_ms = :nextElapsedMillis
        WHERE profile_id = :profileId AND live_session_id = :sessionId AND claimed_session_uuid = :sessionId
          AND occurrence_start_utc = :startUtc AND last_checked_elapsed_ms = :previousElapsedMillis
    """)
    suspend fun advance(
        profileId: String,
        sessionId: String,
        startUtc: String,
        previousElapsedMillis: Long,
        nextElapsedMillis: Long,
    ): Int

    @Query("""
        DELETE FROM profile_schedule_leases
        WHERE profile_id = :profileId AND live_session_id = :sessionId AND claimed_session_uuid = :sessionId
          AND occurrence_start_utc = :startUtc AND definition_revision = :definitionRevision
    """)
    suspend fun deleteBoundLease(profileId: String, sessionId: String, startUtc: String, definitionRevision: Long): Int
}
