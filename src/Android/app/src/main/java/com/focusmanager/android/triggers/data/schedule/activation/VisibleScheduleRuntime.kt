package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.profiles.data.ActiveProfileSet
import com.focusmanager.android.profiles.data.ProfileRepository
import com.focusmanager.android.triggers.core.CoalescedElapsedWake
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.transformLatest
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** Local process admission; neither startup nor a sticky service can seed this grant. */
internal class VisibleScheduleRuntime(
    private val repository: ProfileRepository,
    private val readProcessClock: (Int) -> ProtectedTimeReading,
    private val zone: () -> ZoneId = ZoneId::systemDefault,
    private val newSessionId: () -> String = { UUID.randomUUID().toString() },
    private val expiryWake: CoalescedElapsedWake? = null,
    private val readCurrentBoot: () -> Int? = { null },
) {
    private val recoveryScope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val wakeChecks = Mutex()
    private val submittedExpiryWake = MutableStateFlow<ScheduleExpiryWakeOffer?>(null)
    private val visibleRefreshes = Channel<Int>(Channel.CONFLATED)
    private val visibleWakeWorker by lazy {
        recoveryScope.launch {
            for (boot in visibleRefreshes) {
                if (entry.withLock { establishedBoot != boot }) continue
                // Recheck the device boot outside both locks for a maintenance request queued
                // by a collector that may already be gone. A mismatched/unknown boot cannot act.
                val fresh = readCurrentBoot()
                wakeChecks.withLock {
                    if (fresh == boot) refreshExpiryWake(boot) else expiryWakeUnavailable()
                }
            }
        }
    }

    private fun requestExpiryRefresh(boot: Int) {
        visibleWakeWorker // Starts only after an authorized entry, never from application construction.
        visibleRefreshes.trySend(boot)
    }

    private val visibleEntries = Mutex()
    private val entry = Mutex()
    private val participantWatcher = Mutex()
    private val participantBoot = MutableStateFlow<Int?>(null)
    private val grants = MutableStateFlow<Set<ScheduleOnlySessionKey>>(emptySet())
    private var establishedBoot: Int? = null


    suspend fun refreshFromVisibleEntry(
        verifiedBoot: Int,
        forecast: Set<VisibleScheduleOpportunity>? = null,
        stillVisible: () -> Boolean,
    ) = withContext(Dispatchers.IO) {
        visibleEntries.withLock visible@ {
            if (!stillVisible() || verifiedBoot < 0) return@visible
            val authorized = entry.withLock {
                if (establishedBoot != null && establishedBoot != verifiedBoot) {
                    // A verified Android boot should not change during one process lifetime.
                    grants.value = emptySet()
                    participantBoot.value = null
                    false
                } else {
                    establishedBoot = verifiedBoot
                    participantBoot.value = verifiedBoot
                    true
                }
            }
            if (!authorized || !stillVisible()) return@visible
            for (key in repository.ownedScheduleKeys()) {
                if (!stillVisible()) return@visible
                entry.withLock {
                    if (stillVisible()) {
                        val result = repository.reconcileNormalScheduleOnly(key) { tick(verifiedBoot) }
                        if (result == ScheduleOnlySessionResult.Closed) grants.value -= key
                        if (stillVisible() && result is ScheduleOnlySessionResult.Holding) grants.value += key
                    }
                }
            }
            if (!stillVisible() || forecast?.isEmpty() == true) return@visible
            val reading = tick(verifiedBoot)
            val candidates = repository.openScheduleCandidates(reading)
            for ((definition, start) in candidates.standalone) {
                if (!stillVisible()) return@visible
                val opportunity = VisibleScheduleOpportunity(definition.profileId, definition.definitionRevision, start)
                if (forecast != null && opportunity !in forecast) continue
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
            for (key in candidates.participation) {
                if (!stillVisible()) return@visible
                if (forecast != null && key.opportunity() !in forecast) continue
                try {
                    // The Room transaction rechecks the exact ordinary UUID and raw timers. A lost
                    // anchor is not authorization to create a schedule-only session instead.
                    repository.admitExactOrdinaryScheduleParticipation(key) {
                        if (stillVisible()) tick(verifiedBoot) else ScheduleLeaseTick(ProtectedTimeReading(), null)
                    }
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (_: RuntimeException) {
                    // Optional participation cannot change ordinary recovery or enforcement.
                }
            }
        }
    }

    /**
     * Only the structured RESUMED child can hold this monitor. Awaiting a calendar hint does not
     * request Android wakeup; authored revision and visible clock signals just invalidate the hint.
     */
    suspend fun followVisibleCalendar(
        verifiedBoot: Int,
        calendarChanges: Flow<Unit>,
        stillVisible: () -> Boolean,
        requestForeground: () -> Unit,
    ): Unit = coroutineScope {
        launch { maintainOrdinaryParticipations() }
        val receipts = VisibleForegroundReceipts()
        var forecast: Set<VisibleScheduleOpportunity>? = null // The first pass is the regular resumed-entry recovery.
        var previouslyOpen = emptySet<VisibleScheduleOpportunity>()
        combine(repository.observeAuthoredScheduleChanges(), calendarChanges) { _, _ -> Unit }.collectLatest {
            var semanticInvalidation = true
            while (stillVisible()) {
                val prior = forecast
                val before = tick(verifiedBoot)
                val due = prior?.let { dueVisibleScheduleOpportunities(it, before) }
                val observed = try {
                    withContext(Dispatchers.IO) { repository.authoredSchedulePlan(before) }
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (fault: RuntimeException) {
                    if (prior != null) throw fault else null // Do not delay the original entry on observing a hint.
                }
                val newlyOpen = if (semanticInvalidation) observed?.newlyOpenedSince(previouslyOpen).orEmpty() else emptySet()
                try {
                    refreshFromVisibleEntry(verifiedBoot, due?.plus(newlyOpen), stillVisible)
                } finally {
                    // A pause can race the Room commit. An application-owned, conflated refresh
                    // looks only for rows that actually committed, never a new calendar opening.
                    requestExpiryRefresh(verifiedBoot)
                }
                semanticInvalidation = false
                if (observed != null) previouslyOpen = observed.open
                // A checked opening is consumed even if an ordinary session prevented admission.
                // Preserve only prior openings that may cross during this pass.
                val unexamined = prior.orEmpty() - due.orEmpty()
                forecast = unexamined
                if (!stillVisible()) return@collectLatest
                val verified = current().owned.filter(OwnedScheduleCard::verifiedInProcess)
                    .mapTo(linkedSetOf(), OwnedScheduleCard::key)
                val unrequested = receipts.unrequested(verified)
                if (unrequested.isNotEmpty() && stillVisible()) {
                    try {
                        requestForeground()
                    } catch (_: IllegalStateException) {
                        // An OS refusal does not turn a verified storage lease into confirmed blocking.
                    } catch (_: SecurityException) {
                        // Reconsider on a new visible entry or a new exact owner, not a short retry loop.
                    }
                    receipts.recordAttempt(unrequested)
                }
                if (!stillVisible()) return@collectLatest
                val at = tick(verifiedBoot)
                val next = withContext(Dispatchers.IO) { repository.authoredSchedulePlan(at) }
                if (observed == null) previouslyOpen = next.open
                // An opening may appear after the admission sample but before rebuilding the
                // future plan. Carry that exact new key for one bounded pass, even on first entry.
                val openedDuringPass = observed?.let { next.newlyOpenedSince(it.open) }.orEmpty()
                val crossed = dueVisibleScheduleOpportunities(unexamined, at) + openedDuringPass
                forecast = next.upcoming + crossed
                val wait = if (crossed.isNotEmpty()) VISIBLY_CROSSED_BOUNDARY_WAIT_MILLIS else
                    visibleScheduleWait(at, tick(verifiedBoot), next.upcoming.minOfOrNull(VisibleScheduleOpportunity::startsAt))
                        ?: awaitCancellation()
                delay(wait)
            }
        }
    }

    /**
     * Called only by RESUMED or an already-running own FGS. At most one watcher holds the lease.
     * Stable Room identities handle pause-after-commit; this path cannot insert or request a service.
     */
    suspend fun maintainOrdinaryParticipations(): Unit = withContext(Dispatchers.IO) {
        participantWatcher.withLock {
            participantBoot.collectLatest boot@ { boot ->
                if (boot == null) return@boot
                try {
                    repository.observeOrdinaryScheduleParticipants().collectLatest { keys ->
                        while (keys.isNotEmpty()) {
                            var wait: Long? = null
                            for (key in keys) {
                                val result = try {
                                    repository.maintainExactOrdinaryScheduleParticipation(key) {
                                        ScheduleLeaseTick(
                                            if (participantBoot.value == boot) readProcessClock(boot) else ProtectedTimeReading(),
                                            deviceZone = null,
                                        )
                                    }
                                } catch (cancelled: CancellationException) {
                                    throw cancelled
                                } catch (_: RuntimeException) {
                                    ScheduleLeaseResult.Unavailable
                                }
                                if (result is ScheduleLeaseResult.Holding) {
                                    wait = minOf(wait ?: result.remainingMillis, result.remainingMillis)
                                }
                            }
                            // Unknown/old-boot leases neither poll nor disappear. A changed durable
                            // identity or visible/FGS lifetime can cause a new verification.
                            delay(wait?.coerceAtLeast(1L) ?: awaitCancellation())
                        }
                    }
                } catch (cancelled: CancellationException) {
                    throw cancelled
                } catch (_: RuntimeException) {
                    // A fault in optional maintenance must not cancel the caller's ordinary scope.
                    awaitCancellation()
                }
            }
        }
    }

    suspend fun end(key: ScheduleOnlySessionKey): ScheduleOnlySessionResult = withContext(Dispatchers.IO) {
        entry.withLock {
            repository.endNormalScheduleOnly(key).also { result ->
                if (result == ScheduleOnlySessionResult.Closed) {
                    grants.value -= key
                    establishedBoot?.let(::requestExpiryRefresh)
                }
            }
        }
    }

    /** A cold process may maintain deadlines, never establish visibility or restore an enforcement grant. */
    fun beginExpiryWake() = recoveryScope.async {
        // BOOT_COUNT may call a blocking provider. Never read it while holding the runtime/Room lock.
        val boot = readCurrentBoot()?.takeIf { it >= 0 }
        wakeChecks.withLock {
            expiryWake?.delivered()
            submittedExpiryWake.value = null
            if (boot == null) expiryWakeUnavailable() else refreshExpiryWake(boot)
        }
        Unit
    }

    /** Never call a platform alarm with the foreground projection gate held. */
    private suspend fun refreshExpiryWake(boot: Int) {
        try {
            val plan = repository.maintainScheduleOnlyExpiries { readProcessClock(boot) }
            if (plan.expired.isNotEmpty()) entry.withLock { grants.value -= plan.expired }
            expiryWake?.update(plan.wake?.elapsedDeadline, plan.incomplete)
            submittedExpiryWake.value = plan.submittedWake(expiryWake?.state?.value)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            expiryWakeUnavailable()
        }
    }

    private fun expiryWakeUnavailable() {
        expiryWake?.unavailable()
        submittedExpiryWake.value = null
    }

    suspend fun current(): ScheduleMountSnapshot = mountSnapshot(settleGrantedExpiry = false)

    suspend fun currentActiveSet(): ActiveProfileSet = current().activeSet

    /** Recheck a queued empty observation before the last FGS stops; never trust it as current. */
    suspend fun mayStopAfterScheduleSettlement(): Boolean {
        val settled = mountSnapshot(settleGrantedExpiry = true)
        if (settled.activeSet.hasEnforcementOwners) return false
        check(!settled.hasUnsettledGrantedOwner) { "A granted schedule could not be verified or settled" }
        return true
    }

    private suspend fun mountSnapshot(settleGrantedExpiry: Boolean): ScheduleMountSnapshot = withContext(Dispatchers.IO) {
        // Serialize with admission and End; clear grants only after the Room terminal is committed.
        entry.withLock {
            val boot = establishedBoot
            val granted = grants.value
            val clock = boot?.takeIf { granted.isNotEmpty() }?.let { b -> { readProcessClock(b) } }
            val snapshot = repository.scheduleMountSnapshot(granted, clock, settleGrantedExpiry)
            if (!settleGrantedExpiry || snapshot.expired.isEmpty()) snapshot else {
                grants.value -= snapshot.expired
                boot?.let(::requestExpiryRefresh)
                snapshot.copy(expired = emptySet())
            }
        }
    }

    fun observe(): Flow<ScheduleMountSnapshot> = observeReconciled().distinctUntilChanged()

    fun observeForProfileStatus(): Flow<ScheduleMountSnapshot> =
        combine(observe(), submittedExpiryWake) { snapshot, wake ->
            snapshot.copy(owned = snapshot.owned.map { card ->
                card.copy(expiryWakeStatus = scheduleExpiryWakeStatus(
                    card.key, card.verifiedInProcess, card.elapsedExpiryDeadline, wake,
                ))
            })
        }.distinctUntilChanged()

    fun observeForForeground(): Flow<ActiveProfileSet?> = observeReconciled()
        .map(ScheduleMountSnapshot::activeSetForForegroundOrNull)
        // If a race vetoed the last stop, a new authoritative empty read must be able to
        // retry it even when an intermediate grant/invalidation was conflated by Room.
        .distinctUntilChanged { earlier, later -> earlier == later && later?.hasEnforcementOwners != false }

    @OptIn(ExperimentalCoroutinesApi::class)
    private fun observeReconciled(): Flow<ScheduleMountSnapshot> =
        combine(repository.observeScheduleMountChanges(), grants) { _, _ -> Unit }
            .transformLatest {
                while (true) {
                    val snapshot = mountSnapshot(settleGrantedExpiry = true)
                    emit(snapshot)
                    // Unavailable/unstable clock evidence does not justify a polling loop.
                    val wait = snapshot.remainingMillis ?: awaitCancellation()
                    delay(wait.coerceAtLeast(1L))
                }
            }

    private fun tick(boot: Int) = ScheduleLeaseTick(readProcessClock(boot), zone())
}

internal data class OwnedScheduleCard(
    val key: ScheduleOnlySessionKey,
    val name: String,
    val verifiedInProcess: Boolean,
    val elapsedExpiryDeadline: Long? = null,
    val expiryWakeStatus: ScheduleExpiryWakeStatus? = null,
)

internal data class ScheduleMountSnapshot(
    val activeSet: ActiveProfileSet,
    val owned: List<OwnedScheduleCard> = emptyList(),
    val hasUnverifiedScheduleStorage: Boolean = false,
    val remainingMillis: Long? = null,
    val expired: Set<ScheduleOnlySessionKey> = emptySet(),
    val hasUnsettledGrantedOwner: Boolean = false,
) {
    // Preserve unavailable -> confirmed empty across the service's distinctUntilChanged().
    fun activeSetForForegroundOrNull(): ActiveProfileSet? =
        activeSet.takeUnless { hasUnsettledGrantedOwner && !it.hasEnforcementOwners }
}
