package com.focusmanager.android.protection.data

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** Add local-only protection storage without synthesizing state for retained sessions. */
internal object ProtectionStorageMigration : Migration(5, 6) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `started_with_protection` (
                `session_id` TEXT NOT NULL, `state_version` TEXT NOT NULL, `payload` TEXT NOT NULL,
                PRIMARY KEY(`session_id`),
                FOREIGN KEY(`session_id`) REFERENCES `active_profile_sessions`(`session_id`) ON UPDATE NO ACTION ON DELETE CASCADE
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `resumable_exit_waits` (
                `session_id` TEXT NOT NULL, `kind` TEXT NOT NULL, `state_version` TEXT NOT NULL, `payload` TEXT NOT NULL,
                PRIMARY KEY(`session_id`, `kind`),
                FOREIGN KEY(`session_id`) REFERENCES `active_profile_sessions`(`session_id`) ON UPDATE NO ACTION ON DELETE CASCADE
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `emergency_exit_settings` (
                `id` INTEGER NOT NULL, `state_version` TEXT NOT NULL, `payload` TEXT NOT NULL, PRIMARY KEY(`id`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `emergency_exit_uses` (
                `device_date` TEXT NOT NULL, `state_version` TEXT NOT NULL, `payload` TEXT NOT NULL, PRIMARY KEY(`device_date`)
            )
        """.trimIndent())
    }
}
