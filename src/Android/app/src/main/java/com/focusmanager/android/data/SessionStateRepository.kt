package com.focusmanager.android.data

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map

class SessionStateRepository(
    private val dao: SessionStateDao,
) {
    fun observeState(): Flow<SessionStateEntity> =
        dao.observeSessionState().map { entity -> entity ?: SessionStateEntity.default() }

    suspend fun getState(): SessionStateEntity =
        dao.getSessionState() ?: SessionStateEntity.default()

    suspend fun setSessionActive(
        active: Boolean,
        updatedAtEpochMs: Long = System.currentTimeMillis(),
    ): SessionStateEntity {
        val updated = SessionStateEntity(
            id = SessionStateEntity.SINGLETON_ID,
            isSessionActive = active,
            updatedAtEpochMs = updatedAtEpochMs,
        )
        dao.upsert(updated)
        return updated
    }
}
