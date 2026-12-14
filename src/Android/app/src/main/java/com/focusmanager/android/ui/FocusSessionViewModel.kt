package com.focusmanager.android.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.focusmanager.android.data.SessionStateRepository
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

data class FocusSessionUiState(
    val isSessionActive: Boolean = false,
    val updatedAtEpochMs: Long = 0L,
    val isLoaded: Boolean = false,
)

fun interface SessionServiceController {
    fun setServiceRunning(running: Boolean)
}

class FocusSessionViewModel(
    private val repository: SessionStateRepository,
    private val serviceController: SessionServiceController,
) : ViewModel() {

    val uiState: StateFlow<FocusSessionUiState> = repository
        .observeState()
        .map { state ->
            FocusSessionUiState(
                isSessionActive = state.isSessionActive,
                updatedAtEpochMs = state.updatedAtEpochMs,
                isLoaded = true,
            )
        }
        .stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000L),
            initialValue = FocusSessionUiState(),
        )

    init {
        viewModelScope.launch {
            val persisted = repository.getState()
            if (persisted.isSessionActive) {
                serviceController.setServiceRunning(true)
            }
        }
    }

    fun onSessionToggled(enabled: Boolean) {
        viewModelScope.launch {
            repository.setSessionActive(enabled)
            serviceController.setServiceRunning(enabled)
        }
    }

    class Factory(
        private val repository: SessionStateRepository,
        private val serviceController: SessionServiceController,
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            require(modelClass.isAssignableFrom(FocusSessionViewModel::class.java))
            return FocusSessionViewModel(repository, serviceController) as T
        }
    }
}
