package com.focusmanager.android.sites

import androidx.room.withTransaction
import com.focusmanager.android.data.FocusManagerDatabase
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.map

/** Snapshot of the local website rule list and whether it may be edited. */
data class SiteRules(
    val mode: SiteListMode,
    val patterns: List<String>,
    /** `true` while the session using these rules is active (SM-005, owner decision B1). */
    val isReadOnly: Boolean,
)

sealed interface SiteRuleMutationResult {
    /** The mutation was applied; [normalizedPattern] is set for additions. */
    data class Applied(val normalizedPattern: String? = null) : SiteRuleMutationResult

    /** SITE-003: the input is empty, contains internal whitespace or is not a host pattern. */
    data object Invalid : SiteRuleMutationResult

    /** SITE-003: the normalized pattern is already in the list. */
    data class Duplicate(val normalizedPattern: String) : SiteRuleMutationResult

    /** SM-005/B1: the rules belong to an active session and are read-only. */
    data object RejectedActive : SiteRuleMutationResult

    /** The removed pattern was not present. */
    data object NotFound : SiteRuleMutationResult
}

/**
 * Persists the website list and enforces read-only rules while a session is active.
 *
 * Android has no profile model yet, so this is the single local website rule set used by the
 * existing local session; no profile is seeded (PRF-001). Every mutation checks the session state
 * inside the same Room transaction, so the boundary rejects edits independently of the editor.
 */
class SiteRuleRepository(
    private val database: FocusManagerDatabase,
) {
    private val dao: SiteRuleDao = database.siteRuleDao()
    private val sessionDao = database.sessionStateDao()

    fun observeRules(): Flow<SiteRules> =
        combine(
            dao.observePatterns(),
            dao.observeMode().map(SiteListMode::fromStorage),
            sessionDao.observeSessionState().map { it?.isSessionActive == true },
        ) { patterns, mode, active ->
            SiteRules(mode = mode, patterns = patterns, isReadOnly = active)
        }

    suspend fun getRules(): SiteRules =
        SiteRules(
            mode = SiteListMode.fromStorage(dao.getMode()),
            patterns = dao.getPatterns(),
            isReadOnly = isSessionActive(),
        )

    suspend fun addPattern(input: String): SiteRuleMutationResult =
        database.withTransaction {
            if (isSessionActive()) {
                return@withTransaction SiteRuleMutationResult.RejectedActive
            }
            val normalized = SiteInputNormalizer.normalize(input)
                ?: return@withTransaction SiteRuleMutationResult.Invalid
            if (SiteInputNormalizer.isDuplicate(normalized, dao.getPatterns())) {
                return@withTransaction SiteRuleMutationResult.Duplicate(normalized)
            }
            if (dao.insertPattern(SitePatternEntity(pattern = normalized)) < 0L) {
                SiteRuleMutationResult.Duplicate(normalized)
            } else {
                SiteRuleMutationResult.Applied(normalized)
            }
        }

    suspend fun removePattern(pattern: String): SiteRuleMutationResult =
        database.withTransaction {
            when {
                isSessionActive() -> SiteRuleMutationResult.RejectedActive
                dao.deletePattern(pattern) > 0 -> SiteRuleMutationResult.Applied()
                else -> SiteRuleMutationResult.NotFound
            }
        }

    suspend fun setMode(mode: SiteListMode): SiteRuleMutationResult =
        database.withTransaction {
            if (isSessionActive()) {
                SiteRuleMutationResult.RejectedActive
            } else {
                dao.upsertSettings(SiteRuleSettingsEntity(mode = mode.storageValue))
                SiteRuleMutationResult.Applied()
            }
        }

    private suspend fun isSessionActive(): Boolean =
        sessionDao.getSessionState()?.isSessionActive == true
}
