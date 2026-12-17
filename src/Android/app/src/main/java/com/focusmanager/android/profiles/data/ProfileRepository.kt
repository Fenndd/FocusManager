package com.focusmanager.android.profiles.data

import androidx.room.withTransaction
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ActiveProfileEditGuard
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileMutation
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.composition.ProfileRules
import com.focusmanager.android.sites.SiteInputNormalizer
import java.util.UUID
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map

data class ProfileSettings(
    val name: String,
    val mode: ProfileMode = ProfileMode.ALLOWLIST,
    val sortOrder: Int = 0,
    val protectionLevel: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL,
)

data class StoredProfile(
    val id: String,
    val settings: ProfileSettings,
    val applications: List<String>,
    val websites: List<String>,
    val schemaVersion: Int,
    val createdAtEpochMs: Long,
    val updatedAtEpochMs: Long,
    val revision: Long,
) {
    fun asRules() = ProfileRules(id, settings.mode, applications, websites)
}

data class ActiveProfileSession(
    val id: String,
    val profileId: String,
    val source: ProfileSessionSource,
    val startedAtEpochMs: Long,
)

// Trigger-identified sessions will be defined with the trigger runtime. Do not infer sources.
enum class ProfileSessionSource(internal val wire: String) {
    MANUAL("manual"),
    AUTO_START("autoStart"),
}

enum class StartupProfileMode(internal val wire: String) {
    LAST_USED("lastUsed"),
    EXPLICIT("explicit"),
}

data class AndroidStartupSelection(
    val enabled: Boolean = false,
    val mode: StartupProfileMode = StartupProfileMode.LAST_USED,
    val explicitProfileIds: List<String> = emptyList(),
)

/** The sole enforcement view. Startup preference and legacy baseline state are deliberately absent. */
data class ActiveProfileSet(
    val sessions: List<ActiveProfileSession>,
    val rules: List<ProfileRules>,
    /** Persisted rows retained for T103 or future readers; not an authorization to enforce. */
    val hasUnsupportedSessions: Boolean = false,
)

enum class ProfileCloseResult { ENDED, NOT_FOUND, PROTECTED, UNAVAILABLE }

data class ProfileStorageSnapshot(
    val profiles: List<StoredProfile>,
    val sessions: List<ActiveProfileSession>,
    /** Null means saved preferences are unreadable, not Off; preserve the stored values. */
    val startup: AndroidStartupSelection?,
    val activeProfileIds: Set<String> = sessions.mapTo(linkedSetOf(), ActiveProfileSession::profileId),
) {
    val activeRules: List<ProfileRules> get() {
        val readableActiveIds = sessions.mapTo(hashSetOf(), ActiveProfileSession::profileId)
        return profiles.filter { it.id in readableActiveIds }.map(StoredProfile::asRules)
    }
    val lastUsedProfileIds: List<String> get() = sessions
        .filter { it.source == ProfileSessionSource.MANUAL }
        .map(ActiveProfileSession::profileId).distinct()

    /** Automatic startup may create only separately selected explicit sessions (T144). */
    val explicitLaunchProfileIds: List<String> get() = startup
        ?.takeIf { it.enabled && it.mode == StartupProfileMode.EXPLICIT }?.explicitProfileIds.orEmpty()
}

sealed interface ProfileWrite {
    data class Applied(val profileId: String) : ProfileWrite
    data object NotFound : ProfileWrite
    data object RejectedActive : ProfileWrite
    data object Invalid : ProfileWrite
    data object Duplicate : ProfileWrite
    data object NotInstalled : ProfileWrite
}

sealed interface ProfileSessionStart {
    data class Applied(
        val started: List<ActiveProfileSession>,
        val alreadyActive: List<ActiveProfileSession>,
    ) : ProfileSessionStart
    data class AlreadyActive(val sessions: List<ActiveProfileSession>) : ProfileSessionStart
    data object InvalidSelection : ProfileSessionStart
}

/** Data-only repository. The active set is authoritative here; it does not touch the T111 singleton. */
class ProfileRepository(
    private val database: FocusManagerDatabase,
    private val installedApps: InstalledAppSource,
    private val now: () -> Long = System::currentTimeMillis,
) {
    private val dao = database.profileDao()

    fun observeSnapshot(): Flow<ProfileStorageSnapshot> =
        dao.observeChanges().map { snapshot() }.distinctUntilChanged()

    fun observeActiveSet(): Flow<ActiveProfileSet> =
        dao.observeChanges().map { activeSet() }.distinctUntilChanged()

    fun observeHasActiveSessions(): Flow<Boolean> =
        dao.observeChanges().map { hasActiveSessions() }.distinctUntilChanged()

    suspend fun hasActiveSessions(): Boolean = dao.activeProfileIds().isNotEmpty()

    suspend fun activeSet(): ActiveProfileSet = database.withTransaction {
        val persisted = dao.sessions()
        if (persisted.isEmpty()) return@withTransaction ActiveProfileSet(emptyList(), emptyList())
        val retainedIds = persisted.mapTo(hashSetOf(), ProfileSessionRow::profileId)
        val normalIds = dao.profiles().filter {
            it.id in retainedIds && it.hasSupportedSettings() && it.protection() == ProfileProtectionLevel.NORMAL
        }.mapTo(hashSetOf(), ProfileRow::id)
        val sessions = persisted.filter { row ->
            row.profileId in normalIds && ProfileSessionSource.entries.any { it.wire == row.source }
        }.map { it.model() }
        val supportedIds = sessions.mapTo(hashSetOf(), ActiveProfileSession::profileId)
        val rules = if (supportedIds.isEmpty()) emptyList() else readProfiles(supportedIds).map(StoredProfile::asRules)
        ActiveProfileSet(sessions, rules, hasUnsupportedSessions = sessions.size != persisted.size)
    }

    suspend fun snapshot(): ProfileStorageSnapshot = database.withTransaction {
        val profiles = readProfiles()
        val readableIds = profiles.mapTo(hashSetOf(), StoredProfile::id)
        val persisted = dao.sessions()
        ProfileStorageSnapshot(
            profiles = profiles,
            sessions = persisted.filter { row ->
                row.profileId in readableIds && ProfileSessionSource.entries.any { it.wire == row.source }
            }.map { it.model() },
            startup = readStartupSelection(readableIds),
            // Unreadable active causes still keep the profile locked against writes and selection.
            activeProfileIds = persisted.mapTo(linkedSetOf(), ProfileSessionRow::profileId),
        )
    }

    private suspend fun readStartupSelection(readableIds: Set<String>): AndroidStartupSelection? {
        val explicit = dao.explicitIds()
        if (!readableIds.containsAll(explicit)) return null
        val row = dao.startup()
        if (row == null) return if (explicit.isEmpty()) AndroidStartupSelection() else null
        val mode = StartupProfileMode.entries.firstOrNull { it.wire == row.mode } ?: return null
        return AndroidStartupSelection(row.enabled, mode, explicit)
    }

    private suspend fun readProfiles(ids: Set<String>? = null): List<StoredProfile> {
        val profiles = dao.profiles().filter { (ids == null || it.id in ids) && it.hasSupportedSettings() }
        if (profiles.isEmpty()) return emptyList()
        val apps = dao.allApps().groupBy(ProfileAppRow::profileId, ProfileAppRow::packageName)
        val sites = dao.allSites().groupBy(ProfileSiteRow::profileId, ProfileSiteRow::pattern)
        return profiles.map { it.model(apps[it.id].orEmpty(), sites[it.id].orEmpty()) }
    }

    suspend fun create(settings: ProfileSettings): ProfileWrite {
        val valid = settings.normalized() ?: return ProfileWrite.Invalid
        val id = UUID.randomUUID().toString()
        val time = now()
        dao.create(
            ProfileRow(id, SUPPORTED_PROFILE_SCHEMA, valid.name, valid.mode.wire(), valid.sortOrder, valid.protectionLevel.wire(), time, time, 1),
        )
        return ProfileWrite.Applied(id)
    }

    suspend fun update(id: String, settings: ProfileSettings): ProfileWrite = mutate(id) { row ->
        val valid = settings.normalized() ?: return@mutate ProfileWrite.Invalid
        dao.update(row.withSettings(valid).touch())
        ProfileWrite.Applied(id)
    }

    suspend fun replace(
        id: String,
        settings: ProfileSettings,
        applications: List<String>,
        websites: List<String>,
    ): ProfileWrite {
        val valid = settings.normalized()
        val packages = applications.map(::packageInput)
        val sites = websites.map(SiteInputNormalizer::normalize)
        val packageNames = packages.filterNotNull()
        val patterns = sites.filterNotNull()
        val validation = when {
            valid == null || packageNames.size != applications.size || patterns.size != websites.size ->
                ProfileWrite.Invalid
            packageNames.distinct().size != packageNames.size || patterns.distinct().size != patterns.size ->
                ProfileWrite.Duplicate
            packageNames.any { !installedApps.isLaunchable(it) } -> ProfileWrite.NotInstalled
            else -> null
        }
        return mutate(id, ProfileMutation.REPLACE) { row ->
            if (validation != null) return@mutate validation
            dao.clearApps(id)
            dao.clearSites(id)
            packageNames.forEach { dao.addApp(ProfileAppRow(id, it)) }
            patterns.forEach { dao.addSite(ProfileSiteRow(id, it)) }
            dao.update(row.withSettings(checkNotNull(valid)).touch())
            ProfileWrite.Applied(id)
        }
    }

    suspend fun delete(id: String): ProfileWrite = mutate(id, ProfileMutation.DELETE) {
        dao.delete(id)
        ProfileWrite.Applied(id)
    }

    suspend fun addApp(id: String, input: String): ProfileWrite {
        val name = packageInput(input)
        val installed = name != null && installedApps.isLaunchable(name)
        return mutate(id) { row ->
            if (name == null) return@mutate ProfileWrite.Invalid
            if (name in dao.apps(id)) return@mutate ProfileWrite.Duplicate
            if (!installed) return@mutate ProfileWrite.NotInstalled
            if (dao.addApp(ProfileAppRow(id, name)) == -1L) return@mutate ProfileWrite.Duplicate
            changed(row)
        }
    }

    suspend fun removeApp(id: String, input: String): ProfileWrite = mutate(id) { row ->
        val name = packageInput(input) ?: return@mutate ProfileWrite.Invalid
        if (dao.removeApp(id, name) == 0) return@mutate ProfileWrite.NotFound
        changed(row)
    }

    suspend fun addSite(id: String, input: String): ProfileWrite = mutate(id) { row ->
        val pattern = SiteInputNormalizer.normalize(input) ?: return@mutate ProfileWrite.Invalid
        if (dao.addSite(ProfileSiteRow(id, pattern)) == -1L) return@mutate ProfileWrite.Duplicate
        changed(row)
    }

    suspend fun removeSite(id: String, input: String): ProfileWrite = mutate(id) { row ->
        val pattern = SiteInputNormalizer.normalize(input) ?: return@mutate ProfileWrite.Invalid
        if (dao.removeSite(id, pattern) == 0) return@mutate ProfileWrite.NotFound
        changed(row)
    }

    /** Visible manual starts may only use readable normal profiles until T103 exists. */
    suspend fun startNormalProfiles(ids: List<String>): ProfileSessionStart =
        startProfiles(ids, ProfileSessionSource.MANUAL, normalOnly = true)

    /** Storage-only entry point for synthetic fixtures and future authorized command adapters. */
    internal suspend fun startProfiles(
        ids: List<String>,
        source: ProfileSessionSource = ProfileSessionSource.MANUAL,
    ): ProfileSessionStart = startProfiles(ids, source, normalOnly = false)

    private suspend fun startProfiles(
        ids: List<String>,
        source: ProfileSessionSource,
        normalOnly: Boolean,
    ): ProfileSessionStart = database.withTransaction {
        val requested = ids.distinct()
        // A transaction serializes this observation and insert. A known active row (including
        // protected) is a Q4 no-op, not authorization to create or reclassify its session.
        val existing = dao.sessions().distinctBy { it.profileId }.associateBy { it.profileId }
        if (requested.isEmpty() || requested.any { id ->
            val row = dao.profile(id)
            val active = existing[id]
            row == null || !row.hasSupportedSettings() ||
                (active != null && ProfileSessionSource.entries.none { it.wire == active.source }) ||
                (normalOnly && active == null && row.protection() != ProfileProtectionLevel.NORMAL)
        }) {
            return@withTransaction ProfileSessionStart.InvalidSelection
        }
        val started = mutableListOf<ActiveProfileSession>()
        val alreadyActive = mutableListOf<ActiveProfileSession>()
        val time = now()
        requested.forEach { id ->
            val active = existing[id]
            if (active != null) {
                alreadyActive += active.model()
            } else {
                val row = ProfileSessionRow(UUID.randomUUID().toString(), id, source.wire, time)
                check(dao.startSession(row) != -1L) { "Session identity already exists" }
                started += row.model()
            }
        }
        if (started.isEmpty()) ProfileSessionStart.AlreadyActive(alreadyActive)
        else ProfileSessionStart.Applied(started, alreadyActive)
    }

    /**
     * App commands may only end a verified normal session. Future T103 protection authorization
     * needs its own guarded operation; there is no raw end operation on this repository.
     */
    suspend fun endNormalSession(id: String): ProfileCloseResult = database.withTransaction {
        val session = dao.sessions().firstOrNull { it.id == id } ?: return@withTransaction ProfileCloseResult.NOT_FOUND
        if (ProfileSessionSource.entries.none { it.wire == session.source }) {
            return@withTransaction ProfileCloseResult.UNAVAILABLE
        }
        val row = dao.profile(session.profileId) ?: return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (!row.hasSupportedSettings()) return@withTransaction ProfileCloseResult.UNAVAILABLE
        if (row.protection() != ProfileProtectionLevel.NORMAL) return@withTransaction ProfileCloseResult.PROTECTED
        if (dao.endSession(id) == 1) ProfileCloseResult.ENDED else ProfileCloseResult.NOT_FOUND
    }

    /**
     * Consumes a single trusted Q4 launch, independent of recovery. The marker, preference read,
     * active-set check and new rows commit together. Existing raw causes win, even unreadable ones.
     */
    internal suspend fun applyBootStartup(bootCount: Int) {
        if (bootCount < 0) return
        database.withTransaction {
            val previous = dao.claimedBootCount()
            if (previous != null && (previous < 0 || bootCount <= previous)) return@withTransaction
            dao.setBootClaim(ProfileBootClaimRow(bootCount = bootCount))

            if (!dao.startupIsEnabledInMode(StartupProfileMode.EXPLICIT.wire)) return@withTransaction
            val selected = dao.explicitIds()
            if (selected.isEmpty()) return@withTransaction
            val active = dao.activeProfileIds().toSet()
            val eligible = dao.profiles().filter {
                it.id !in active && it.hasSupportedSettings() && it.protection() == ProfileProtectionLevel.NORMAL
            }.mapTo(hashSetOf(), ProfileRow::id)
            val time = now()
            selected.filter { it in eligible }.forEach { id ->
                val row = ProfileSessionRow(UUID.randomUUID().toString(), id, ProfileSessionSource.AUTO_START.wire, time)
                check(dao.startSession(row) != -1L) { "Session identity already exists" }
            }
        }
    }

    /** Persists preferences, never starts a session. LastUsed profile IDs are not persisted. */
    suspend fun setStartup(preferences: AndroidStartupSelection): Boolean = database.withTransaction {
        val ids = preferences.explicitProfileIds.toList()
        val readable = dao.profiles().filter { it.hasSupportedSettings() }.mapTo(hashSetOf(), ProfileRow::id)
        if (ids.distinct().size != ids.size || !readable.containsAll(ids) || readStartupSelection(readable) == null) {
            return@withTransaction false
        }
        dao.setStartup(ProfileStartupRow(enabled = preferences.enabled, mode = preferences.mode.wire))
        dao.clearExplicit()
        if (ids.isNotEmpty()) dao.setExplicit(ids.mapIndexed { index, id -> ExplicitStartupProfileRow(id, index) })
        true
    }

    private suspend fun mutate(
        id: String,
        mutation: ProfileMutation = ProfileMutation.WRITE,
        apply: suspend (ProfileRow) -> ProfileWrite,
    ): ProfileWrite = database.withTransaction {
        val row = dao.profile(id) ?: return@withTransaction ProfileWrite.NotFound
        if (!row.hasSupportedSettings()) return@withTransaction ProfileWrite.Invalid
        if (!ActiveProfileEditGuard.canMutate(id, dao.activeProfileIds(), mutation, row.protection())) {
            return@withTransaction ProfileWrite.RejectedActive
        }
        apply(row)
    }

    private suspend fun changed(row: ProfileRow): ProfileWrite {
        dao.update(row.touch())
        return ProfileWrite.Applied(row.id)
    }

    private fun ProfileRow.touch() = copy(updatedAtEpochMs = maxOf(now(), updatedAtEpochMs), revision = revision + 1)

    private companion object {
        const val SUPPORTED_PROFILE_SCHEMA = 1
        fun packageInput(input: String): String? =
            input.trim().takeIf { it.isNotEmpty() && it.none(Char::isWhitespace) }

        fun ProfileSettings.normalized(): ProfileSettings? {
            val trimmed = name.trim()
            return if (trimmed.isNotBlank() && trimmed.codePointCount(0, trimmed.length) <= 120 && sortOrder >= 0) {
                copy(name = trimmed)
            } else {
                null
            }
        }

        fun ProfileMode.wire(): String = name.lowercase()
        fun ProfileProtectionLevel.wire(): String = name.lowercase()
        fun ProfileRow.hasSupportedSettings(): Boolean =
            schemaVersion == SUPPORTED_PROFILE_SCHEMA &&
                ProfileMode.entries.any { it.wire() == mode } &&
                ProfileProtectionLevel.entries.any { it.wire() == protectionLevel }

        fun ProfileRow.protection(): ProfileProtectionLevel = ProfileProtectionLevel.entries.single { it.wire() == protectionLevel }

        fun ProfileRow.withSettings(settings: ProfileSettings) = copy(
            name = settings.name,
            mode = settings.mode.wire(),
            sortOrder = settings.sortOrder,
            protectionLevel = settings.protectionLevel.wire(),
        )

        fun ProfileRow.model(apps: List<String>, sites: List<String>) = StoredProfile(
            id,
            ProfileSettings(name, ProfileMode.entries.single { it.wire() == mode }, sortOrder, protection()),
            apps, sites, schemaVersion, createdAtEpochMs, updatedAtEpochMs, revision,
        )

        fun ProfileSessionRow.model() = ActiveProfileSession(
            id, profileId, ProfileSessionSource.entries.single { it.wire == source }, startedAtEpochMs,
        )
    }
}
