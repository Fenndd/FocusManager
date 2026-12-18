package com.focusmanager.android.triggers.data.schedule.activation

import com.focusmanager.android.triggers.core.schedule.ScheduleEvaluator
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.DateTimeException
import java.time.Instant

// DeviceLocalSession.triggerKind already defines this wire value. It is intentionally not accepted
// by the legacy Android active set, profile editor, or boot/foreground recovery.
internal const val SCHEDULE_ONLY_SESSION_SOURCE = "schedule"

internal data class ScheduleOnlySessionKey(
    val profileId: String,
    val sessionId: String,
    val occurrenceStartUtc: Instant,
)

internal data class ScheduleOnlyStartRequest(
    val key: ScheduleOnlySessionKey,
    val profileRevision: Long,
    val definitionRevision: Long,
)

internal data class ScheduleOnlySession(
    val key: ScheduleOnlySessionKey,
    val profileRevision: Long,
    val definitionRevision: Long,
    val remainingMillis: Long,
)

internal sealed interface ScheduleOnlySessionResult {
    data class Holding(val session: ScheduleOnlySession) : ScheduleOnlySessionResult
    data object Inactive : ScheduleOnlySessionResult
    data object Terminal : ScheduleOnlySessionResult
    data object Closed : ScheduleOnlySessionResult
    data object NoEligibleSession : ScheduleOnlySessionResult
    data object StaleDefinition : ScheduleOnlySessionResult
    data object Unavailable : ScheduleOnlySessionResult
}

internal sealed interface ScheduleOnlyAdmission {
    data class Opened(val clock: FiniteScheduleLeaseClock) : ScheduleOnlyAdmission
    data object Inactive : ScheduleOnlyAdmission
    data object Unavailable : ScheduleOnlyAdmission
}

/** Wall/zone only admit a finite window, also requiring the request's exact UTC occurrence. */
internal fun openExactScheduleOnlyWindow(
    windows: List<ScheduleWindow>,
    expectedStart: Instant,
    tick: ScheduleLeaseTick,
): ScheduleOnlyAdmission {
    val now = tick.time.wallClock?.utc ?: return ScheduleOnlyAdmission.Unavailable
    val zone = tick.deviceZone ?: return ScheduleOnlyAdmission.Unavailable
    val evaluated = try {
        ScheduleEvaluator.evaluateForScheduleOnly(windows, now, zone)
    } catch (_: DateTimeException) {
        return ScheduleOnlyAdmission.Unavailable
    }
    val occurrence = evaluated.current ?: return ScheduleOnlyAdmission.Inactive
    if (occurrence.startUtc != expectedStart) return ScheduleOnlyAdmission.Inactive
    return FiniteScheduleLeaseClock.openForScheduleOnly(evaluated, tick)?.let { ScheduleOnlyAdmission.Opened(it) }
        ?: ScheduleOnlyAdmission.Unavailable
}
