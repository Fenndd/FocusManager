package com.focusmanager.android.triggers.data.schedule.activation

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

internal object ScheduleLedgerMigration : Migration(10, 11) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL(
            """
            CREATE TABLE IF NOT EXISTS profile_schedule_leases (
                profile_id TEXT NOT NULL PRIMARY KEY,
                claimed_session_uuid TEXT NOT NULL,
                live_session_id TEXT,
                codec_version INTEGER NOT NULL,
                definition_revision INTEGER NOT NULL,
                profile_revision_at_open INTEGER NOT NULL,
                occurrence_start_utc TEXT NOT NULL,
                occurrence_end_utc TEXT NOT NULL,
                opened_at_utc TEXT NOT NULL,
                zone_id TEXT NOT NULL,
                boot_id TEXT NOT NULL,
                opening_elapsed_ms INTEGER NOT NULL,
                last_checked_elapsed_ms INTEGER NOT NULL,
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE,
                FOREIGN KEY(live_session_id) REFERENCES active_profile_sessions(session_id)
                    ON UPDATE NO ACTION ON DELETE SET NULL
            )
            """.trimIndent(),
        )
        db.execSQL(
            "CREATE UNIQUE INDEX IF NOT EXISTS index_profile_schedule_leases_live_session_id " +
                "ON profile_schedule_leases(live_session_id)",
        )
        db.execSQL(
            "CREATE INDEX IF NOT EXISTS index_profile_schedule_leases_claimed_session_uuid " +
                "ON profile_schedule_leases(claimed_session_uuid)",
        )
        db.execSQL(
            """
            CREATE TABLE IF NOT EXISTS profile_schedule_terminal (
                profile_id TEXT NOT NULL,
                occurrence_start_utc TEXT NOT NULL,
                codec_version INTEGER NOT NULL,
                definition_revision INTEGER NOT NULL,
                outcome TEXT NOT NULL,
                PRIMARY KEY(profile_id, occurrence_start_utc),
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """.trimIndent(),
        )
    }
}
