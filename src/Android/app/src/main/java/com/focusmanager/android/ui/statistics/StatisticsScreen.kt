package com.focusmanager.android.ui.statistics

import androidx.annotation.StringRes
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Card
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

/** Detached, read-only rendering. The caller owns the snapshot, date range and lifecycle. */
@Composable
internal fun StatisticsScreen(
    state: StatisticsViewState,
    modifier: Modifier = Modifier,
    rangeInput: StatisticsRangeInput? = null,
) {
    val locale = LocalConfiguration.current.locales[0]
    val date = remember(locale) { DateTimeFormatter.ofLocalizedDate(FormatStyle.MEDIUM).withLocale(locale) }

    LazyColumn(
        modifier = modifier.fillMaxSize(),
        contentPadding = PaddingValues(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        item { SectionTitle(R.string.statistics_title) }
        when (state) {
            StatisticsViewState.Idle -> item { Text(stringResource(R.string.statistics_not_loaded)) }
            StatisticsViewState.Loading -> item { Text(stringResource(R.string.statistics_loading)) }
            StatisticsViewState.ReadUnavailable -> item {
                Text(stringResource(StatisticsLabel.READ_UNAVAILABLE.resource))
            }
            is StatisticsViewState.Ready -> {
                rangeInput?.takeIf { it.selection.matches(state.panels.usage.current) }?.let { input ->
                    item { StatisticsRangeControls(input, date) }
                }
                panels(state.panels, date)
            }
        }
    }
}

private fun LazyListScope.panels(panels: StatisticsPanels, date: DateTimeFormatter) {
    val chart = StatisticsUsageChart(panels.usage)
    item { SectionTitle(R.string.statistics_usage_title) }
    usagePeriod(panels.usage.current, chart, date, R.string.statistics_period_current)
    usagePeriod(panels.usage.previous, chart, date, R.string.statistics_period_previous)

    item { SectionTitle(R.string.statistics_sessions_title) }
    if (panels.sessions.isEmpty()) item { EmptyRecords() }
    items(panels.sessions) { session ->
        RecordCard {
            Text(session.profileName ?: stringResource(StatisticsLabel.NO_PROFILE_NAME.resource))
            Text(date.format(session.completionDate))
            val planned = session.plannedSeconds?.let {
                stringResource(R.string.statistics_session_planned, duration(it.toLong()))
            } ?: stringResource(StatisticsLabel.OPEN_ENDED.resource)
            Text(planned)
            Text(stringResource(R.string.statistics_session_actual, duration(session.actualSeconds.toLong())))
            Text(stringResource(session.outcome.statisticsLabel().resource))
        }
    }

    item { SectionTitle(R.string.statistics_attempts_title) }
    if (panels.attempts.isEmpty()) item { EmptyRecords() }
    items(panels.attempts) { row ->
        RecordCard {
            Text(row.attempt.target)
            Text(date.format(row.date))
            Text(pluralStringResource(R.plurals.statistics_attempt_count, row.attempt.count, row.attempt.count))
        }
    }

    item { SectionTitle(R.string.statistics_progress_title) }
    val progress = panels.progress
    if (progress == null) item { Text(stringResource(R.string.statistics_progress_empty)) }
    else item {
        RecordCard {
            Text(stringResource(R.string.statistics_total_focused, duration(progress.totalFocusedSeconds)))
            Text(stringResource(R.string.statistics_current_streak, days(progress.currentStreakDays)))
            Text(stringResource(R.string.statistics_best_streak, days(progress.bestStreakDays)))
        }
    }
}

private fun LazyListScope.usagePeriod(
    period: UsagePeriodView,
    chart: StatisticsUsageChart,
    date: DateTimeFormatter,
    @StringRes title: Int,
) {
    item {
        RecordCard {
            SectionTitle(title)
            val start = date.format(period.startDate)
            val end = date.format(period.endDate)
            Text(if (period.startDate == period.endDate) start else stringResource(R.string.statistics_date_range, start, end))
            when (val total = period.total) {
                is UsageValue.Measured -> Text(stringResource(R.string.statistics_usage_total, duration(total.seconds)))
                is UsageValue.Unavailable -> {
                    Text(stringResource(R.string.statistics_usage_total_unavailable))
                    total.reasonLabels().forEach { Text(stringResource(it.resource)) }
                }
            }
        }
    }

    for (bucket in period.days) {
        when (val day = chart.day(bucket)) {
            is UsageChartDay.Measured -> {
                item {
                    RecordCard {
                        Text(date.format(day.date))
                        Text(duration(day.seconds))
                        DurationBar(day.fraction)
                    }
                }
                items(day.apps) { app ->
                    Text(
                        stringResource(R.string.statistics_app_duration, app.target, duration(app.durationSeconds)),
                        modifier = Modifier.padding(start = 16.dp),
                    )
                }
            }
            is UsageChartDay.Unavailable -> item {
                RecordCard {
                    Text(date.format(day.date))
                    day.labels.forEach { Text(stringResource(it.resource)) }
                }
            }
        }
    }
}

/** The date and exact text above this decorative bar are its accessible representation. */
@Composable
private fun DurationBar(fraction: Float) {
    val shape = RoundedCornerShape(percent = 50)
    Box(
        Modifier.fillMaxWidth().height(6.dp).background(MaterialTheme.colorScheme.surfaceVariant, shape),
    ) {
        if (fraction > 0f) {
            Box(Modifier.fillMaxWidth(fraction).fillMaxHeight().background(MaterialTheme.colorScheme.primary, shape))
        }
    }
}

@Composable
private fun SectionTitle(@StringRes title: Int) =
    Text(stringResource(title), Modifier.semantics { heading() }, style = MaterialTheme.typography.titleMedium)

@Composable
private fun RecordCard(content: @Composable ColumnScope.() -> Unit) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp),
            content = content,
        )
    }
}

@Composable
private fun EmptyRecords() = Text(stringResource(StatisticsLabel.EMPTY.resource))

@Composable
private fun duration(seconds: Long): String {
    val format = statisticsDurationText(seconds)
    return stringResource(format.resource, *format.parts.toTypedArray())
}

@Composable
private fun days(count: Int): String = pluralStringResource(R.plurals.statistics_streak_days, count, count)
