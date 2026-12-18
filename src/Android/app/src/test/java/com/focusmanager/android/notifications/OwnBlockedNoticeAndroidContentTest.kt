package com.focusmanager.android.notifications

import android.app.Application
import android.app.Notification
import android.app.NotificationManager
import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.service.FocusSessionService
import java.util.Locale
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class OwnBlockedNoticeAndroidContentTest {
    @Test
    fun dedicatedQuietChannelHasLocalizedCopyAndIsNotTheSessionChannel() {
        val en = OwnBlockedNoticeAndroidContent.channel(localizedContext("en"))
        val ru = OwnBlockedNoticeAndroidContent.channel(localizedContext("ru"))
        val id = "focus_blocking_notices"
        assertEquals(id, en.id)
        assertEquals(id, ru.id)
        assertNotEquals(FocusSessionService.CHANNEL_ID, id)
        assertEquals(NotificationManager.IMPORTANCE_LOW, en.importance)
        assertEquals(NotificationManager.IMPORTANCE_LOW, ru.importance)
        assertFalse(en.canShowBadge())
        assertFalse(ru.canShowBadge())
        assertNotEquals(en.name.toString(), ru.name.toString())
        assertNotEquals(en.description, ru.description)
        assertTrue(ru.name?.any { it in '\u0400'..'\u04ff' } == true)
        assertTrue(ru.description.orEmpty().any { it in '\u0400'..'\u04ff' })
    }

    @Test
    fun everyReasonIsInertLocalOnlyAndContainsOnlyLocalizedCategoryAndReasonCopy() {
        for (locale in listOf("en", "ru")) {
            val context = localizedContext(locale)
            for (text in BlockedNoticeText.entries) {
                val notice = OwnBlockedNoticeAndroidContent.notification(context, text)
                assertEquals(OwnBlockedNoticeAndroidContent.CHANNEL_ID, notice.channelId)
                assertEquals(context.getString(text.title), notice.extras.getCharSequence(Notification.EXTRA_TITLE).toString())
                assertEquals(context.getString(text.explanation), notice.extras.getCharSequence(Notification.EXTRA_TEXT).toString())
                assertEquals(Notification.VISIBILITY_SECRET, notice.visibility)
                assertTrue((notice.flags and Notification.FLAG_LOCAL_ONLY) != 0)
                assertEquals(0, notice.flags and Notification.FLAG_ONGOING_EVENT)
                assertNotNull(notice.smallIcon)
                assertTrue(notice.actions.isNullOrEmpty())
                assertNull(notice.contentIntent)
                assertNull(notice.deleteIntent)
                assertNull(notice.fullScreenIntent)
            }
        }
    }

    private fun localizedContext(language: String): Context {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(app.resources.configuration).apply { setLocale(Locale.forLanguageTag(language)) }
        return app.createConfigurationContext(configuration)
    }
}
