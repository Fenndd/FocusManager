package com.focusmanager.android.apps

import androidx.room.ColumnInfo
import androidx.room.Entity
import androidx.room.Index
import androidx.room.PrimaryKey

/** One application rule entry identified by its exact package name (APP-002, AND-002). */
@Entity(
    tableName = "app_packages",
    indices = [Index(value = ["package_name"], unique = true)],
)
data class AppPackageEntity(
    @PrimaryKey(autoGenerate = true)
    @ColumnInfo(name = "id")
    val id: Long = 0L,
    @ColumnInfo(name = "package_name")
    val packageName: String,
)

/** Singleton row holding the application list mode ([AppListMode.storageValue]). */
@Entity(tableName = "app_rule_settings")
data class AppRuleSettingsEntity(
    @PrimaryKey
    @ColumnInfo(name = "id")
    val id: Int = SINGLETON_ID,
    @ColumnInfo(name = "mode")
    val mode: String,
) {
    companion object {
        const val SINGLETON_ID: Int = 1
    }
}

/**
 * User override for one ordinary Default Exception (APP-007), keyed by function so that the choice
 * survives a change of the resolved package. A function without a row is enabled.
 */
@Entity(tableName = "default_exception_states")
data class DefaultExceptionStateEntity(
    @PrimaryKey
    @ColumnInfo(name = "function_key")
    val functionKey: String,
    @ColumnInfo(name = "is_removed")
    val isRemoved: Boolean,
)
