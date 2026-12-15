package com.focusmanager.android.ui.apps

import android.graphics.drawable.Drawable
import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.focusmanager.android.apps.AppListMode
import com.focusmanager.android.apps.AppRuleMutationResult
import com.focusmanager.android.apps.AppRuleRepository
import com.focusmanager.android.apps.InstalledApp
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch

/** Feedback shown after an editor action; the screens map each value to a string resource. */
enum class AppRuleFeedback {
    ADDED,
    INVALID,
    NOT_INSTALLED,
    DUPLICATE,
    REJECTED_ACTIVE,
}

/** One list entry. [label] and [icon] are `null` when the package is no longer launchable. */
data class AppEntry(
    val packageName: String,
    val label: String?,
    val icon: Drawable?,
)

data class AppRulesUiState(
    val mode: AppListMode = AppListMode.DEFAULT,
    val entries: List<AppEntry> = emptyList(),
    val installedApps: List<InstalledApp> = emptyList(),
    val installedAppsLoaded: Boolean = false,
    val isReadOnly: Boolean = false,
    val isLoaded: Boolean = false,
    val feedback: AppRuleFeedback? = null,
    val feedbackPackage: String? = null,
) {
    /** An empty application list does not restrict applications (PRF-004, APP-004). */
    val showEmptyListWarning: Boolean get() = isLoaded && entries.isEmpty()

    val selectedPackages: Set<String> get() = entries.mapTo(HashSet()) { it.packageName }
}

class AppRulesViewModel(
    private val repository: AppRuleRepository,
) : ViewModel() {

    private val feedback = MutableStateFlow<Pair<AppRuleFeedback, String?>?>(null)
    private val installed = MutableStateFlow<List<InstalledApp>?>(null)

    val uiState: StateFlow<AppRulesUiState> =
        combine(repository.observeRules(), installed, feedback) { rules, apps, message ->
            val byPackage = apps.orEmpty().associateBy { it.packageName }
            AppRulesUiState(
                mode = rules.mode,
                entries = rules.packages.map { name ->
                    val app = byPackage[name]
                    AppEntry(name, app?.label, app?.icon)
                },
                installedApps = apps.orEmpty(),
                installedAppsLoaded = apps != null,
                isReadOnly = rules.isReadOnly,
                isLoaded = true,
                feedback = message?.first,
                feedbackPackage = message?.second,
            )
        }.stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000L),
            initialValue = AppRulesUiState(),
        )

    init {
        refreshInstalledApps()
    }

    fun refreshInstalledApps() {
        viewModelScope.launch { installed.value = repository.loadInstalledApps() }
    }

    fun addPackage(packageName: String) {
        viewModelScope.launch { report(repository.addPackage(packageName), packageName) }
    }

    fun removePackage(packageName: String) {
        viewModelScope.launch {
            report(repository.removePackage(packageName), packageName, clearOnSuccess = true)
        }
    }

    fun setMode(mode: AppListMode) {
        viewModelScope.launch { report(repository.setMode(mode), null, clearOnSuccess = true) }
    }

    fun clearFeedback() {
        feedback.value = null
    }

    private fun report(
        result: AppRuleMutationResult,
        packageName: String?,
        clearOnSuccess: Boolean = false,
    ) {
        feedback.value = when (result) {
            AppRuleMutationResult.Applied ->
                if (clearOnSuccess) null else AppRuleFeedback.ADDED to packageName
            AppRuleMutationResult.Invalid -> AppRuleFeedback.INVALID to null
            AppRuleMutationResult.NotInstalled -> AppRuleFeedback.NOT_INSTALLED to packageName
            AppRuleMutationResult.Duplicate -> AppRuleFeedback.DUPLICATE to packageName
            AppRuleMutationResult.RejectedActive -> AppRuleFeedback.REJECTED_ACTIVE to null
            AppRuleMutationResult.NotFound -> null
        }
    }

    class Factory(
        private val repository: AppRuleRepository,
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            require(modelClass.isAssignableFrom(AppRulesViewModel::class.java))
            return AppRulesViewModel(repository) as T
        }
    }
}
