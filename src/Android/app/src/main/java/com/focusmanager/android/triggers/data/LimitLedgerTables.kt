package com.focusmanager.android.triggers.data

import androidx.room.ColumnInfo
import androidx.room.Entity
import androidx.room.Index
import androidx.room.PrimaryKey
import androidx.room.migration.Migration
import androidx.sqlite.db.SupportSQLiteDatabase

@Entity(
    tableName = "limit_usage_spans",
    primaryKeys = ["target_kind", "target_id", "boot_id", "start_ms"],
    indices = [Index(value = ["target_kind", "target_id", "device_day"])],
)
internal class UsageLedgerSpanRow(
    @ColumnInfo(name = "target_kind") val targetKind: String,
    @ColumnInfo(name = "target_id") val targetId: String,
    @ColumnInfo(name = "boot_id") val bootId: String,
    @ColumnInfo(name = "start_ms") val startMillis: Long,
    @ColumnInfo(name = "end_ms") val endMillis: Long,
    @ColumnInfo(name = "device_day") val deviceDay: Long,
    @ColumnInfo(name = "state_version") val stateVersion: Long,
)

@Entity(tableName = "limit_launch_counts", primaryKeys = ["app_id", "device_day"])
internal class LaunchLedgerCountRow(
    @ColumnInfo(name = "app_id") val appId: String,
    @ColumnInfo(name = "device_day") val deviceDay: Long,
    @ColumnInfo(name = "state_version") val stateVersion: Long,
    val launches: Long,
    val denied: Long,
)

@Entity(tableName = "limit_launch_receipts")
internal class LaunchLedgerReceiptRow(
    @PrimaryKey @ColumnInfo(name = "event_id") val eventId: ByteArray,
    @ColumnInfo(name = "app_id") val appId: String,
    @ColumnInfo(name = "device_day") val deviceDay: Long,
    @ColumnInfo(name = "state_version") val stateVersion: Long,
    val outcome: String,
)

/** New local ledgers. Existing stats, timer, profile and protection records are not inputs. */
internal object LimitLedgerStorageMigration : Migration(8, 9) {
    override fun migrate(db: SupportSQLiteDatabase) {
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `limit_usage_spans` (
                `target_kind` TEXT NOT NULL, `target_id` TEXT NOT NULL, `boot_id` TEXT NOT NULL,
                `start_ms` INTEGER NOT NULL, `end_ms` INTEGER NOT NULL, `device_day` INTEGER NOT NULL,
                `state_version` INTEGER NOT NULL, PRIMARY KEY(`target_kind`, `target_id`, `boot_id`, `start_ms`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE INDEX IF NOT EXISTS `index_limit_usage_spans_target_kind_target_id_device_day`
            ON `limit_usage_spans` (`target_kind`, `target_id`, `device_day`)
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `limit_launch_counts` (
                `app_id` TEXT NOT NULL, `device_day` INTEGER NOT NULL, `state_version` INTEGER NOT NULL,
                `launches` INTEGER NOT NULL, `denied` INTEGER NOT NULL, PRIMARY KEY(`app_id`, `device_day`)
            )
        """.trimIndent())
        db.execSQL("""
            CREATE TABLE IF NOT EXISTS `limit_launch_receipts` (
                `event_id` BLOB NOT NULL, `app_id` TEXT NOT NULL, `device_day` INTEGER NOT NULL,
                `state_version` INTEGER NOT NULL, `outcome` TEXT NOT NULL, PRIMARY KEY(`event_id`)
            )
        """.trimIndent())
    }
}
