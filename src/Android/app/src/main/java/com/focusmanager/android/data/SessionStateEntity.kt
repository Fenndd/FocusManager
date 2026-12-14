package com.focusmanager.android.data

import androidx.room.ColumnInfo
import androidx.room.Entity
import androidx.room.PrimaryKey

@Entity(tableName = "session_state")
data class SessionStateEntity(
    @PrimaryKey
    @ColumnInfo(name = "id")
    val id: Int = SINGLETON_ID,
    @ColumnInfo(name = "is_session_active")
    val isSessionActive: Boolean,
    @ColumnInfo(name = "updated_at_epoch_ms")
    val updatedAtEpochMs: Long,
) {
    companion object {
        const val SINGLETON_ID: Int = 1

        fun default(): SessionStateEntity = SessionStateEntity(
            id = SINGLETON_ID,
            isSessionActive = false,
            updatedAtEpochMs = 0L,
        )
    }
}
