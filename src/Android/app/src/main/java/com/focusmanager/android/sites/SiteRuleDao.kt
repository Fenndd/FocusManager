package com.focusmanager.android.sites

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import kotlinx.coroutines.flow.Flow

@Dao
interface SiteRuleDao {
    @Query("SELECT pattern FROM site_patterns ORDER BY id")
    fun observePatterns(): Flow<List<String>>

    @Query("SELECT pattern FROM site_patterns ORDER BY id")
    suspend fun getPatterns(): List<String>

    /** Returns the new row id, or `-1` when the pattern already exists. */
    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun insertPattern(pattern: SitePatternEntity): Long

    @Query("DELETE FROM site_patterns WHERE pattern = :pattern")
    suspend fun deletePattern(pattern: String): Int

    @Query("SELECT mode FROM site_rule_settings WHERE id = ${SiteRuleSettingsEntity.SINGLETON_ID} LIMIT 1")
    fun observeMode(): Flow<String?>

    @Query("SELECT mode FROM site_rule_settings WHERE id = ${SiteRuleSettingsEntity.SINGLETON_ID} LIMIT 1")
    suspend fun getMode(): String?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun upsertSettings(settings: SiteRuleSettingsEntity)
}
