package com.focusmanager.android.protection.domain

import com.focusmanager.android.triggers.core.ProtectedClock
import java.time.DayOfWeek
import java.time.Instant
import java.time.LocalDate
import java.time.temporal.TemporalAdjusters

enum class AllowancePeriod { Day, Week }
enum class EmergencyIssue { StrictMissing, MaxUsesOutOfRange, DelayMinutesOutOfRange, UnknownPeriod }
enum class EmergencyState { Idle, Waiting, Granted, Cancelled, Denied }
enum class EmergencyDenial { None, Disabled, AllowanceExhausted, NotStrictSession, InvalidConfiguration, CalendarUnavailable, SettingsChanged, AllowanceUnavailable, SessionNotActive }
enum class EmergencyCommit { Committed, SettingsChanged, AllowanceUnavailable, AllowanceExhausted, SessionNotActive }

data class EmergencyConfig(
    val enabled: Boolean = true,
    val maxUsesPerPeriod: Int = 1,
    val period: AllowancePeriod = AllowancePeriod.Day,
    val delayMinutes: Int = 5,
) {
    fun validate(protection: ProtectionConfig? = null): List<EmergencyIssue> = buildList {
        if (protection?.level == ProtectionLevel.Strict && protection.strict == null) {
            add(EmergencyIssue.StrictMissing)
        } else {
            if (maxUsesPerPeriod !in 1..10) add(EmergencyIssue.MaxUsesOutOfRange)
            if (delayMinutes !in 1..60) add(EmergencyIssue.DelayMinutesOutOfRange)
        }
    }
}

fun interface DeviceCalendar { fun localDate(utc: Instant): LocalDate? }

data class EmergencyLedgerSnapshot(val usesByDate: Map<LocalDate, Int>?)

/** Restart restores only this session's wait under the same effective user-level policy. */
data class EmergencyWaitSnapshot(val sessionId: String, val settings: EmergencyConfig, val progress: VisibleWaitSnapshot)
data class AllowanceStatus(
    val deviceDate: LocalDate,
    val period: AllowancePeriod,
    val periodStartDate: LocalDate,
    val usedInPeriod: Int,
    val maxUsesPerPeriod: Int,
) {
    val isExhausted: Boolean get() = usedInPeriod >= maxUsesPerPeriod
}

/**
 * One local OS-user/device scope. T103 must compare expected settings, verify the selected session is
 * still active and atomically commit that session's end and the debit before returning [EmergencyCommit.Committed].
 */
interface EmergencyAllowance {
    val settings: EmergencyConfig
    val stateLost: Boolean
    fun status(deviceDate: LocalDate): AllowanceStatus?
    fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig): EmergencyCommit
}

/** In-memory quota fixture only; it does not end a host session or persist anything. */
class EmergencyLedger(
    override val settings: EmergencyConfig = EmergencyConfig(),
    saved: EmergencyLedgerSnapshot? = null,
) : EmergencyAllowance {
    private val uses = mutableMapOf<LocalDate, Int>()
    private val committedSessions = mutableSetOf<String>()
    override val stateLost: Boolean
    private val original = saved?.let { EmergencyLedgerSnapshot(it.usesByDate?.toMap()) }

    init {
        val counts = original?.usesByDate
        stateLost = saved != null && (counts == null || counts.values.any { it !in 0..10_000 })
        if (!stateLost && counts != null) uses.putAll(counts.filterValues { it > 0 })
    }

    @Synchronized
    override fun status(deviceDate: LocalDate): AllowanceStatus? {
        require(settings.validate().isEmpty()) { "Invalid emergency allowance configuration" }
        if (stateLost) return null
        val periodStart = when (settings.period) {
            AllowancePeriod.Day -> deviceDate
            AllowancePeriod.Week -> deviceDate.with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY))
        }
        val used = when (settings.period) {
            AllowancePeriod.Day -> uses[deviceDate] ?: 0
            AllowancePeriod.Week -> uses.entries.asSequence()
                .filter { it.key >= periodStart && it.key.toEpochDay() - periodStart.toEpochDay() < 7 }
                .sumOf { it.value.toLong() }.coerceAtMost(Int.MAX_VALUE.toLong()).toInt()
        }
        return AllowanceStatus(deviceDate, settings.period, periodStart, used, settings.maxUsesPerPeriod)
    }

    @Synchronized
    override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig): EmergencyCommit {
        if (settings != expectedSettings) return EmergencyCommit.SettingsChanged
        if (stateLost || settings.validate().isNotEmpty()) return EmergencyCommit.AllowanceUnavailable
        if (!settings.enabled || status(deviceDate)?.isExhausted != false) return EmergencyCommit.AllowanceExhausted
        if (sessionId.isBlank() || !committedSessions.add(sessionId)) return EmergencyCommit.SessionNotActive
        uses[deviceDate] = (uses[deviceDate] ?: 0) + 1
        return EmergencyCommit.Committed
    }

    @Synchronized
    fun snapshot() = if (stateLost) checkNotNull(original) else EmergencyLedgerSnapshot(uses.toMap())
}

data class EmergencyGrant(
    val sessionId: String,
    // Other restrictions owned by sessionId only; never another session's restrictions.
    val releaseOtherSessionRestrictions: Boolean,
    // Shared wire parity only; Android does not change Windows or Android system policies.
    val releaseAccountSwitchRestriction: Boolean,
    val grantedOnDeviceDate: LocalDate,
)
data class EmergencyStatus(
    val sessionId: String,
    val state: EmergencyState,
    val denial: EmergencyDenial,
    val wait: VisibleWaitProgress,
    val allowance: AllowanceStatus?,
    val grant: EmergencyGrant?,
    val stateLost: Boolean,
    val timeUnverified: Boolean,
)

class EmergencyExit(
    private val sessionId: String,
    private val protection: ProtectionConfig,
    private val clock: ProtectedClock,
    private val calendar: DeviceCalendar,
    private val ledger: EmergencyAllowance,
    private val freshnessMillis: Long = 5_000,
) {
    init {
        require(sessionId.isNotBlank() && freshnessMillis > 0) { "Invalid emergency exit parameters" }
    }

    private var state = EmergencyState.Idle
    private var denial = EmergencyDenial.None
    private var wait: VisibleWait? = null
    private var waitSettings: EmergencyConfig? = null
    private var finalWait: VisibleWaitProgress? = null
    private var finalStateLost = false
    private var finalTimeUnverified = false
    private var grant: EmergencyGrant? = null

    @Synchronized
    fun request(savedWait: EmergencyWaitSnapshot? = null): EmergencyStatus {
        if (state == EmergencyState.Waiting || state == EmergencyState.Granted) return status()
        finalWait = null
        finalStateLost = false
        finalTimeUnverified = false
        grant = null
        val settings = ledger.settings
        if (protection.level != ProtectionLevel.Strict) return deny(EmergencyDenial.NotStrictSession)
        if (settings.validate(protection).isNotEmpty()) return deny(EmergencyDenial.InvalidConfiguration)
        if (!settings.enabled) return deny(EmergencyDenial.Disabled)
        val day = deviceDate() ?: return deny(EmergencyDenial.CalendarUnavailable)
        if (ledger.stateLost) return deny(EmergencyDenial.AllowanceUnavailable)
        val allowance = ledger.status(day) ?: return deny(EmergencyDenial.AllowanceUnavailable)
        if (allowance.isExhausted) return deny(EmergencyDenial.AllowanceExhausted, allowance)
        if (savedWait != null && (savedWait.sessionId != sessionId || savedWait.settings != settings)) {
            return deny(EmergencyDenial.SettingsChanged, allowance)
        }
        wait = VisibleWait(clock, settings.delayMinutes * 60_000L, freshnessMillis, savedWait?.progress)
        waitSettings = settings
        state = EmergencyState.Waiting
        denial = EmergencyDenial.None
        return status(allowance)
    }

    @Synchronized
    fun reportScreen(screen: WaitScreenState): EmergencyStatus {
        wait?.report(screen)
        return status()
    }

    @Synchronized
    fun evaluate() = status()

    @Synchronized
    fun confirm(): EmergencyStatus {
        val pending = wait ?: return status()
        val progress = pending.evaluate()
        if (!progress.isComplete) return status()
        val settings = checkNotNull(waitSettings)
        if (ledger.settings != settings) return deny(EmergencyDenial.SettingsChanged)
        val day = deviceDate() ?: return deny(EmergencyDenial.CalendarUnavailable)
        if (ledger.stateLost || ledger.status(day) == null) return deny(EmergencyDenial.AllowanceUnavailable)
        when (ledger.tryCommit(sessionId, day, settings)) {
            EmergencyCommit.Committed -> Unit
            EmergencyCommit.SettingsChanged -> return deny(EmergencyDenial.SettingsChanged)
            EmergencyCommit.AllowanceUnavailable -> return deny(EmergencyDenial.AllowanceUnavailable)
            EmergencyCommit.AllowanceExhausted -> return deny(EmergencyDenial.AllowanceExhausted)
            EmergencyCommit.SessionNotActive -> return deny(EmergencyDenial.SessionNotActive)
        }
        finalWait = progress
        finalStateLost = pending.stateLost
        finalTimeUnverified = pending.timeUnverified
        wait = null
        state = EmergencyState.Granted
        waitSettings = null
        grant = EmergencyGrant(sessionId, true, protection.windowsAccountSwitchRestriction, day)
        return status()
    }

    @Synchronized
    fun cancel(): EmergencyStatus {
        if (state == EmergencyState.Waiting) {
            state = EmergencyState.Cancelled
            wait = null
            waitSettings = null
        }
        return status()
    }

    @Synchronized
    fun saveWait(): EmergencyWaitSnapshot? {
        val pending = wait ?: return null
        return EmergencyWaitSnapshot(sessionId, checkNotNull(waitSettings), pending.snapshot())
    }

    private fun deviceDate() = clock.read().wallClock?.let { calendar.localDate(it.utc) }

    private fun deny(reason: EmergencyDenial, allowance: AllowanceStatus? = null): EmergencyStatus {
        wait = null
        waitSettings = null
        state = EmergencyState.Denied
        denial = reason
        return status(allowance)
    }

    private fun status(precomputedAllowance: AllowanceStatus? = null): EmergencyStatus {
        val settings = ledger.settings
        val valid = protection.level == ProtectionLevel.Strict && settings.validate(protection).isEmpty()
        val required = if (valid) settings.delayMinutes * 60_000L else 0
        val progress = finalWait ?: wait?.evaluate() ?: VisibleWaitProgress(0, required, false)
        return EmergencyStatus(sessionId, state, denial, progress,
            precomputedAllowance ?: if (valid && !ledger.stateLost) deviceDate()?.let(ledger::status) else null,
            grant, finalStateLost || wait?.stateLost == true || ledger.stateLost, finalTimeUnverified || wait?.timeUnverified == true)
    }
}
