package com.focusmanager.android.profiles.data

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import androidx.room.Update
import androidx.room.Upsert
import kotlinx.coroutines.flow.Flow

@Dao
internal interface ProfileDao {
    @Query("SELECT * FROM profiles ORDER BY sort_order, profile_id")
    suspend fun profiles(): List<ProfileRow>

    @Query("SELECT * FROM profiles WHERE profile_id = :id")
    suspend fun profile(id: String): ProfileRow?

    @Insert
    suspend fun create(profile: ProfileRow)

    @Update
    suspend fun update(profile: ProfileRow)

    @Query("DELETE FROM profiles WHERE profile_id = :id")
    suspend fun delete(id: String)

    @Query("SELECT * FROM profile_apps ORDER BY profile_id, package_name")
    suspend fun allApps(): List<ProfileAppRow>

    @Query("SELECT package_name FROM profile_apps WHERE profile_id = :id ORDER BY package_name")
    suspend fun apps(id: String): List<String>

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun addApp(entry: ProfileAppRow): Long

    @Query("DELETE FROM profile_apps WHERE profile_id = :id AND package_name = :name")
    suspend fun removeApp(id: String, name: String): Int

    @Query("DELETE FROM profile_apps WHERE profile_id = :id")
    suspend fun clearApps(id: String)

    @Query("SELECT * FROM profile_sites ORDER BY profile_id, pattern")
    suspend fun allSites(): List<ProfileSiteRow>

    @Query("SELECT pattern FROM profile_sites WHERE profile_id = :id ORDER BY pattern")
    suspend fun sites(id: String): List<String>

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun addSite(entry: ProfileSiteRow): Long

    @Query("DELETE FROM profile_sites WHERE profile_id = :id AND pattern = :pattern")
    suspend fun removeSite(id: String, pattern: String): Int

    @Query("DELETE FROM profile_sites WHERE profile_id = :id")
    suspend fun clearSites(id: String)

    @Query("SELECT * FROM active_profile_sessions ORDER BY started_at_epoch_ms, session_id")
    suspend fun sessions(): List<ProfileSessionRow>

    @Query("SELECT DISTINCT profile_id FROM active_profile_sessions")
    suspend fun activeProfileIds(): List<String>

    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun startSession(row: ProfileSessionRow): Long

    @Query("DELETE FROM active_profile_sessions WHERE session_id = :sessionId")
    suspend fun endSession(sessionId: String): Int

    // Validate before the Room Int adapter can truncate or coerce a corrupt SQLite value.
    // No row is null; a malformed row is the distinct, non-launching sentinel -1.
    @Query(
        """
        SELECT CASE WHEN typeof(boot_count) = 'integer' AND boot_count BETWEEN 0 AND 2147483647
          THEN boot_count ELSE -1 END
        FROM profile_boot_claim WHERE id = 1
        """,
    )
    suspend fun claimedBootCount(): Int?

    @Upsert
    suspend fun setBootClaim(row: ProfileBootClaimRow)

    // Only the stored explicit opt-in value enables starts; other raw integer values are not consent.
    @Query("SELECT EXISTS (SELECT 1 FROM profile_startup WHERE id = 1 AND enabled = 1 AND mode = :mode)")
    suspend fun startupIsEnabledInMode(mode: String): Boolean

    @Query("SELECT * FROM profile_startup WHERE id = 1")
    suspend fun startup(): ProfileStartupRow?

    @Upsert
    suspend fun setStartup(row: ProfileStartupRow)

    @Query("SELECT profile_id FROM profile_startup_explicit ORDER BY position")
    suspend fun explicitIds(): List<String>

    @Query("DELETE FROM profile_startup_explicit")
    suspend fun clearExplicit()

    @Insert
    suspend fun setExplicit(rows: List<ExplicitStartupProfileRow>)

    // Room invalidates on writes to any source. The repository then reads a coherent snapshot
    // in one transaction, rather than combining possibly inconsistent row versions.
    @Query(
        """
        SELECT
            (SELECT COUNT(*) FROM profiles) +
            (SELECT COUNT(*) FROM profile_apps) +
            (SELECT COUNT(*) FROM profile_sites) +
            (SELECT COUNT(*) FROM active_profile_sessions) +
            (SELECT COUNT(*) FROM profile_startup) +
            (SELECT COUNT(*) FROM profile_startup_explicit)
        """,
    )
    fun observeChanges(): Flow<Long>
}
