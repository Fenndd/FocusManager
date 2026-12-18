package com.focusmanager.android.triggers.data.schedule

import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Entity
import androidx.room.ForeignKey
import androidx.room.Insert
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Upsert
import com.focusmanager.android.profiles.data.ProfileRow
import kotlinx.coroutines.flow.Flow

@Entity(
    tableName = "profile_schedule_sets",
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ProfileScheduleSetRow(
    @PrimaryKey @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "format_version") val version: Long,
    @ColumnInfo(name = "definition_revision") val revision: Long,
    @ColumnInfo(name = "window_count") val windowCount: Long,
) {
    fun header() = ScheduleDefinitionHeader(version, revision, windowCount)
}

@Entity(
    tableName = "profile_schedule_windows",
    primaryKeys = ["profile_id", "window_id"],
    foreignKeys = [ForeignKey(ProfileScheduleSetRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ProfileScheduleWindowRow(
    @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "window_id") val id: String,
    @ColumnInfo(name = "definition_revision") val revision: Long,
    val enabled: Long,
    @ColumnInfo(name = "weekday_mask") val weekdayMask: Long,
    @ColumnInfo(name = "start_minute") val startMinute: Long,
    @ColumnInfo(name = "end_minute") val endMinute: Long,
    @ColumnInfo(name = "all_day") val allDay: Long,
) {
    fun window() = SavedScheduleWindow(id, revision, enabled, weekdayMask, startMinute, endMinute, allDay)
}

internal data class AuthoredScheduleEpoch(
    val profileId: String,
    val profileRevision: Long,
    val definitionRevision: Long,
    val protectionLevel: String,
)

@Dao
internal interface ScheduleDefinitionDao {
    @Query("""
        SELECT p.profile_id AS profileId, p.revision AS profileRevision,
            s.definition_revision AS definitionRevision, p.protection_level AS protectionLevel
        FROM profile_schedule_sets AS s JOIN profiles AS p ON p.profile_id = s.profile_id
        WHERE typeof(p.profile_id) = 'text' AND typeof(p.revision) = 'integer'
          AND typeof(s.definition_revision) = 'integer' AND typeof(p.protection_level) = 'text'
        ORDER BY p.profile_id
    """)
    fun observeAuthoredEpochs(): Flow<List<AuthoredScheduleEpoch>>

    @Query("SELECT profile_id FROM profile_schedule_sets WHERE typeof(profile_id) = 'text' ORDER BY profile_id")
    suspend fun definedProfileIds(): List<String>

    @Query("SELECT * FROM profile_schedule_sets WHERE profile_id = :profileId")
    suspend fun header(profileId: String): ProfileScheduleSetRow?

    @Query("SELECT * FROM profile_schedule_windows WHERE profile_id = :profileId")
    suspend fun windows(profileId: String): List<ProfileScheduleWindowRow>

    // Check within the caller's transaction, before Room can coerce or read a corrupt value.
    @Query("""
        SELECT EXISTS(SELECT 1 FROM profile_schedule_sets WHERE profile_id = :profileId AND
            (typeof(format_version) != 'integer' OR typeof(definition_revision) != 'integer'
                OR typeof(window_count) != 'integer'))
            OR EXISTS(SELECT 1 FROM profile_schedule_windows WHERE profile_id = :profileId AND
                (typeof(window_id) != 'text' OR typeof(definition_revision) != 'integer'
                    OR typeof(enabled) != 'integer' OR typeof(weekday_mask) != 'integer'
                    OR typeof(start_minute) != 'integer' OR typeof(end_minute) != 'integer'
                    OR typeof(all_day) != 'integer'))
    """)
    suspend fun hasInvalidDefinitionStorageTypes(profileId: String): Boolean

    @Query("""
        SELECT EXISTS(SELECT 1 FROM profiles WHERE profile_id = :profileId
            AND typeof(profile_id) = 'text' AND typeof(revision) = 'integer'
            AND typeof(schema_version) = 'integer' AND schema_version = :profileSchemaVersion
            AND typeof(protection_level) = 'text'
            AND typeof(mode) = 'text')
    """)
    suspend fun validOwnerStorageTypes(profileId: String, profileSchemaVersion: Int): Boolean

    @Upsert
    suspend fun writeHeader(header: ProfileScheduleSetRow)

    @Query("DELETE FROM profile_schedule_windows WHERE profile_id = :profileId")
    suspend fun clearWindows(profileId: String)

    @Insert
    suspend fun insertWindows(windows: List<ProfileScheduleWindowRow>)
}
