package com.focusmanager.android.ui.statistics

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

internal sealed interface StatisticsViewState {
    data object Idle : StatisticsViewState
    data object Loading : StatisticsViewState
    data object ReadUnavailable : StatisticsViewState
    data class Ready(val panels: StatisticsPanels) : StatisticsViewState
}

/** The caller supplies both the reader and per-day query evidence; no application entry calls refresh. */
internal class StatisticsViewModel(
    private val reader: StatisticsReader,
    private val projectionDispatcher: CoroutineDispatcher,
) : ViewModel() {
    constructor(reader: StatisticsReader) : this(reader, Dispatchers.Default)

    private val mutableState = MutableStateFlow<StatisticsViewState>(StatisticsViewState.Idle)
    val state = mutableState.asStateFlow()
    private var request: Job? = null

    fun refresh(query: StatisticsQuery) {
        request?.cancel()
        mutableState.value = StatisticsViewState.Loading
        val frozenQuery = query.copy(
            usageCoverage = query.usageCoverage.toMap(),
            profileDisplayNames = query.profileDisplayNames.toMap(),
        )
        request = viewModelScope.launch {
            val result = try {
                val snapshot = reader.snapshot()
                val panels = withContext(projectionDispatcher) {
                    StatisticsPresentation.panels(snapshot, frozenQuery) { ensureActive() }
                }
                StatisticsViewState.Ready(panels)
            } catch (e: CancellationException) {
                throw e
            } catch (_: Exception) {
                // Stored data and error details must never enter logs, telemetry or UI error text.
                StatisticsViewState.ReadUnavailable
            }
            ensureActive()
            mutableState.value = result
        }
    }
}
