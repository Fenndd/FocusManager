package com.focusmanager.android.ui.statistics

import android.app.Application
import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.R
import java.util.Locale
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class StatisticsScreenResourcesTest {
    @Test
    fun newPanelCopyResolvesInEnglishAndRussianWithoutFallback() {
        val en = locale("en")
        val ru = locale("ru")
        val exactResourceIds = listOf(
            R.string.statistics_title,
            R.string.statistics_not_loaded,
            R.string.statistics_loading,
            R.string.statistics_usage_title,
            R.string.statistics_period_current,
            R.string.statistics_period_previous,
            R.string.statistics_date_range,
            R.string.statistics_usage_total,
            R.string.statistics_usage_total_unavailable,
            R.string.statistics_sessions_title,
            R.string.statistics_session_planned,
            R.string.statistics_session_actual,
            R.string.statistics_attempts_title,
            R.string.statistics_progress_title,
            R.string.statistics_total_focused,
            R.string.statistics_current_streak,
            R.string.statistics_best_streak,
            R.string.statistics_progress_empty,
            R.string.statistics_duration_hms,
            R.string.statistics_duration_ms,
            R.string.statistics_duration_s,
            R.string.statistics_range_title,
            R.string.statistics_range_day,
            R.string.statistics_range_week,
            R.string.statistics_range_selected,
            R.string.statistics_range_previous,
            R.string.statistics_range_next,
            R.string.statistics_range_jump,
            R.string.statistics_range_date_input,
            R.string.statistics_range_invalid_date,
            R.string.statistics_range_apply,
            R.string.statistics_range_cancel,
        )
        for (id in exactResourceIds) {
            assertTrue(en.getString(id).isNotBlank())
            assertTrue(ru.getString(id).any { it in 'А'..'я' })
            assertNotEquals(en.getString(id), ru.getString(id))
        }
        assertEquals("Selected date: 3 Jan 2020", en.getString(R.string.statistics_range_selected, "3 Jan 2020"))
        assertEquals("Выбранная дата: 3 янв. 2020", ru.getString(R.string.statistics_range_selected, "3 янв. 2020"))
        // This punctuation-only template deliberately matches in both locales.
        assertEquals("example.synthetic: 17", en.getString(R.string.statistics_app_duration, "example.synthetic", "17"))
        assertEquals("example.synthetic: 17", ru.getString(R.string.statistics_app_duration, "example.synthetic", "17"))
    }

    @Test
    fun durationAndQuantityFormatsUseExactlyTheProvidedValues() {
        val en = locale("en")
        val ru = locale("ru")
        val elapsed = statisticsDurationText(3662)
        assertEquals("1 h 1 min 2 s", en.getString(elapsed.resource, *elapsed.parts.toTypedArray()))
        assertEquals("1 ч 1 мин 2 с", ru.getString(elapsed.resource, *elapsed.parts.toTypedArray()))
        assertEquals("0 s", en.getString(R.string.statistics_duration_s, 0L))
        assertEquals("0 с", ru.getString(R.string.statistics_duration_s, 0L))
        assertEquals("1 attempt", en.resources.getQuantityString(R.plurals.statistics_attempt_count, 1, 1))
        assertEquals("2 attempts", en.resources.getQuantityString(R.plurals.statistics_attempt_count, 2, 2))
        assertEquals("1 попытка", ru.resources.getQuantityString(R.plurals.statistics_attempt_count, 1, 1))
        assertEquals("2 попытки", ru.resources.getQuantityString(R.plurals.statistics_attempt_count, 2, 2))
        assertEquals("5 попыток", ru.resources.getQuantityString(R.plurals.statistics_attempt_count, 5, 5))
        assertEquals("1 day", en.resources.getQuantityString(R.plurals.statistics_streak_days, 1, 1))
        assertEquals("2 days", en.resources.getQuantityString(R.plurals.statistics_streak_days, 2, 2))
        assertEquals("1 день", ru.resources.getQuantityString(R.plurals.statistics_streak_days, 1, 1))
        assertEquals("2 дня", ru.resources.getQuantityString(R.plurals.statistics_streak_days, 2, 2))
        assertEquals("5 дней", ru.resources.getQuantityString(R.plurals.statistics_streak_days, 5, 5))
    }

    private fun locale(tag: String): Context {
        val base = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(base.resources.configuration).apply { setLocale(Locale.forLanguageTag(tag)) }
        return base.createConfigurationContext(configuration)
    }
}
