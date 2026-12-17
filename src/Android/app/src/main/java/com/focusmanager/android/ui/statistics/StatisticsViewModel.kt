package com.focusmanager.android.ui.statistics

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Job
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch

internal sealed interface StatisticsViewState {
    data object Idle : StatisticsViewState
    data object Loading : StatisticsViewState
    data object ReadUnavailable : StatisticsViewState
    data class Ready(val panels: StatisticsPanels) : StatisticsViewState
}

/** The caller supplies both the reader and per-day query evidence; no application entry calls refresh. */
internal class StatisticsViewModel(
    private val reader: StatisticsReader,
) : ViewModel() {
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
                StatisticsViewState.Ready(StatisticsPresentation.panels(reader.snapshot(), frozenQuery))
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
