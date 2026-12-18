package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.transformLatest
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** Local process admission; neither startup nor a sticky service can seed this grant. */
internal class VisibleScheduleRuntime(
    private val repository: ProfileRepository,
    private val readProcessClock: (Int) -> ProtectedTimeReading,
    private val zone: () -> ZoneId = ZoneId::systemDefault,
    private val newSessionId: () -> String = { UUID.randomUUID().toString() },
) {
    private val visibleEntries = Mutex()
    private val entry = Mutex()
    private val grants = MutableStateFlow<Set<ScheduleOnlySessionKey>>(emptySet())
    private var establishedBoot: Int? = null

    suspend fun refreshFromVisibleEntry(verifiedBoot: Int, stillVisible: () -> Boolean) = withContext(Dispatchers.IO) {
        visibleEntries.withLock visible@ {
            if (!stillVisible() || verifiedBoot < 0) return@visible
            val authorized = entry.withLock {
                if (establishedBoot != null && establishedBoot != verifiedBoot) {
                    // A verified Android boot should not change during one process lifetime.
                    grants.value = emptySet()
                    false
                } else {
                    establishedBoot = verifiedBoot
                    true
                }
            }
            if (!authorized || !stillVisible()) return@visible
            for (key in repository.ownedScheduleKeys()) {
                if (!stillVisible()) return@visible
                entry.withLock {
                    if (stillVisible()) {
                        val result = repository.reconcileNormalScheduleOnly(key) { tick(verifiedBoot) }
                        if (stillVisible() && result is ScheduleOnlySessionResult.Holding) grants.value += key
                    }
                }
            }
            if (!stillVisible()) return@visible
            val reading = tick(verifiedBoot)
            for ((definition, start) in repository.openScheduleCandidates(reading)) {
                if (!stillVisible()) return@visible
                entry.withLock {
                    if (stillVisible()) {
                        val key = ScheduleOnlySessionKey(definition.profileId, newSessionId(), start)
                        val result = repository.startNormalScheduleOnly(
                            ScheduleOnlyStartRequest(key, definition.profileRevision, definition.definitionRevision),
                        ) { if (stillVisible()) tick(verifiedBoot) else ScheduleLeaseTick(reading.time.copy(bootId = null), null) }
                        if (stillVisible() && result is ScheduleOnlySessionResult.Holding) grants.value += key
                    }
                }
            }
        }
    }

    suspend fun end(key: ScheduleOnlySessionKey): ScheduleOnlySessionResult = withContext(Dispatchers.IO) {
        entry.withLock {
            repository.endNormalScheduleOnly(key).also { result ->
                if (result == ScheduleOnlySessionResult.Closed) grants.value -= key
            }
        }
    }

    suspend fun current(): ScheduleMountSnapshot = withContext(Dispatchers.IO) {
        // Read under the same gate as admission, End and expiry. An observation during a grant
        // change must not masquerade as an authoritative empty set and stop the existing FGS.
        entry.withLock {
            val granted = grants.value
            val clock = establishedBoot?.takeIf { granted.isNotEmpty() }?.let { boot -> { readProcessClock(boot) } }
            repository.scheduleMountSnapshot(granted, clock)
        }
    }

    suspend fun currentActiveSet(): ActiveProfileSet = current().activeSet

    @OptIn(ExperimentalCoroutinesApi::class)
    fun observe(): Flow<ScheduleMountSnapshot> =
        combine(repository.observeScheduleMountChanges(), grants) { _, _ -> Unit }
            .transformLatest {
                while (true) {
                    val snapshot = current()
                    emit(snapshot)
                    // Deadline is in-process only. Never request an alarm, a wake, or new sessions here.
                    if (snapshot.expired.isNotEmpty()) {
                        withContext(Dispatchers.IO) {
                            entry.withLock {
                                for (key in snapshot.expired) {
                                    if (key !in grants.value) continue
                                    try {
                                        establishedBoot?.let { boot -> repository.reconcileNormalScheduleOnly(key) { tick(boot) } }
                                    } catch (cancelled: CancellationException) {
                                        throw cancelled
                                    } finally {
                                        grants.value -= key
                                    }
                                }
                            }
                        }
                    } else {
                        val wait = snapshot.remainingMillis ?: awaitCancellation()
                        delay(wait.coerceAtLeast(1L))
                    }
                }
            }
            .distinctUntilChanged()

    private fun tick(boot: Int) = ScheduleLeaseTick(readProcessClock(boot), zone())
}

internal data class OwnedScheduleCard(
    val key: ScheduleOnlySessionKey,
    val name: String,
    val verifiedInProcess: Boolean,
)

internal data class ScheduleMountSnapshot(
    val activeSet: ActiveProfileSet,
    val owned: List<OwnedScheduleCard> = emptyList(),
    val hasUnverifiedScheduleStorage: Boolean = false,
    val remainingMillis: Long? = null,
    val expired: Set<ScheduleOnlySessionKey> = emptySet(),
)
