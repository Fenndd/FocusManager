package com.focusmanager.android.ui.statistics

import android.app.Application
import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import java.util.Locale
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class StatisticsLabelsTest {
    @Test
    fun everySemanticLabelHasNonemptyEnglishAndRussianResources() {
        val base = ApplicationProvider.getApplicationContext<Context>()
        val en = localizedContext(base, Locale.ENGLISH)
        val ru = localizedContext(base, Locale.forLanguageTag("ru"))
        for (label in StatisticsLabel.entries) {
            val enText = en.getString(label.resource)
            val ruText = ru.getString(label.resource)
            assertTrue("Empty localization: $label", enText.isNotBlank() && ruText.isNotBlank())
            assertNotEquals("Untranslated resource: $label", enText, ruText)
        }
    }

    private fun localizedContext(base: Context, locale: Locale): Context =
        base.createConfigurationContext(Configuration(base.resources.configuration).apply { setLocale(locale) })
}
