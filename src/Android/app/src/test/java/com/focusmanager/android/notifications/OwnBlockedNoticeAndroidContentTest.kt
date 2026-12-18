package com.focusmanager.android.notifications

import android.app.Application
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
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

    @Test
    @Config(sdk = [26], application = FocusManagerApplication::class)
    fun consecutiveOwnSubmissionsReplaceOnlyTheirSlotAndKeepTheSessionNotice() {
        val app = ApplicationProvider.getApplicationContext<FocusManagerApplication>()
        val manager = checkNotNull(app.getSystemService(NotificationManager::class.java))
        manager.createNotificationChannel(
            NotificationChannel(FocusSessionService.CHANNEL_ID, "Synthetic session", NotificationManager.IMPORTANCE_LOW),
        )
        manager.notify(
            FocusSessionService.NOTIFICATION_ID,
            Notification.Builder(app, FocusSessionService.CHANNEL_ID)
                .setSmallIcon(R.drawable.ic_stat_focus)
                .setContentTitle("Synthetic session")
                .build(),
        )

        val port = AndroidOwnBlockedNoticePort.forApplication(app)
        val first = BlockedNoticeText.APP_ON_BLOCKLIST
        val latest = BlockedNoticeText.APP_OUTSIDE_ALLOWLIST
        assertEquals(OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION, port.offer(first))
        val firstSlot = manager.activeNotifications.single { it.notification.channelId == OwnBlockedNoticeAndroidContent.CHANNEL_ID }
        assertEquals(app.getString(first.explanation), firstSlot.notification.extras.getCharSequence(Notification.EXTRA_TEXT))
        assertEquals(OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION, port.offer(latest))

        val active = manager.activeNotifications.toList()
        assertEquals(2, active.size)
        val session = active.single { it.notification.channelId == FocusSessionService.CHANNEL_ID }
        assertNull(session.tag)
        assertEquals(FocusSessionService.NOTIFICATION_ID, session.id)
        val own = active.single { it.notification.channelId == OwnBlockedNoticeAndroidContent.CHANNEL_ID }
        assertNotNull(own.tag)
        assertEquals(firstSlot.tag, own.tag)
        assertEquals(firstSlot.id, own.id)
        assertEquals(app.getString(latest.explanation), own.notification.extras.getCharSequence(Notification.EXTRA_TEXT))
    }

    private fun localizedContext(language: String): Context {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(app.resources.configuration).apply { setLocale(Locale.forLanguageTag(language)) }
        return app.createConfigurationContext(configuration)
    }
}
