package com.focusmanager.android.data

import androidx.room.Dao
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.Query
import kotlinx.coroutines.flow.Flow

@Dao
interface SessionStateDao {
    @Query("SELECT * FROM session_state WHERE id = :id LIMIT 1")
    fun observeSessionState(id: Int = SessionStateEntity.SINGLETON_ID): Flow<SessionStateEntity?>

    @Query("SELECT * FROM session_state WHERE id = :id LIMIT 1")
    suspend fun getSessionState(id: Int = SessionStateEntity.SINGLETON_ID): SessionStateEntity?

    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun upsert(state: SessionStateEntity)
}
