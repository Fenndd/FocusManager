package com.focusmanager.android.ui.statistics

import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.StatisticsStore

/** Read-only snapshot port. Its data is not evidence of coverage for any queried day. */
internal fun interface StatisticsReader {
    suspend fun snapshot(): StatisticsData
}

/** Wraps the existing single-transaction T107 read; the caller owns the store and any coverage evidence. */
internal fun StatisticsStore.asStatisticsReader(): StatisticsReader = StatisticsReader { snapshot() }
