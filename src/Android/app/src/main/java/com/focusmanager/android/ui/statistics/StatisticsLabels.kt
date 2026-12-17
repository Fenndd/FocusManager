package com.focusmanager.android.ui.statistics

import androidx.annotation.StringRes
import com.focusmanager.android.R
import com.focusmanager.android.statistics.SessionOutcome
import com.focusmanager.android.statistics.UsageUnavailableReason

/** Semantic labels only. Chart style, ordering and other screen product choices are not set here. */
internal enum class StatisticsLabel(@StringRes val resource: Int) {
    USAGE_ACCESS_DENIED(R.string.statistics_usage_access_denied),
    USAGE_ACCESS_REVOKED(R.string.statistics_usage_access_revoked),
    USAGE_ACCESS_UNKNOWN(R.string.statistics_usage_access_unknown),
    USAGE_INCOMPLETE(R.string.statistics_usage_incomplete),
    COMPLETED(R.string.statistics_session_completed),
    ENDED_EARLY(R.string.statistics_session_ended_early),
    EMERGENCY_EXIT(R.string.statistics_session_emergency_exit),
    INTERRUPTED(R.string.statistics_session_interrupted),
    OPEN_ENDED(R.string.statistics_session_open_ended),
    NO_PROFILE_NAME(R.string.statistics_session_profile_unavailable),
    READ_UNAVAILABLE(R.string.statistics_read_unavailable),
    EMPTY(R.string.statistics_empty),
}

internal fun UsageUnavailableReason.statisticsLabel(): StatisticsLabel = when (this) {
    UsageUnavailableReason.ACCESS_DENIED -> StatisticsLabel.USAGE_ACCESS_DENIED
    UsageUnavailableReason.ACCESS_REVOKED -> StatisticsLabel.USAGE_ACCESS_REVOKED
    UsageUnavailableReason.ACCESS_UNKNOWN -> StatisticsLabel.USAGE_ACCESS_UNKNOWN
    UsageUnavailableReason.INCOMPLETE_COVERAGE -> StatisticsLabel.USAGE_INCOMPLETE
}

internal fun SessionOutcome.statisticsLabel(): StatisticsLabel = when (this) {
    SessionOutcome.COMPLETED -> StatisticsLabel.COMPLETED
    SessionOutcome.ENDED_EARLY -> StatisticsLabel.ENDED_EARLY
    SessionOutcome.EMERGENCY_EXIT -> StatisticsLabel.EMERGENCY_EXIT
    SessionOutcome.INTERRUPTED -> StatisticsLabel.INTERRUPTED
}
