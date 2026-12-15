package com.focusmanager.android.apps

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import kotlinx.coroutines.flow.Flow

@Dao
interface AppRuleDao {
    @Query("SELECT package_name FROM app_packages ORDER BY id")
    fun observePackages(): Flow<List<String>>

    @Query("SELECT package_name FROM app_packages ORDER BY id")
    suspend fun getPackages(): List<String>

    /** Returns the new row id, or `-1` when the package already exists. */
    @Insert(onConflict = OnConflictStrategy.IGNORE)
    suspend fun insertPackage(entry: AppPackageEntity): Long

    @Query("DELETE FROM app_packages WHERE package_name = :packageName")
    suspend fun deletePackage(packageName: String): Int

    @Query("SELECT mode FROM app_rule_settings WHERE id = ${AppRuleSettingsEntity.SINGLETON_ID} LIMIT 1")
    fun observeMode(): Flow<String?>

    @Query("SELECT mode FROM app_rule_settings WHERE id = ${AppRuleSettingsEntity.SINGLETON_ID} LIMIT 1")
    suspend fun getMode(): String?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun upsertSettings(settings: AppRuleSettingsEntity)

    @Query("SELECT * FROM default_exception_states")
    fun observeDefaultExceptionStates(): Flow<List<DefaultExceptionStateEntity>>

    @Query("SELECT * FROM default_exception_states")
    suspend fun getDefaultExceptionStates(): List<DefaultExceptionStateEntity>

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun upsertDefaultExceptionState(state: DefaultExceptionStateEntity)
}
