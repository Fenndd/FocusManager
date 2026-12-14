package com.focusmanager.android

import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import java.util.Locale
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class LocalizationResourcesTest {

    @Test
    fun englishAndRussianResources_arePresentAndDistinctForUiText() {
        val baseContext = ApplicationProvider.getApplicationContext<Context>()
        val enContext = localizedContext(baseContext, Locale.ENGLISH)
        val ruContext = localizedContext(baseContext, Locale.forLanguageTag("ru"))

        val translatedStringIds = listOf(
            R.string.session_screen_title,
            R.string.session_screen_subtitle,
            R.string.session_toggle_label,
            R.string.session_toggle_description,
            R.string.session_status_active,
            R.string.session_status_inactive,
            R.string.session_service_active_note,
            R.string.session_service_inactive_note,
            R.string.session_never_updated,
            R.string.notification_channel_name,
            R.string.notification_channel_description,
            R.string.notification_title,
            R.string.notification_text,
        )

        for (resId in translatedStringIds) {
            val en = enContext.getString(resId)
            val ru = ruContext.getString(resId)
            assertTrue("English string must not be blank for $resId", en.isNotBlank())
            assertTrue("Russian string must not be blank for $resId", ru.isNotBlank())
            assertNotEquals("Russian string should be localized for $resId", en, ru)
        }

        val enFormatted = enContext.getString(R.string.session_last_updated, "12:00")
        val ruFormatted = ruContext.getString(R.string.session_last_updated, "12:00")
        assertFalse(enFormatted.isBlank())
        assertFalse(ruFormatted.isBlank())
        assertNotEquals(enFormatted, ruFormatted)
    }

    private fun localizedContext(base: Context, locale: Locale): Context {
        val config = Configuration(base.resources.configuration)
        config.setLocale(locale)
        return base.createConfigurationContext(config)
    }
}
