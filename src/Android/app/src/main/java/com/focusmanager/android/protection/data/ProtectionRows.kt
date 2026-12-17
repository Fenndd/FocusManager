package com.focusmanager.android.protection.data

import androidx.room.ColumnInfo
import androidx.room.Dao
import androidx.room.Entity
import androidx.room.ForeignKey
import androidx.room.Insert
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Upsert
import com.focusmanager.android.profiles.data.ProfileRow
import com.focusmanager.android.profiles.data.ProfileSessionRow

@Entity(tableName = "started_with_protection",
    foreignKeys = [ForeignKey(ProfileSessionRow::class, ["session_id"], ["session_id"], onDelete = ForeignKey.CASCADE)])
internal data class StartedProtectionRow(
    @PrimaryKey @ColumnInfo(name = "session_id") val sessionId: String,
    @ColumnInfo(name = "state_version") val stateVersion: String,
    val payload: String,
) {
    override fun toString() = "StartedProtectionRow(stateVersion=<redacted>, payload=<redacted>)"
}

@Entity(tableName = "resumable_exit_waits", primaryKeys = ["session_id", "kind"],
    foreignKeys = [ForeignKey(ProfileSessionRow::class, ["session_id"], ["session_id"], onDelete = ForeignKey.CASCADE)])
internal data class ResumableWaitRow(
    @ColumnInfo(name = "session_id") val sessionId: String,
    val kind: String,
    @ColumnInfo(name = "state_version") val stateVersion: String,
    val payload: String,
)

@Entity(tableName = "emergency_exit_settings")
internal data class EmergencySettingsRow(
    @PrimaryKey val id: Int = 1,
    @ColumnInfo(name = "state_version") val stateVersion: String,
    val payload: String,
)

@Entity(tableName = "emergency_exit_uses")
internal data class EmergencyUseRow(
    @PrimaryKey @ColumnInfo(name = "device_date") val deviceDate: String,
    @ColumnInfo(name = "state_version") val stateVersion: String,
    val payload: String,
)

/** Only the local store owns these DAO methods. There is no app-facing command here. */
@Dao
internal interface ProtectionDao {
    @Query("SELECT * FROM profiles WHERE profile_id = :id AND schema_version = 1 AND typeof(revision) = 'integer' AND typeof(protection_level) = 'text' AND typeof(mode) = 'text'")
    fun profile(id: String): ProfileRow?

    @Query("SELECT * FROM active_profile_sessions WHERE session_id = :id")
    fun session(id: String): ProfileSessionRow?

    @Query("SELECT EXISTS(SELECT 1 FROM active_profile_sessions WHERE profile_id = :id)")
    fun hasSession(id: String): Boolean

    @Insert
    fun insertSession(row: ProfileSessionRow)

    @Query("""
        DELETE FROM active_profile_sessions
        WHERE session_id = :id AND profile_id = :profileId AND source = :source AND started_at_epoch_ms = :startedAt
    """)
    fun finishSelected(id: String, profileId: String, source: String, startedAt: Long): Int

    @Query("SELECT EXISTS(SELECT 1 FROM started_with_protection WHERE session_id = :id AND (typeof(state_version) != 'text' OR typeof(payload) != 'text'))")
    fun wrongStartedTypes(id: String): Boolean

    @Query("SELECT EXISTS(SELECT 1 FROM resumable_exit_waits WHERE session_id = :id AND (typeof(kind) != 'text' OR kind NOT IN ('friction', 'recovery', 'emergency') OR (kind = :kind AND (typeof(state_version) != 'text' OR typeof(payload) != 'text'))))")
    fun wrongWaitTypes(id: String, kind: String): Boolean

    @Query("SELECT EXISTS(SELECT 1 FROM emergency_exit_settings WHERE typeof(id) != 'integer' OR id != 1 OR typeof(state_version) != 'text' OR typeof(payload) != 'text')")
    fun wrongSettingsTypes(): Boolean

    @Query("SELECT EXISTS(SELECT 1 FROM emergency_exit_uses WHERE typeof(device_date) != 'text' OR typeof(state_version) != 'text' OR typeof(payload) != 'text')")
    fun wrongUseTypes(): Boolean

    @Query("SELECT * FROM started_with_protection WHERE session_id = :id")
    fun started(id: String): StartedProtectionRow?

    @Insert
    fun insertStarted(row: StartedProtectionRow)

    @Query("SELECT * FROM resumable_exit_waits WHERE session_id = :id AND kind = :kind")
    fun wait(id: String, kind: String): ResumableWaitRow?

    @Upsert
    fun putWait(row: ResumableWaitRow)

    @Query("DELETE FROM resumable_exit_waits WHERE session_id = :id AND kind = :kind")
    fun removeWait(id: String, kind: String)

    @Query("SELECT * FROM emergency_exit_settings ORDER BY id")
    fun settings(): List<EmergencySettingsRow>

    @Upsert
    fun putSettings(row: EmergencySettingsRow)

    @Query("SELECT * FROM emergency_exit_uses ORDER BY device_date")
    fun uses(): List<EmergencyUseRow>

    @Upsert
    fun putUse(row: EmergencyUseRow)
}
