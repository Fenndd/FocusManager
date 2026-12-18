package com.focusmanager.android.permissions

import android.app.Application
import android.content.Context
import android.content.res.Configuration
import android.provider.Settings
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.R
import com.focusmanager.android.permissions.FeatureUse.ACTIVE
import com.focusmanager.android.permissions.FeatureUse.NOT_REQUESTED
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
class PermissionStatusResourcesTest {
    @Test
    fun allPresentationResourcesResolveInEnglishAndRussianWithoutFallback() {
        val en = locale("en")
        val ru = locale("ru")
        val baseline = permissionFacts(36)
        val snapshots = listOf(
            baseline,
            permissionFacts(29).copy(notificationsEnabled = false),
            PermissionObservations(36),
            baseline.copy(usageAccess = false),
            baseline.copy(overlayAllowed = false),
            baseline.copy(overlayAllowed = false, appAccessibilityConsent = null, appAccessibilityConnected = null),
            baseline.copy(appAccessibilityConsent = true), // Disconnected.
            baseline.copy(appAccessibilityConsent = true, appAccessibilityConnected = true, usageAccess = false),
            baseline.copy(notificationPermission = false, notificationsEnabled = false,
                sessionNotificationChannelEnabled = false, batteryOptimizationExempt = false),
        )
        val ids = snapshots
            .flatMap { facts -> listOf(NOT_REQUESTED, ACTIVE).flatMap { use ->
                PermissionStatusPresentation.rows(AndroidCapabilityDiagnostics.evaluate(use, use, facts))
            } }
            .flatMap { listOf(it.titleRes, it.detailRes) }.toSet()
        assertEquals(35, ids.size)
        for (id in ids) {
            val english = en.getString(id)
            val russian = ru.getString(id)
            assertTrue("Empty English string for $id", english.isNotBlank())
            assertTrue("Missing Russian localization for $id", russian.any { it in 'А'..'я' })
            assertNotEquals(english, russian)
        }
    }

    @Test
    fun bilingualWarningsNameSpecificEffectsWithoutClaimingLiveBlocking() {
        val en = locale("en")
        val ru = locale("ru")
        fun check(id: Int, english: List<String>, russian: List<String>) {
            for ((resources, phrases) in listOf(en to english, ru to russian)) {
                val text = resources.getString(id)
                for (phrase in phrases) assertTrue("Missing '$phrase' in $text", text.contains(phrase, ignoreCase = true))
            }
        }
        check(R.string.permission_status_app_candidate,
            listOf("detect apps", "actual blocking has not been verified"),
            listOf("обнаружения", "фактическая блокировка не проверена"))
        check(R.string.permission_status_app_switches_only,
            listOf("without Usage Access", "before the next observed switch", "not been verified"),
            listOf("без доступа к статистике использования", "до следующего обнаруженного переключения", "не проверена"))
        check(R.string.permission_status_overlay_conditionally_missing,
            listOf("not granted", "if app Accessibility cannot be used", "blocking screen from the background"),
            listOf("не предоставлено", "если специальные возможности", "экран блокировки", "работает в фоне"))
        check(R.string.permission_status_notification_permission_missing,
            listOf("not granted", "session notification", "notification drawer"),
            listOf("не предоставлено", "уведомление о сеансе", "шторке"))
        check(R.string.permission_status_drawer_restricted,
            listOf("notification drawer", "does not establish whether app blocking works"),
            listOf("в шторке", "не показывает, работает ли блокировка приложений"))
        check(R.string.permission_status_battery_restricted,
            listOf("may interrupt background operation", "does not show whether blocking is active"),
            listOf("может прерывать работу в фоне", "не показывает, действует ли блокировка"))
        check(R.string.permission_status_website_unavailable,
            listOf("website filtering is unavailable", "does not enable website filtering"),
            listOf("фильтрация сайтов недоступна", "не включает фильтрацию сайтов"))
    }

    @Test
    fun screenHeaderAndActiveScopeAreLocalizedWithoutConfirmingBlocking() {
        val en = locale("en")
        val ru = locale("ru")
        assertEquals("Permissions & Protection Status", en.getString(R.string.permission_status_screen_title))
        assertEquals("Разрешения и состояние защиты", ru.getString(R.string.permission_status_screen_title))
        val english = en.getString(R.string.permission_status_screen_scope)
        val russian = ru.getString(R.string.permission_status_screen_scope)
        assertTrue(english.contains("does not confirm that app blocking is active"))
        assertTrue(russian.contains("не подтверждают, что блокировка приложений действует"))
        assertNotEquals(english, russian)
        for (id in listOf(R.string.permission_status_active_scope, R.string.permission_status_active_rules_unknown)) {
            assertTrue(en.getString(id).contains("active sessions"))
            assertTrue(ru.getString(id).contains("активн"))
            assertNotEquals(en.getString(id), ru.getString(id))
        }
    }

    @Test
    fun guidanceIsLocalizedAndKeepsTheTwoAccessibilityPurposesSeparate() {
        val en = locale("en")
        val ru = locale("ru")
        val ids = listOf(
            R.string.permission_guide_home_hint, R.string.permission_guide_show, R.string.permission_guide_hide,
            R.string.permission_guide_current_heading, R.string.permission_guide_baseline,
            R.string.permission_guide_overlay, R.string.permission_guide_accessibility, R.string.permission_guide_restricted_settings,
            R.string.permission_guide_settings_action_help,
        )
        for (id in ids) {
            assertTrue(en.getString(id).isNotBlank())
            assertTrue(ru.getString(id).any { it in 'А'..'я' })
            assertNotEquals(en.getString(id), ru.getString(id))
        }
        assertTrue(en.getString(R.string.permission_guide_accessibility).contains("does not enable website filtering"))
        assertTrue(ru.getString(R.string.permission_guide_accessibility).contains("не включает фильтрацию сайтов"))
    }


    @Test
    fun guideBuildsOnlyTheExistingOwnAppSettingsIntentsWithoutLaunching() {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val usage = StandardAppGrant.USAGE_ACCESS.settingsIntent(app)
        val overlay = StandardAppGrant.DISPLAY_OVER_APPS.settingsIntent(app)
        assertEquals(Settings.ACTION_USAGE_ACCESS_SETTINGS, usage.action)
        assertEquals(null, usage.data)
        assertEquals(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, overlay.action)
        assertEquals("package:${app.packageName}", overlay.dataString)
        assertEquals(null, usage.extras)
        assertEquals(null, overlay.extras)
        assertEquals(null, usage.component)
        assertEquals(null, overlay.component)
    }


    @Test
    fun notificationGuideTargetsOwnAppOrExactSessionChannelWithoutLaunching() {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val appIntent = SessionNotificationSettings.APP.settingsIntent(app)
        val sessionIntent = SessionNotificationSettings.SESSION_CHANNEL.settingsIntent(app)
        assertEquals(Settings.ACTION_APP_NOTIFICATION_SETTINGS, appIntent.action)
        assertEquals(Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS, sessionIntent.action)
        assertEquals(app.packageName, appIntent.getStringExtra(Settings.EXTRA_APP_PACKAGE))
        assertEquals(app.packageName, sessionIntent.getStringExtra(Settings.EXTRA_APP_PACKAGE))
        assertEquals(null, appIntent.getStringExtra(Settings.EXTRA_CHANNEL_ID))
        assertEquals("focus_session_status", sessionIntent.getStringExtra(Settings.EXTRA_CHANNEL_ID))
        assertEquals(setOf(Settings.EXTRA_APP_PACKAGE), appIntent.extras?.keySet())
        assertEquals(setOf(Settings.EXTRA_APP_PACKAGE, Settings.EXTRA_CHANNEL_ID), sessionIntent.extras?.keySet())
        assertEquals(null, appIntent.component)
        assertEquals(null, sessionIntent.component)
    }

    @Test
    fun sessionNotificationGuidanceIsLocalizedAndExplainsTheWiderAppSetting() {
        val en = locale("en")
        val ru = locale("ru")
        for (id in SessionNotificationSettings.entries.flatMap { listOf(it.reviewLabel, it.guidance) } +
            R.string.permission_notification_settings_unavailable
        ) {
            assertTrue(en.getString(id).isNotBlank())
            assertTrue(ru.getString(id).any { it in 'А'..'я' })
            assertNotEquals(en.getString(id), ru.getString(id))
        }
        assertTrue(en.getString(SessionNotificationSettings.APP.guidance).contains("whole app"))
        assertTrue(ru.getString(SessionNotificationSettings.APP.guidance).contains("всего приложения"))
    }


    @Test
    fun advancedProtectionCheckIsLocalizedWithoutClaimingAccessibilityAvailability() {
        val en = locale("en")
        val ru = locale("ru")
        for (id in listOf(
            R.string.permission_advanced_protection_title,
            R.string.permission_advanced_protection_description,
            R.string.permission_advanced_protection_check,
            R.string.permission_advanced_protection_checking,
            R.string.permission_advanced_protection_enabled,
            R.string.permission_advanced_protection_disabled,
            R.string.permission_advanced_protection_unknown,
        )) {
            assertTrue(en.getString(id).isNotBlank())
            assertTrue(ru.getString(id).any { it in 'А'..'я' })
            assertNotEquals(en.getString(id), ru.getString(id))
        }
        val enDescription = en.getString(R.string.permission_advanced_protection_description)
        val ruDescription = ru.getString(R.string.permission_advanced_protection_description)
        assertTrue(enDescription.contains("Android may record this check"))
        assertTrue(ruDescription.contains("Android может записать факт проверки"))
        assertTrue(enDescription.contains("does not verify Accessibility or website filtering"))
        assertTrue(ruDescription.contains("не подтверждает работу специальных возможностей или фильтрации сайтов"))
    }


    private fun locale(language: String): Context {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val config = Configuration(app.resources.configuration).apply { setLocale(Locale.forLanguageTag(language)) }
        return app.createConfigurationContext(config)
    }
}
