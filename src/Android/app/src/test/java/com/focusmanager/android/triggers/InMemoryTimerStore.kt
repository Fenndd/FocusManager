package com.focusmanager.android.triggers

import com.focusmanager.android.triggers.core.SessionTimerStore
import com.focusmanager.android.triggers.core.TimerRecord
import com.focusmanager.android.triggers.core.TimerState

internal class InMemoryTimerStore : SessionTimerStore {
    val rows = linkedMapOf<String, TimerRecord>()

    override suspend fun loadAll(): List<TimerRecord> = rows.values.toList()
    override suspend fun load(timerId: String): TimerRecord? = rows[timerId]

    override suspend fun save(state: TimerState) {
        rows[state.identity.timerId] = TimerRecord.Valid(state)
    }

    override suspend fun delete(timerId: String): Boolean = rows.remove(timerId) != null
}
