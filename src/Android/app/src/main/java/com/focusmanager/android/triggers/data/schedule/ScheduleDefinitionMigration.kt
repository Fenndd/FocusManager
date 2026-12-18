package com.focusmanager.android.triggers.data.schedule

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** Add empty local definition tables. Existing profiles, rules and sessions are not backfilled. */
internal object ScheduleDefinitionMigration : Migration(9, 10) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS profile_schedule_sets (
                profile_id TEXT NOT NULL, format_version INTEGER NOT NULL,
                definition_revision INTEGER NOT NULL, window_count INTEGER NOT NULL,
                PRIMARY KEY(profile_id),
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS profile_schedule_windows (
                profile_id TEXT NOT NULL, window_id TEXT NOT NULL, definition_revision INTEGER NOT NULL,
                enabled INTEGER NOT NULL, weekday_mask INTEGER NOT NULL, start_minute INTEGER NOT NULL,
                end_minute INTEGER NOT NULL, all_day INTEGER NOT NULL,
                PRIMARY KEY(profile_id, window_id),
                FOREIGN KEY(profile_id) REFERENCES profile_schedule_sets(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
        """.trimIndent())
    }
}
