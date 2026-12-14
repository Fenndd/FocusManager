package com.focusmanager.android.sites

import androidx.room.ColumnInfo
import androidx.room.Entity
import androidx.room.Index
import androidx.room.PrimaryKey

/** One normalized SITE-003 host pattern. Insertion order is preserved by [id]. */
@Entity(
    tableName = "site_patterns",
    indices = [Index(value = ["pattern"], unique = true)],
)
data class SitePatternEntity(
    @PrimaryKey(autoGenerate = true)
    @ColumnInfo(name = "id")
    val id: Long = 0L,
    @ColumnInfo(name = "pattern")
    val pattern: String,
)

/** Singleton row holding the website list mode ([SiteListMode.storageValue]). */
@Entity(tableName = "site_rule_settings")
data class SiteRuleSettingsEntity(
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
