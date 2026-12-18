package com.focusmanager.android.ui.profiles

import androidx.lifecycle.ViewModel
import androidx.lifecycle.ViewModelProvider
import androidx.lifecycle.viewModelScope
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.AndroidStartupSelection
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.profiles.data.ProfileSessionStart
import com.focusmanager.android.profiles.data.ProfileSettings
import com.focusmanager.android.profiles.data.ProfileStorageSnapshot
import com.focusmanager.android.profiles.data.ProfileWrite
import com.focusmanager.android.profiles.data.StoredProfile
import com.focusmanager.android.sites.SiteInputNormalizer
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySessionKey
import com.focusmanager.android.triggers.data.schedule.activation.ScheduleOnlySessionResult
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.catch
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

/**
 * T142 implements this single enforcement-aware boundary. Recheck current protection atomically:
 * reject unsupported new protected starts as a whole and reject unsupported protected ends.
 * An already-active profile remains a no-op (Q4), not a new start. Applied reports persisted
 * session rows, not live enforcement; the host reports runtime availability separately.
 */
interface ProfileSessionCommands {
    suspend fun startManual(profileIds: List<String>): ProfileSessionStart
    suspend fun end(sessionId: String): ProfileSessionEnd
}

enum class ProfileSessionEnd { ENDED, NOT_FOUND, PROTECTED, UNAVAILABLE }

enum class ProfileAction { SETTINGS, APP, SITE, SESSION, STARTUP }

enum class ProfileMessage {
    SAVED, INVALID, ACTIVE_READ_ONLY, DUPLICATE, NOT_INSTALLED, NOT_FOUND, UNAVAILABLE,
    STARTED, ALREADY_ACTIVE, INVALID_SELECTION, ENDED, PROTECTED_START, PROTECTED, STARTUP_SAVED,
}

data class ProfileFeedback(
    val action: ProfileAction,
    val message: ProfileMessage,
    val profileId: String? = null,
    val entry: String? = null,
    val startedCount: Int = 0,
    val alreadyActiveCount: Int = 0,
)

/** Empty categories have no effect in either profile mode (SM-006). */
internal data class ProfileCategories(val appCount: Int, val siteCount: Int) {
    companion object {
        fun of(profile: StoredProfile) = ProfileCategories(profile.applications.size, profile.websites.size)
    }
}

data class ProfileManagementUiState(
    val snapshot: ProfileStorageSnapshot? = null,
    val loadFailed: Boolean = false,
    val busy: Boolean = false,
    val installedApps: List<InstalledApp>? = null,
    val catalogFailed: Boolean = false,
    val feedback: ProfileFeedback? = null,
) {
    val canWrite: Boolean get() = snapshot != null && !loadFailed && !busy

    fun isActive(id: String): Boolean = id in snapshot?.activeProfileIds.orEmpty()

    fun canEdit(id: String): Boolean =
        canWrite && !isActive(id) && snapshot?.profiles.orEmpty().any { it.id == id }
}

class ProfileManagementViewModel(
    private val repository: ProfileRepository,
    private val installedApps: InstalledAppSource,
    private val sessionCommands: ProfileSessionCommands,
) : ViewModel() {
    private val state = MutableStateFlow(ProfileManagementUiState())
    val uiState: StateFlow<ProfileManagementUiState> = state.asStateFlow()
    private var observing: Job? = null
    private var loadingApps: Job? = null

    init {
        reloadProfiles()
    }

    fun reloadProfiles() {
        observing?.cancel()
        state.update { it.copy(snapshot = null, loadFailed = false) }
        observing = viewModelScope.launch {
            repository.observeSnapshot()
                .catch { state.update { it.copy(snapshot = null, loadFailed = true) } }
                .collect { snapshot ->
                    state.update { it.copy(snapshot = snapshot, loadFailed = false) }
                }
        }
    }

    fun refreshInstalledApps() {
        if (loadingApps?.isActive == true) return
        state.update { it.copy(catalogFailed = false) }
        loadingApps = viewModelScope.launch {
            try {
                val apps = installedApps.listLaunchable()
                state.update { it.copy(installedApps = apps) }
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: Exception) {
                state.update { it.copy(installedApps = null, catalogFailed = true) }
            }
        }
    }

    fun clearFeedback() {
        state.update { it.copy(feedback = null) }
    }

    fun create(name: String, onCreated: (String) -> Unit = {}) =
        command(ProfileAction.SETTINGS) {
            val result = repository.create(ProfileSettings(name))
            reportWrite(ProfileAction.SETTINGS, (result as? ProfileWrite.Applied)?.profileId, result)
            if (result is ProfileWrite.Applied) onCreated(result.profileId)
        }

    fun saveSettings(id: String, name: String, mode: ProfileMode) =
        edit(id, ProfileAction.SETTINGS) { profile ->
            // Preserve persisted fields that this editor does not own.
            repository.update(id, profile.settings.copy(name = name, mode = mode))
        }

    fun delete(id: String, onDeleted: () -> Unit = {}) =
        edit(id, ProfileAction.SETTINGS, onApplied = onDeleted) { repository.delete(id) }

    fun addApp(id: String, name: String) =
        edit(id, ProfileAction.APP, entry = name) { repository.addApp(id, name) }

    fun removeApp(id: String, name: String) =
        edit(id, ProfileAction.APP, entry = name, showSuccess = false) { repository.removeApp(id, name) }

    fun addSite(id: String, input: String, onAdded: () -> Unit = {}) =
        edit(id, ProfileAction.SITE, entry = SiteInputNormalizer.normalize(input), onApplied = onAdded) {
            repository.addSite(id, input)
        }

    fun removeSite(id: String, input: String) =
        edit(id, ProfileAction.SITE, entry = input, showSuccess = false) { repository.removeSite(id, input) }

    fun startManual(ids: List<String>) {
        val requested = ids.toList()
        command(ProfileAction.SESSION) {
            val current = repository.snapshot()
            val activeIds = current.activeProfileIds
            if (current.profiles.any {
                    it.id in requested && it.id !in activeIds &&
                        it.settings.protectionLevel != ProfileProtectionLevel.NORMAL
                }
            ) {
                publish(ProfileFeedback(ProfileAction.SESSION, ProfileMessage.PROTECTED_START))
                return@command
            }
            // The T142 command also checks protection at the transactional boundary.
            reportStart(sessionCommands.startManual(requested))
        }
    }

    private fun reportStart(result: ProfileSessionStart) {
        val feedback = when (result) {
            is ProfileSessionStart.Applied -> ProfileFeedback(
                ProfileAction.SESSION,
                ProfileMessage.STARTED,
                startedCount = result.started.size,
                alreadyActiveCount = result.alreadyActive.size,
            )
            is ProfileSessionStart.AlreadyActive -> ProfileFeedback(
                ProfileAction.SESSION,
                ProfileMessage.ALREADY_ACTIVE,
                alreadyActiveCount = result.sessions.size,
            )
            ProfileSessionStart.InvalidSelection -> ProfileFeedback(ProfileAction.SESSION, ProfileMessage.INVALID_SELECTION)
        }
        publish(feedback)
    }

    fun endSession(id: String) = command(ProfileAction.SESSION) {
        val current = repository.snapshot()
        val session = current.sessions.find { it.id == id }
        val profile = current.profiles.find { it.id == session?.profileId }
        val result = when {
            session == null -> ProfileSessionEnd.NOT_FOUND
            profile == null -> ProfileSessionEnd.UNAVAILABLE
            profile.settings.protectionLevel != ProfileProtectionLevel.NORMAL -> ProfileSessionEnd.PROTECTED
            // The adapter must independently check the live boundary (T142/T103).
            else -> sessionCommands.end(id)
        }
        val message = when (result) {
            ProfileSessionEnd.ENDED -> ProfileMessage.ENDED
            ProfileSessionEnd.NOT_FOUND -> ProfileMessage.NOT_FOUND
            ProfileSessionEnd.PROTECTED -> ProfileMessage.PROTECTED
            ProfileSessionEnd.UNAVAILABLE -> ProfileMessage.UNAVAILABLE
        }
        publish(ProfileFeedback(ProfileAction.SESSION, message))
    }

    internal fun endSchedule(
        key: ScheduleOnlySessionKey,
        end: suspend (ScheduleOnlySessionKey) -> ScheduleOnlySessionResult,
    ) = command(ProfileAction.SESSION, allowWithoutSnapshot = true) {
        val message = when (end(key)) {
            ScheduleOnlySessionResult.Closed -> ProfileMessage.ENDED
            ScheduleOnlySessionResult.NoEligibleSession -> ProfileMessage.NOT_FOUND
            else -> ProfileMessage.UNAVAILABLE
        }
        publish(ProfileFeedback(ProfileAction.SESSION, message))
    }

    fun saveStartup(preferences: AndroidStartupSelection) = command(ProfileAction.STARTUP) {
        val message = if (repository.setStartup(preferences)) {
            ProfileMessage.STARTUP_SAVED
        } else {
            ProfileMessage.INVALID_SELECTION
        }
        publish(ProfileFeedback(ProfileAction.STARTUP, message))
    }

    private fun edit(
        id: String,
        action: ProfileAction,
        entry: String? = null,
        showSuccess: Boolean = true,
        onApplied: () -> Unit = {},
        apply: suspend (StoredProfile) -> ProfileWrite,
    ) = command(action, id) {
        val snapshot = repository.snapshot()
        val profile = snapshot.profiles.find { it.id == id }
        val result = when {
            profile == null -> ProfileWrite.NotFound
            id in snapshot.activeProfileIds -> ProfileWrite.RejectedActive
            else -> apply(profile) // The repository also checks activity in the write transaction.
        }
        if (showSuccess || result !is ProfileWrite.Applied) reportWrite(action, id, result, entry)
        if (result is ProfileWrite.Applied) onApplied()
    }

    private fun command(
        action: ProfileAction,
        id: String? = null,
        allowWithoutSnapshot: Boolean = false,
        run: suspend () -> Unit,
    ) {
        if (state.value.busy || (!allowWithoutSnapshot && !state.value.canWrite)) return
        state.update { it.copy(busy = true, feedback = null) }
        viewModelScope.launch {
            try {
                run()
            } catch (cancelled: CancellationException) {
                throw cancelled
            } catch (_: Exception) {
                publish(ProfileFeedback(action, ProfileMessage.UNAVAILABLE, id))
            } finally {
                state.update { it.copy(busy = false) }
            }
        }
    }

    private fun reportWrite(action: ProfileAction, id: String?, result: ProfileWrite, entry: String? = null) {
        val message = when (result) {
            is ProfileWrite.Applied -> ProfileMessage.SAVED
            ProfileWrite.NotFound -> ProfileMessage.NOT_FOUND
            ProfileWrite.Invalid -> ProfileMessage.INVALID
            ProfileWrite.RejectedActive -> ProfileMessage.ACTIVE_READ_ONLY
            ProfileWrite.Duplicate -> ProfileMessage.DUPLICATE
            ProfileWrite.NotInstalled -> ProfileMessage.NOT_INSTALLED
        }
        publish(ProfileFeedback(action, message, id, entry))
    }

    private fun publish(feedback: ProfileFeedback) {
        state.update { it.copy(feedback = feedback) }
    }

    class Factory(
        private val repository: ProfileRepository,
        private val installedApps: InstalledAppSource,
        private val sessionCommands: ProfileSessionCommands,
    ) : ViewModelProvider.Factory {
        @Suppress("UNCHECKED_CAST")
        override fun <T : ViewModel> create(modelClass: Class<T>): T {
            require(modelClass == ProfileManagementViewModel::class.java)
            return ProfileManagementViewModel(repository, installedApps, sessionCommands) as T
        }
    }
}
