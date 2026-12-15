package com.focusmanager.android.ui.apps

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.focusmanager.android.apps.AppRuleMutationResult
import com.focusmanager.android.apps.AppRuleRepository
import com.focusmanager.android.apps.DefaultException
import com.focusmanager.android.apps.DefaultFunction
import com.focusmanager.android.apps.ExceptionResolution
import com.focusmanager.android.apps.ProtectedComponent
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

/** A resolved package with its display label when the package is visible. */
data class ProtectedEntry(
    val component: ProtectedComponent,
    val label: String?,
)

data class DefaultEntry(
    val exception: DefaultException,
    val label: String?,
)

data class DefaultExceptionsUiState(
    val protectedEntries: List<ProtectedEntry> = emptyList(),
    val defaultEntries: List<DefaultEntry> = emptyList(),
    val isReadOnly: Boolean = false,
    val isLoaded: Boolean = false,
    /** `true` after a change was rejected because a session is active (SM-005/B1). */
    val rejectedActive: Boolean = false,
)

class DefaultExceptionsViewModel(
    private val repository: AppRuleRepository,
) : ViewModel() {

    private val resolution = MutableStateFlow<Resolved?>(null)
    private val rejectedActive = MutableStateFlow(false)

    private class Resolved(
        val protectedEntries: List<ProtectedEntry>,
        val labels: Map<String, String?>,
        val resolution: ExceptionResolution,
    )

    val uiState: StateFlow<DefaultExceptionsUiState> =
        combine(
            repository.observeDefaultExceptions(
                resolution.map { it?.resolution?.defaults.orEmpty() },
            ),
            resolution,
            rejectedActive,
        ) { exceptions, resolved, rejected ->
            DefaultExceptionsUiState(
                protectedEntries = resolved?.protectedEntries.orEmpty(),
                defaultEntries = exceptions.defaults.map {
                    DefaultEntry(it, resolved?.labels?.get(it.packageName))
                },
                isReadOnly = exceptions.isReadOnly,
                isLoaded = resolved != null,
                rejectedActive = rejected,
            )
        }.stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000L),
            initialValue = DefaultExceptionsUiState(),
        )

    init {
        refresh()
    }

    /** Re-resolves packages, for example after the default launcher or keyboard changed. */
    fun refresh() {
        viewModelScope.launch {
            val result = repository.resolveExceptions()
            val packages = result.protectedComponents.map { it.packageName } +
                result.defaults.map { it.packageName }
            val labels = packages.distinct().associateWith { repository.labelFor(it) }
            resolution.value = Resolved(
                protectedEntries = result.protectedComponents.map { ProtectedEntry(it, labels[it.packageName]) },
                labels = labels,
                resolution = result,
            )
        }
    }

    fun setRemoved(function: DefaultFunction, removed: Boolean) {
        viewModelScope.launch {
            rejectedActive.value =
                repository.setDefaultExceptionRemoved(function, removed) == AppRuleMutationResult.RejectedActive
        }
    }

    fun clearFeedback() {
        rejectedActive.value = false
    }

    class Factory(
        private val repository: AppRuleRepository,
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            require(modelClass.isAssignableFrom(DefaultExceptionsViewModel::class.java))
            return DefaultExceptionsViewModel(repository) as T
        }
    }
}
