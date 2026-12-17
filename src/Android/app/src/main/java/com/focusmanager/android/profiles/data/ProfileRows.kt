package com.focusmanager.android.profiles.data

import androidx.room.ColumnInfo
import androidx.room.Entity
import androidx.room.ForeignKey
import androidx.room.Index
import androidx.room.PrimaryKey

@Entity(tableName = "profiles")
internal data class ProfileRow(
    @PrimaryKey @ColumnInfo(name = "profile_id") val id: String,
    @ColumnInfo(name = "schema_version") val schemaVersion: Int,
    val name: String,
    val mode: String,
    @ColumnInfo(name = "sort_order") val sortOrder: Int,
    @ColumnInfo(name = "protection_level") val protectionLevel: String,
    @ColumnInfo(name = "created_at_epoch_ms") val createdAtEpochMs: Long,
    @ColumnInfo(name = "updated_at_epoch_ms") val updatedAtEpochMs: Long,
    val revision: Long,
)

@Entity(
    tableName = "profile_apps",
    primaryKeys = ["profile_id", "package_name"],
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ProfileAppRow(
    @ColumnInfo(name = "profile_id") val profileId: String,
    @ColumnInfo(name = "package_name") val packageName: String,
)

@Entity(
    tableName = "profile_sites",
    primaryKeys = ["profile_id", "pattern"],
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ProfileSiteRow(
    @ColumnInfo(name = "profile_id") val profileId: String,
    val pattern: String,
)

@Entity(
    tableName = "active_profile_sessions",
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.RESTRICT)],
    indices = [Index(value = ["profile_id", "source"], unique = true)],
)
internal data class ProfileSessionRow(
    @PrimaryKey @ColumnInfo(name = "session_id") val id: String,
    @ColumnInfo(name = "profile_id") val profileId: String,
    val source: String,
    @ColumnInfo(name = "started_at_epoch_ms") val startedAtEpochMs: Long,
)

/** Device-local marker, not part of user preferences or profile sync. */
@Entity(tableName = "profile_boot_claim")
internal data class ProfileBootClaimRow(
    @PrimaryKey val id: Int = 1,
    @ColumnInfo(name = "boot_count") val bootCount: Int,
)

@Entity(tableName = "profile_startup")
internal data class ProfileStartupRow(
    @PrimaryKey val id: Int = 1,
    val enabled: Boolean,
    val mode: String,
)

@Entity(
    tableName = "profile_startup_explicit",
    foreignKeys = [ForeignKey(ProfileRow::class, ["profile_id"], ["profile_id"], onDelete = ForeignKey.CASCADE)],
)
internal data class ExplicitStartupProfileRow(
    @PrimaryKey @ColumnInfo(name = "profile_id") val profileId: String,
    val position: Int,
)
