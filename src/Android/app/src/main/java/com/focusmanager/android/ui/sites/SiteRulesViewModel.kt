package com.focusmanager.android.ui.sites

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.focusmanager.android.sites.SiteListMode
import com.focusmanager.android.sites.SiteRuleMutationResult
import com.focusmanager.android.sites.SiteRuleRepository
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

/** Feedback shown after an editor action; the screen maps each value to a string resource. */
enum class SiteRuleFeedback {
    ADDED,
    INVALID,
    DUPLICATE,
    REJECTED_ACTIVE,
}

data class SiteRulesUiState(
    val mode: SiteListMode = SiteListMode.DEFAULT,
    val patterns: List<String> = emptyList(),
    val isReadOnly: Boolean = false,
    val isLoaded: Boolean = false,
    val feedback: SiteRuleFeedback? = null,
    /** Normalized pattern related to [feedback], when there is one. */
    val feedbackPattern: String? = null,
) {
    /** SM-006: an empty website list will not restrict websites (PRF-004, SITE-004). */
    val showEmptyListWarning: Boolean get() = isLoaded && patterns.isEmpty()
}

class SiteRulesViewModel(
    private val repository: SiteRuleRepository,
) : ViewModel() {

    private val feedback = MutableStateFlow<Pair<SiteRuleFeedback, String?>?>(null)

    val uiState: StateFlow<SiteRulesUiState> =
        combine(repository.observeRules(), feedback) { rules, message ->
            SiteRulesUiState(
                mode = rules.mode,
                patterns = rules.patterns,
                isReadOnly = rules.isReadOnly,
                isLoaded = true,
                feedback = message?.first,
                feedbackPattern = message?.second,
            )
        }.stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000L),
            initialValue = SiteRulesUiState(),
        )

    /** Adds a pattern; [onAdded] runs only when it was stored so the editor can clear its input. */
    fun addPattern(input: String, onAdded: () -> Unit = {}) {
        viewModelScope.launch {
            val result = repository.addPattern(input)
            report(result)
            if (result is SiteRuleMutationResult.Applied) {
                onAdded()
            }
        }
    }

    fun removePattern(pattern: String) {
        viewModelScope.launch { report(repository.removePattern(pattern), clearOnSuccess = true) }
    }

    fun setMode(mode: SiteListMode) {
        viewModelScope.launch { report(repository.setMode(mode), clearOnSuccess = true) }
    }

    fun clearFeedback() {
        feedback.value = null
    }

    private fun report(result: SiteRuleMutationResult, clearOnSuccess: Boolean = false) {
        feedback.value = when (result) {
            is SiteRuleMutationResult.Applied ->
                if (clearOnSuccess) null else SiteRuleFeedback.ADDED to result.normalizedPattern
            SiteRuleMutationResult.Invalid -> SiteRuleFeedback.INVALID to null
            is SiteRuleMutationResult.Duplicate -> SiteRuleFeedback.DUPLICATE to result.normalizedPattern
            SiteRuleMutationResult.RejectedActive -> SiteRuleFeedback.REJECTED_ACTIVE to null
            SiteRuleMutationResult.NotFound -> null
        }
    }

    class Factory(
        private val repository: SiteRuleRepository,
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            require(modelClass.isAssignableFrom(SiteRulesViewModel::class.java))
            return SiteRulesViewModel(repository) as T
        }
    }
}
