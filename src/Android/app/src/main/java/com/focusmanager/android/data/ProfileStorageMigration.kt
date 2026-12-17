package com.focusmanager.android.data

import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

/** T144. An empty table is unclaimed; never seed from a preference or a legacy session. */
internal object ProfileBootClaimMigration : Migration(4, 5) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL(
            "CREATE TABLE profile_boot_claim (id INTEGER NOT NULL PRIMARY KEY, boot_count INTEGER NOT NULL)",
        )
    }
}

/**
 * T140 adds an empty profile store. Legacy rule lists, singleton session and Default Exceptions
 * overrides are intentionally neither destroyed nor imported. T141/T142 own the live cutover.
 */
internal object ProfileStorageMigration : Migration(3, 4) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL(
            """
            CREATE TABLE profiles (
                profile_id TEXT NOT NULL PRIMARY KEY, schema_version INTEGER NOT NULL,
                name TEXT NOT NULL, mode TEXT NOT NULL, sort_order INTEGER NOT NULL,
                protection_level TEXT NOT NULL, created_at_epoch_ms INTEGER NOT NULL,
                updated_at_epoch_ms INTEGER NOT NULL, revision INTEGER NOT NULL
            )
            """.trimIndent(),
        )
        db.execSQL(
            """
            CREATE TABLE profile_apps (
                profile_id TEXT NOT NULL, package_name TEXT NOT NULL,
                PRIMARY KEY(profile_id, package_name),
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """.trimIndent(),
        )
        db.execSQL(
            """
            CREATE TABLE profile_sites (
                profile_id TEXT NOT NULL, pattern TEXT NOT NULL,
                PRIMARY KEY(profile_id, pattern),
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """.trimIndent(),
        )
        db.execSQL(
            """
            CREATE TABLE active_profile_sessions (
                session_id TEXT NOT NULL PRIMARY KEY, profile_id TEXT NOT NULL,
                source TEXT NOT NULL, started_at_epoch_ms INTEGER NOT NULL,
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE RESTRICT
            )
            """.trimIndent(),
        )
        db.execSQL(
            "CREATE UNIQUE INDEX index_active_profile_sessions_profile_id_source " +
                "ON active_profile_sessions(profile_id, source)",
        )
        db.execSQL("CREATE TABLE profile_startup (id INTEGER NOT NULL PRIMARY KEY, enabled INTEGER NOT NULL, mode TEXT NOT NULL)")
        db.execSQL(
            """
            CREATE TABLE profile_startup_explicit (
                profile_id TEXT NOT NULL PRIMARY KEY, position INTEGER NOT NULL,
                FOREIGN KEY(profile_id) REFERENCES profiles(profile_id) ON UPDATE NO ACTION ON DELETE CASCADE
            )
            """.trimIndent(),
        )
    }
}
