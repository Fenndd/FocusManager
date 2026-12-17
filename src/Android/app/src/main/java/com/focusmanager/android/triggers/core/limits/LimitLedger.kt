package com.focusmanager.android.triggers.core.limits

import java.time.LocalDate
import java.util.UUID

enum class LimitTargetKind { APP, WEBSITE, GROUP }

/** Already canonicalized at capture; equal text in two target kinds remains two identities. */
data class LimitTarget(val kind: LimitTargetKind, val id: String) {
    val valid: Boolean get() = kind != LimitTargetKind.GROUP &&
        id.isNotBlank() && id.length <= 255 && id.none(Char::isISOControl)
}

/** A half-open span retaining its capture-time device date and boot, not its policy ID. */
data class UsageSpan(
    val date: LocalDate,
    val bootId: String,
    val startMillis: Long,
    val endMillis: Long,
) {
    init {
        require(validBootId(bootId) && startMillis >= 0 && endMillis > startMillis)
    }
}

internal fun validBootId(id: String): Boolean =
    id.isNotBlank() && id.length <= 128 && id.none(Char::isISOControl)

enum class LedgerRowStatus { MISSING, VALID, CORRUPT, UNSUPPORTED_VERSION }

internal val LedgerRowStatus.readable: Boolean
    get() = this == LedgerRowStatus.MISSING || this == LedgerRowStatus.VALID

data class UsageRead(val status: LedgerRowStatus, val spans: List<UsageSpan> = emptyList())

data class LaunchCounts(val launches: Long = 0, val denied: Long = 0) {
    init {
        require(launches >= 0 && denied >= 0)
    }
}

data class LaunchRead(val status: LedgerRowStatus, val counts: LaunchCounts = LaunchCounts())

data class LaunchReceipt(
    val eventId: UUID,
    val target: LimitTarget,
    val date: LocalDate,
    val outcome: LaunchOutcome,
) {
    init {
        require(outcome == LaunchOutcome.COUNTED || outcome == LaunchOutcome.DENIED)
    }
}

data class ReceiptRead(val status: LedgerRowStatus, val receipt: LaunchReceipt? = null)

data class LegacyLaunchRead(
    val status: LedgerRowStatus,
    val counts: LaunchCounts = LaunchCounts(),
    val attributedLimitIds: Set<String> = emptySet(),
)

data class LegacyCounterRead(val status: LedgerRowStatus, val value: Long = 0)

enum class LegacyCounter { USAGE, LAUNCHES, DENIED }

/** A store must distinguish missing from unreadable; unreadable rows are retained unchanged. */
interface LimitLedgerTransaction {
    fun readTargetUsage(target: LimitTarget, date: LocalDate): UsageRead

    /** Read same-boot overlapping or touching geometry, across all previously attributed dates. */
    fun readTouches(target: LimitTarget, span: UsageSpan): UsageRead

    fun updateUsage(target: LimitTarget, before: List<UsageSpan>, after: List<UsageSpan>)
    fun readLaunches(target: LimitTarget, date: LocalDate): LaunchRead
    fun writeLaunches(target: LimitTarget, date: LocalDate, counts: LaunchCounts)
    /** Missing has no payload; valid must include the requested event identity. */
    fun readReceipt(eventId: UUID): ReceiptRead
    fun writeReceipt(receipt: LaunchReceipt)
    fun readLegacyLaunches(target: LimitTarget, date: LocalDate): LegacyLaunchRead
    fun readLegacyCounter(limitId: String, date: LocalDate, counter: LegacyCounter): LegacyCounterRead
}

/** Device-local only. Reads and writes are atomic across all handles; a failure rolls the step back. */
interface LimitLedgerStore {
    suspend fun <T> transaction(work: (LimitLedgerTransaction) -> T): T
}

internal fun saturatingAdd(a: Long, b: Long): Long = if (b > Long.MAX_VALUE - a) Long.MAX_VALUE else a + b
