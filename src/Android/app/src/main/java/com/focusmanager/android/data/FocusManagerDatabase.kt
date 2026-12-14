package com.focusmanager.android.data

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase
import com.focusmanager.android.sites.SitePatternEntity
import com.focusmanager.android.sites.SiteRuleDao
import com.focusmanager.android.sites.SiteRuleSettingsEntity

@Database(
    entities = [
        SessionStateEntity::class,
        SitePatternEntity::class,
        SiteRuleSettingsEntity::class,
    ],
    version = 2,
    exportSchema = true,
)
abstract class FocusManagerDatabase : RoomDatabase() {
    abstract fun sessionStateDao(): SessionStateDao

    abstract fun siteRuleDao(): SiteRuleDao

    companion object {
        const val DATABASE_NAME = "focus_manager.db"

        /** Version 1 (T009 session state) to 2 (T112 website patterns and list mode). */
        val MIGRATION_1_2: Migration = object : Migration(1, 2) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL(
                    "CREATE TABLE IF NOT EXISTS `site_patterns` (" +
                        "`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, " +
                        "`pattern` TEXT NOT NULL)",
                )
                db.execSQL(
                    "CREATE UNIQUE INDEX IF NOT EXISTS `index_site_patterns_pattern` " +
                        "ON `site_patterns` (`pattern`)",
                )
                db.execSQL(
                    "CREATE TABLE IF NOT EXISTS `site_rule_settings` (" +
                        "`id` INTEGER NOT NULL, `mode` TEXT NOT NULL, PRIMARY KEY(`id`))",
                )
            }
        }

        val MIGRATIONS: Array<Migration> = arrayOf(MIGRATION_1_2)

        fun create(context: Context, name: String = DATABASE_NAME): FocusManagerDatabase =
            Room.databaseBuilder(
                context.applicationContext,
                FocusManagerDatabase::class.java,
                name,
            ).addMigrations(*MIGRATIONS).build()

        fun createInMemory(context: Context): FocusManagerDatabase =
            Room.inMemoryDatabaseBuilder(
                context.applicationContext,
                FocusManagerDatabase::class.java,
            ).allowMainThreadQueries().build()
    }
}
