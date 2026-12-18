package com.focusmanager.android.profiles.data

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import androidx.room.Update
import androidx.room.Upsert
import kotlinx.coroutines.flow.Flow

// The unmounted timer runtime must defer when any other raw cause exists. Future composition
// must compare actual reason identities rather than broadening this sole-owner predicate.
private const val STANDALONE_NORMAL_MANUAL = """
        SELECT s.session_id FROM active_profile_sessions AS s
        INNER JOIN profiles AS p ON p.profile_id = s.profile_id
        WHERE s.source = 'manual'
          AND p.schema_version = 1 AND p.protection_level = 'normal'
          AND p.mode IN ('allowlist', 'blocklist')
          AND NOT EXISTS (
              SELECT 1 FROM active_profile_sessions AS other
              WHERE other.profile_id = s.profile_id AND other.session_id != s.session_id
          )
          AND NOT EXISTS (
              SELECT 1 FROM profile_schedule_leases AS lease
              WHERE lease.live_session_id = s.session_id OR lease.claimed_session_uuid = s.session_id
                 OR (lease.profile_id = s.profile_id AND lease.live_session_id IS NOT NULL)
          )
    """

// Only owner/configuration changes trigger a fresh reconciliation. Elapsed/expiry writes
// invalidate the query but do not change this projection, so they cannot requeue themselves.
private const val BOUND_TIMER_WAKE_KEYS = """
        SELECT t.timer_id AS timerId, t.generation, t.duration_ms AS durationMillis,
               CASE WHEN t.phase = 'PAUSED' THEN 1 ELSE 0 END AS paused
        FROM session_timers AS t
        INNER JOIN (
    """ + STANDALONE_NORMAL_MANUAL + """
        ) AS live ON t.timer_id = :v1Prefix || live.session_id
        WHERE typeof(t.timer_id) = 'text' AND typeof(t.generation) = 'text'
          AND typeof(t.duration_ms) = 'integer' AND t.state_version = 1
        ORDER BY t.timer_id
    """

internal data class BoundTimerWakeKey(
    val timerId: String,
    val generation: String,
    val durationMillis: Long,
    val paused: Boolean,
)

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

    @Query("SELECT * FROM active_profile_sessions WHERE session_id = :sessionId")
    suspend fun session(sessionId: String): ProfileSessionRow?

    // The existing application commands create one UUID per active profile.
    @Query("""
        SELECT EXISTS(SELECT 1 FROM active_profile_sessions AS s
            WHERE s.session_id = :sessionId AND s.profile_id = :profileId
              AND typeof(s.session_id) = 'text' AND typeof(s.profile_id) = 'text'
              AND typeof(s.source) = 'text' AND s.source IN ('manual', 'autoStart')
              AND typeof(s.started_at_epoch_ms) = 'integer'
              AND NOT EXISTS(SELECT 1 FROM active_profile_sessions AS other
                 WHERE other.profile_id = s.profile_id AND other.session_id != s.session_id))
    """)
    suspend fun isExactEligibleScheduleAnchor(profileId: String, sessionId: String): Boolean

    @Query("""
        SELECT EXISTS(SELECT 1 FROM active_profile_sessions AS s
            WHERE s.session_id = :sessionId AND s.profile_id = :profileId
              AND typeof(s.session_id) = 'text' AND typeof(s.profile_id) = 'text'
              AND typeof(s.source) = 'text' AND s.source = :scheduleSource
              AND typeof(s.started_at_epoch_ms) = 'integer'
              AND NOT EXISTS(SELECT 1 FROM active_profile_sessions AS other
                 WHERE other.profile_id = s.profile_id AND other.session_id != s.session_id))
    """)
    suspend fun isExactScheduleOnlySession(profileId: String, sessionId: String, scheduleSource: String): Boolean

    @Query("SELECT EXISTS(SELECT 1 FROM active_profile_sessions WHERE session_id = :sessionId)")
    suspend fun hasRawSessionId(sessionId: String): Boolean

    @Query("""
        SELECT * FROM active_profile_sessions WHERE source = :scheduleSource
          AND typeof(session_id) = 'text' AND typeof(profile_id) = 'text'
          AND typeof(started_at_epoch_ms) = 'integer'
        ORDER BY started_at_epoch_ms, session_id
    """)
    suspend fun typedScheduleOnlyRows(scheduleSource: String): List<ProfileSessionRow>

    @Query("SELECT COUNT(*) FROM active_profile_sessions WHERE source = :scheduleSource")
    suspend fun countScheduleOnlyRows(scheduleSource: String): Int

    // Payload/version is intentionally not decoded: an unreadable reserved timer still has an owner.
    @Query("""
        SELECT EXISTS(SELECT 1 FROM session_timers
            WHERE CAST(timer_id AS TEXT) GLOB ('profile-manual/*/' || :sessionId)
               OR CAST(timer_id AS TEXT) = ('profile-manual/' || :sessionId))
    """)
    suspend fun hasRawReservedTimerForSession(sessionId: String): Boolean

    @Query(STANDALONE_NORMAL_MANUAL + " ORDER BY s.session_id")
    suspend fun standaloneNormalManualIds(): List<String>

    @Query(BOUND_TIMER_WAKE_KEYS)
    fun observeBoundTimerWakeKeys(v1Prefix: String): Flow<List<BoundTimerWakeKey>>

    @Query("SELECT EXISTS (" + STANDALONE_NORMAL_MANUAL + " AND s.session_id = :sessionId)")
    suspend fun isStandaloneNormalManual(sessionId: String): Boolean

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
