package com.focusmanager.android.data

import android.content.Context
import androidx.room.Database
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase
import com.focusmanager.android.apps.AppPackageEntity
import com.focusmanager.android.apps.AppRuleDao
import com.focusmanager.android.apps.AppRuleSettingsEntity
import com.focusmanager.android.apps.DefaultExceptionStateEntity
import com.focusmanager.android.profiles.data.ExplicitStartupProfileRow
import com.focusmanager.android.profiles.data.ProfileAppRow
import com.focusmanager.android.profiles.data.ProfileBootClaimRow
import com.focusmanager.android.profiles.data.ProfileDao
import com.focusmanager.android.profiles.data.ProfileRow
import com.focusmanager.android.profiles.data.ProfileSessionRow
import com.focusmanager.android.profiles.data.ProfileSiteRow
import com.focusmanager.android.profiles.data.ProfileStartupRow
import com.focusmanager.android.protection.data.EmergencySettingsRow
import com.focusmanager.android.protection.data.EmergencyUseRow
import com.focusmanager.android.protection.data.ProtectionDao
import com.focusmanager.android.protection.data.ProtectionStorageMigration
import com.focusmanager.android.protection.data.ResumableWaitRow
import com.focusmanager.android.protection.data.StartedProtectionRow
import com.focusmanager.android.sites.SitePatternEntity
import com.focusmanager.android.sites.SiteRuleDao
import com.focusmanager.android.sites.SiteRuleSettingsEntity
import com.focusmanager.android.statistics.StatisticsAppAttemptRow
import com.focusmanager.android.statistics.StatisticsAppUsageRow
import com.focusmanager.android.statistics.StatisticsCaptureFence
import com.focusmanager.android.statistics.StatisticsDao
import com.focusmanager.android.statistics.StatisticsSessionRow
import com.focusmanager.android.statistics.StatisticsStorageMigration
import com.focusmanager.android.statistics.StatisticsUsageReceiptRow
import com.focusmanager.android.triggers.data.LaunchLedgerCountRow
import com.focusmanager.android.triggers.data.LaunchLedgerReceiptRow
import com.focusmanager.android.triggers.data.LimitLedgerStorageMigration
import com.focusmanager.android.triggers.data.UsageLedgerSpanRow
import com.focusmanager.android.triggers.data.SessionTimerDao
import com.focusmanager.android.triggers.data.SessionTimerRow
import com.focusmanager.android.triggers.data.SessionTimerStorageMigration
import com.focusmanager.android.triggers.data.schedule.ProfileScheduleSetRow
import com.focusmanager.android.triggers.data.schedule.ProfileScheduleWindowRow
import com.focusmanager.android.triggers.data.schedule.ScheduleDefinitionDao
import com.focusmanager.android.triggers.data.schedule.ScheduleDefinitionMigration

import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLeaseRow
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLedgerDao
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleLedgerMigration
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleTerminalRow

@Database(
    entities = [
        ScheduleLeaseRow::class,
        ScheduleTerminalRow::class,
        SessionStateEntity::class,
        SitePatternEntity::class,
        SiteRuleSettingsEntity::class,
        AppPackageEntity::class,
        AppRuleSettingsEntity::class,
        DefaultExceptionStateEntity::class,
        ProfileRow::class,
        ProfileAppRow::class,
        ProfileSiteRow::class,
        ProfileSessionRow::class,
        ProfileStartupRow::class,
        ExplicitStartupProfileRow::class,
        StartedProtectionRow::class,
        ResumableWaitRow::class,
        EmergencySettingsRow::class,
        EmergencyUseRow::class,
        ProfileBootClaimRow::class,
        StatisticsSessionRow::class,
        StatisticsAppUsageRow::class,
        StatisticsAppAttemptRow::class,
        StatisticsUsageReceiptRow::class,
        SessionTimerRow::class,
        UsageLedgerSpanRow::class,
        LaunchLedgerCountRow::class,
        LaunchLedgerReceiptRow::class,
        ProfileScheduleSetRow::class,
        ProfileScheduleWindowRow::class,
    ],
    version = 11,
    exportSchema = true,
)
abstract class FocusManagerDatabase : RoomDatabase() {
    abstract fun sessionStateDao(): SessionStateDao

    abstract fun siteRuleDao(): SiteRuleDao

    abstract fun appRuleDao(): AppRuleDao

    internal abstract fun profileDao(): ProfileDao

    internal abstract fun scheduleLedgerDao(): ScheduleLedgerDao

    internal abstract fun protectionDao(): ProtectionDao

    internal abstract fun statisticsDao(): StatisticsDao

    internal val statisticsCaptureFence = StatisticsCaptureFence()

    internal abstract fun sessionTimerDao(): SessionTimerDao

    internal abstract fun scheduleDefinitionDao(): ScheduleDefinitionDao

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

        /** Version 2 to 3 (T110 application package rules, list mode and Default Exception states). */
        val MIGRATION_2_3: Migration = object : Migration(2, 3) {
            override fun migrate(db: SupportSQLiteDatabase) {
                db.execSQL(
                    "CREATE TABLE IF NOT EXISTS `app_packages` (" +
                        "`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, " +
                        "`package_name` TEXT NOT NULL)",
                )
                db.execSQL(
                    "CREATE UNIQUE INDEX IF NOT EXISTS `index_app_packages_package_name` " +
                        "ON `app_packages` (`package_name`)",
                )
                db.execSQL(
                    "CREATE TABLE IF NOT EXISTS `app_rule_settings` (" +
                        "`id` INTEGER NOT NULL, `mode` TEXT NOT NULL, PRIMARY KEY(`id`))",
                )
                db.execSQL(
                    "CREATE TABLE IF NOT EXISTS `default_exception_states` (" +
                        "`function_key` TEXT NOT NULL, `is_removed` INTEGER NOT NULL, " +
                        "PRIMARY KEY(`function_key`))",
                )
            }
        }

        val MIGRATIONS: Array<Migration> = arrayOf(
            MIGRATION_1_2, MIGRATION_2_3, ProfileStorageMigration, ProfileBootClaimMigration, ProtectionStorageMigration,
            StatisticsStorageMigration, SessionTimerStorageMigration, LimitLedgerStorageMigration,
            ScheduleDefinitionMigration, ScheduleLedgerMigration,
        )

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
