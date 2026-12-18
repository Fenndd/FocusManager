package com.focusmanager.android.notifications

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
class BlockedNoticeSettingControlResourcesTest {
    @Test
    fun statusesAndExplicitRetryLabelsArePresentAndDistinctInBothLanguages() {
        val ids = listOf(
            R.string.blocked_notice_control_title,
            R.string.blocked_notice_control_loading,
            R.string.blocked_notice_control_default_on,
            R.string.blocked_notice_control_enabled,
            R.string.blocked_notice_control_disabled,
            R.string.blocked_notice_control_unavailable,
            R.string.blocked_notice_control_saving,
            R.string.blocked_notice_control_save_unconfirmed,
            R.string.blocked_notice_control_retry_read,
            R.string.blocked_notice_control_retry_on,
            R.string.blocked_notice_control_retry_off,
        )
        val enContext = localizedContext(Locale.ENGLISH)
        val ruContext = localizedContext(Locale.forLanguageTag("ru"))
        val english = ids.map { enContext.getString(it) }
        val russian = ids.map { ruContext.getString(it) }
        assertEquals(ids.size, english.toSet().size)
        assertEquals(ids.size, russian.toSet().size)
        english.zip(russian).forEach { (en, ru) ->
            assertTrue(en.isNotBlank())
            assertTrue(ru.isNotBlank())
            assertNotEquals(en, ru)
        }
    }

    private fun localizedContext(locale: Locale): Context {
        val base = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(base.resources.configuration).apply { setLocale(locale) }
        return base.createConfigurationContext(configuration)
    }
}
