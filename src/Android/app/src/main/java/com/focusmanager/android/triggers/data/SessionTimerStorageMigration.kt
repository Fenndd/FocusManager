package com.focusmanager.android.triggers.data

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** Add an empty timer table. Existing sessions are not timers and are never backfilled. */
internal object SessionTimerStorageMigration : Migration(7, 8) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `session_timers` (
                `timer_id` TEXT NOT NULL, `state_version` INTEGER NOT NULL,
                `generation` TEXT NOT NULL, `protection` TEXT NOT NULL, `phase` TEXT NOT NULL,
                `duration_ms` INTEGER NOT NULL, `consumed_ms` INTEGER NOT NULL,
                `monotonic_ms` INTEGER, `boot_id` TEXT, `wall_utc` TEXT, `wall_trusted` INTEGER,
                `elapsed_unverified` INTEGER NOT NULL, `expiry_reported` INTEGER NOT NULL,
                PRIMARY KEY(`timer_id`)
            )
        """.trimIndent())
    }
}
