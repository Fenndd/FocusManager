package com.focusmanager.android.ui.statistics

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Card
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.focusmanager.android.R
import java.time.DayOfWeek
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.time.temporal.ChronoUnit

private val civilDateInput = Regex("[0-9]{4}-[0-9]{2}-[0-9]{2}")

/** A view filter, not a calendar observation or a request to change retained records. */
internal data class StatisticsRangeSelection(val date: LocalDate, val span: StatisticsSpan) {
    fun previous(): StatisticsRangeSelection? = move(-1)
    fun next(): StatisticsRangeSelection? = move(1)

    fun jump(input: String): StatisticsRangeSelection? {
        val text = input.trim()
        if (!civilDateInput.matches(text)) return null
        val parsed = try {
            LocalDate.parse(text)
        } catch (_: DateTimeParseException) {
            return null
        }
        return parsed.takeIf { it.year in 1..9999 }?.let { copy(date = it) }
    }

    /** Do not label an older asynchronously supplied snapshot with a newer pending selection. */
    fun matches(period: UsagePeriodView): Boolean = when (span) {
        StatisticsSpan.DAY -> period.startDate == date && period.endDate == date
        StatisticsSpan.WEEK ->
            period.startDate.dayOfWeek == DayOfWeek.MONDAY &&
                ChronoUnit.DAYS.between(period.startDate, period.endDate) == 6L &&
                !date.isBefore(period.startDate) && !date.isAfter(period.endDate)
    }

    private fun move(amount: Long): StatisticsRangeSelection? {
        if (date.year !in 1..9999) return null
        val moved = when (span) {
            StatisticsSpan.DAY -> date.plusDays(amount)
            StatisticsSpan.WEEK -> date.plusWeeks(amount)
        }
        return moved.takeIf { it.year in 1..9999 }?.let { copy(date = it) }
    }
}

/** Only the two view fields change. Previously authorized evidence remains keyed to its own date. */
internal fun StatisticsQuery.withRange(range: StatisticsRangeSelection): StatisticsQuery =
    copy(selectedDate = range.date, span = range.span)

/** The host supplies the selection with the same Ready data and handles the view-only intent. */
internal class StatisticsRangeInput(
    val selection: StatisticsRangeSelection,
    val onSelection: (StatisticsRangeSelection) -> Unit,
)

@Composable
internal fun StatisticsRangeControls(input: StatisticsRangeInput, formattedDate: DateTimeFormatter) {
    val selection = input.selection
    val previous = selection.previous()
    val next = selection.next()
    var picking by remember(selection) { mutableStateOf(false) }
    val select: (StatisticsRangeSelection) -> Unit = {
        if (it != selection) input.onSelection(it)
    }

    Card(Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(12.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp),
        ) {
            Text(
                stringResource(R.string.statistics_range_title),
                modifier = Modifier.semantics { heading() },
                style = MaterialTheme.typography.titleMedium,
            )
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                FilterChip(
                    selected = selection.span == StatisticsSpan.DAY,
                    onClick = { select(selection.copy(span = StatisticsSpan.DAY)) },
                    label = { Text(stringResource(R.string.statistics_range_day)) },
                )
                FilterChip(
                    selected = selection.span == StatisticsSpan.WEEK,
                    onClick = { select(selection.copy(span = StatisticsSpan.WEEK)) },
                    label = { Text(stringResource(R.string.statistics_range_week)) },
                )
            }
            Text(stringResource(R.string.statistics_range_selected, formattedDate.format(selection.date)))
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedButton(
                    onClick = { previous?.let(select) },
                    enabled = previous != null,
                    modifier = Modifier.weight(1f),
                ) {
                    Text(stringResource(R.string.statistics_range_previous))
                }
                OutlinedButton(
                    onClick = { next?.let(select) },
                    enabled = next != null,
                    modifier = Modifier.weight(1f),
                ) {
                    Text(stringResource(R.string.statistics_range_next))
                }
            }
            TextButton(onClick = { picking = true }) {
                Text(stringResource(R.string.statistics_range_jump))
            }
        }
    }

    if (picking) {
        StatisticsDateJumpDialog(
            selection = selection,
            onDismiss = { picking = false },
            onSelection = {
                picking = false
                select(it)
            },
        )
    }
}

@Composable
private fun StatisticsDateJumpDialog(
    selection: StatisticsRangeSelection,
    onDismiss: () -> Unit,
    onSelection: (StatisticsRangeSelection) -> Unit,
) {
    // The draft stays local to the dialog; dismissing it sends no intent.
    var enteredDate by remember(selection) { mutableStateOf(selection.date.toString()) }
    var triedToApply by remember(selection) { mutableStateOf(false) }
    val parsed = selection.jump(enteredDate)
    val invalid = triedToApply && parsed == null

    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.statistics_range_jump)) },
        text = {
            OutlinedTextField(
                value = enteredDate,
                onValueChange = { enteredDate = it },
                modifier = Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.statistics_range_date_input)) },
                supportingText = if (invalid) {
                    { Text(stringResource(R.string.statistics_range_invalid_date)) }
                } else {
                    null
                },
                isError = invalid,
                singleLine = true,
            )
        },
        confirmButton = {
            TextButton(onClick = {
                triedToApply = true
                parsed?.let(onSelection)
            }) {
                Text(stringResource(R.string.statistics_range_apply))
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) { Text(stringResource(R.string.statistics_range_cancel)) }
        },
    )
}
