package com.focusmanager.android.apps

import androidx.room.withTransaction
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileRepository
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.withContext

/** Snapshot of the local application rule list and whether it may be edited. */
data class AppRules(
    val mode: AppListMode,
    val packages: List<String>,
    /** `true` while the session using these rules is active (SM-005, owner decision B1). */
    val isReadOnly: Boolean,
)

/** Default Exceptions merged with their persisted removed/enabled state. */
data class DefaultExceptions(
    val defaults: List<DefaultException>,
    val isReadOnly: Boolean,
)

sealed interface AppRuleMutationResult {
    data object Applied : AppRuleMutationResult

    /** The package name is blank. */
    data object Invalid : AppRuleMutationResult

    /** APP-006: the package is not an installed launchable application. */
    data object NotInstalled : AppRuleMutationResult

    /** APP-006: the exact package name is already in the list. */
    data object Duplicate : AppRuleMutationResult

    /** SM-005/B1: the rules belong to an active session and are read-only. */
    data object RejectedActive : AppRuleMutationResult

    /** The removed package was not present. */
    data object NotFound : AppRuleMutationResult
}

/**
 * Persists the application list, list mode and Default Exception overrides, and enforces
 * read-only rules while a session is active (SM-005/B1) inside each mutation's Room transaction.
 *
 * Protected System Components are resolved, never stored and cannot be changed here. Android has
 * no profile model yet, so this is the single local application rule set (no seeded profile).
 */
class AppRuleRepository(
    private val database: FocusManagerDatabase,
    private val installedApps: InstalledAppSource,
    private val resolver: SystemComponentResolver,
    private val activeProfiles: ProfileRepository? = null,
) {
    private val dao: AppRuleDao = database.appRuleDao()
    private val sessionDao = database.sessionStateDao()

    fun observeRules(): Flow<AppRules> =
        combine(
            dao.observePackages(),
            dao.observeMode().map(AppListMode::fromStorage),
            observeActive(),
        ) { packages, mode, active ->
            AppRules(mode = mode, packages = packages, isReadOnly = active)
        }

    suspend fun getRules(): AppRules =
        AppRules(
            mode = AppListMode.fromStorage(dao.getMode()),
            packages = dao.getPackages(),
            isReadOnly = isSessionActive(),
        )

    /** Launchable applications for the picker (AND-002). */
    suspend fun loadInstalledApps(): List<InstalledApp> = installedApps.listLaunchable()

    suspend fun addPackage(packageName: String): AppRuleMutationResult {
        val name = packageName.trim()
        if (name.isEmpty() || name.any { it.isWhitespace() }) return AppRuleMutationResult.Invalid
        // Package visibility is checked outside the transaction; the check is not session state.
        val installed = installedApps.isLaunchable(name)
        return database.withTransaction {
            when {
                isSessionActive() -> AppRuleMutationResult.RejectedActive
                !installed -> AppRuleMutationResult.NotInstalled
                name in dao.getPackages() -> AppRuleMutationResult.Duplicate
                dao.insertPackage(AppPackageEntity(packageName = name)) < 0L -> AppRuleMutationResult.Duplicate
                else -> AppRuleMutationResult.Applied
            }
        }
    }

    suspend fun removePackage(packageName: String): AppRuleMutationResult =
        database.withTransaction {
            when {
                isSessionActive() -> AppRuleMutationResult.RejectedActive
                dao.deletePackage(packageName) > 0 -> AppRuleMutationResult.Applied
                else -> AppRuleMutationResult.NotFound
            }
        }

    suspend fun setMode(mode: AppListMode): AppRuleMutationResult =
        database.withTransaction {
            if (isSessionActive()) {
                AppRuleMutationResult.RejectedActive
            } else {
                dao.upsertSettings(AppRuleSettingsEntity(mode = mode.storageValue))
                AppRuleMutationResult.Applied
            }
        }

    suspend fun labelFor(packageName: String): String? = installedApps.labelFor(packageName)

    /** Resolves both exception groups on this device; call off the main thread. */
    suspend fun resolveExceptions(): ExceptionResolution =
        withContext(Dispatchers.IO) { resolver.resolve() }

    /** Resolved Default Exceptions combined with persisted overrides and the session state. */
    fun observeDefaultExceptions(resolved: Flow<List<ResolvedDefault>>): Flow<DefaultExceptions> =
        combine(
            resolved,
            dao.observeDefaultExceptionStates(),
            observeActive(),
        ) { defaults, states, active ->
            DefaultExceptions(
                defaults = mergeDefaults(defaults, states),
                isReadOnly = active,
            )
        }

    /** Removes ([removed] = true) or re-enables an ordinary Default Exception (APP-007). */
    suspend fun setDefaultExceptionRemoved(
        function: DefaultFunction,
        removed: Boolean,
    ): AppRuleMutationResult =
        database.withTransaction {
            if (isSessionActive()) {
                AppRuleMutationResult.RejectedActive
            } else {
                dao.upsertDefaultExceptionState(
                    DefaultExceptionStateEntity(functionKey = function.storageKey, isRemoved = removed),
                )
                AppRuleMutationResult.Applied
            }
        }

    /** Persisted overrides applied to freshly resolved defaults. */
    suspend fun getDefaultExceptions(): DefaultExceptions =
        DefaultExceptions(
            defaults = mergeDefaults(resolveExceptions().defaults, dao.getDefaultExceptionStates()),
            isReadOnly = isSessionActive(),
        )

    private fun observeActive(): Flow<Boolean> = activeProfiles?.observeHasActiveSessions()
        ?: sessionDao.observeSessionState().map { it?.isSessionActive == true }

    private suspend fun isSessionActive(): Boolean = activeProfiles?.hasActiveSessions()
        ?: (sessionDao.getSessionState()?.isSessionActive == true)

    companion object {
        fun mergeDefaults(
            resolved: List<ResolvedDefault>,
            states: List<DefaultExceptionStateEntity>,
        ): List<DefaultException> {
            val removed = states.filter { it.isRemoved }.map { it.functionKey }.toSet()
            return resolved.map {
                DefaultException(it.function, it.packageName, it.function.storageKey in removed)
            }
        }
    }
}
