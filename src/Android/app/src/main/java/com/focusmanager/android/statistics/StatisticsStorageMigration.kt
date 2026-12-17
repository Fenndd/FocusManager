package com.focusmanager.android.statistics

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** Add new local statistics tables, without backfilling or modifying any version 6 rows. */
internal object StatisticsStorageMigration : Migration(6, 7) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `statistics_sessions` (
                `session_id` TEXT NOT NULL, `profile_id` TEXT NOT NULL,
                `started_at_utc` TEXT NOT NULL, `ended_at_utc` TEXT NOT NULL,
                `actual_seconds` INTEGER NOT NULL, `planned_seconds` INTEGER, `outcome` TEXT NOT NULL,
                `zone_id` TEXT NOT NULL, `offset_minutes` INTEGER NOT NULL, PRIMARY KEY(`session_id`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `statistics_app_usage` (
                `device_date` TEXT NOT NULL, `package_name` TEXT NOT NULL,
                `zone_id` TEXT NOT NULL, `offset_minutes` INTEGER NOT NULL, `elapsed_ms` INTEGER NOT NULL,
                PRIMARY KEY(`device_date`, `package_name`, `zone_id`, `offset_minutes`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `statistics_app_attempts` (
                `event_id` TEXT NOT NULL, `package_name` TEXT NOT NULL, `attempted_at_utc` TEXT NOT NULL,
                `zone_id` TEXT NOT NULL, `offset_minutes` INTEGER NOT NULL, PRIMARY KEY(`event_id`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `statistics_usage_receipts` (
                `capture_id` TEXT NOT NULL, PRIMARY KEY(`capture_id`)
            )
        """.trimIndent())
    }
}
