package com.focusmanager.android.notifications

import android.app.Application
import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import java.util.Locale
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class BlockedNoticeResourcesTest {
    @Test
    fun everyReasonHasDistinctTranslatedExplanationAndDisplaysNoInput() {
        val en = localizedContext(Locale.ENGLISH)
        val ru = localizedContext(Locale.forLanguageTag("ru"))
        val explanations = listOf(en, ru).map { context ->
            BlockedNoticeText.entries.map { text ->
                val title = context.getString(text.title)
                val explanation = context.getString(text.explanation)
                assertTrue(title.isNotBlank())
                assertTrue(explanation.isNotBlank())
                assertNotEquals(title, explanation)
                assertFalse("%" in title || "%" in explanation)
                explanation
            }.also { assertEquals(BlockedNoticeText.entries.size, it.toSet().size) }
        }
        for (text in BlockedNoticeText.entries) {
            assertNotEquals(en.getString(text.title), ru.getString(text.title))
        }
        explanations[0].zip(explanations[1]).forEach { (english, russian) ->
            assertNotEquals(english, russian)
        }
        assertEquals(
            en.getString(BlockedNoticeText.APP_ON_BLOCKLIST.title),
            en.getString(BlockedNoticeText.APP_OUTSIDE_ALLOWLIST.title),
        )
    }

    private fun localizedContext(locale: Locale): Context {
        val base = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(base.resources.configuration).apply { setLocale(locale) }
        return base.createConfigurationContext(configuration)
    }
}
