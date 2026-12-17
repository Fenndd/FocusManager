package com.focusmanager.android.ui.protection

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
class StrictDisclosureResourcesTest {
    private fun context(language: String): Context {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val config = Configuration(app.resources.configuration).apply { setLocale(Locale.forLanguageTag(language)) }
        return app.createConfigurationContext(config)
    }

    @Test
    fun everyDisclosureResourceResolvesWithoutRussianFallbackToEnglish() {
        val en = context("en")
        val ru = context("ru")
        val ids = StrictDisclosure.entries.map { it.titleRes } + StrictPath.entries.map { it.warningRes } +
            StrictDisclosure.INITIAL_SETUP.advancedProtectionNoticeRes
        assertEquals(8, ids.distinct().size)
        for (id in ids) {
            val english = en.getString(id)
            val russian = ru.getString(id)
            assertTrue(english.isNotBlank())
            assertTrue(russian.any { it in 'А'..'я' })
            assertNotEquals(english, russian)
        }
    }

    @Test
    fun warningsNameActualLimitsInBothLanguagesWithoutClaimingProtection() {
        val en = context("en")
        val ru = context("ru")
        fun check(id: Int, english: List<String>, russian: List<String>) {
            for ((resources, phrases) in listOf(en to english, ru to russian)) {
                val text = resources.getString(id)
                for (phrase in phrases) assertTrue("Missing '$phrase' in $text", text.contains(phrase, ignoreCase = true))
            }
        }
        check(StrictPath.PREVENT_REMOVAL.warningRes,
            listOf("cannot prevent uninstallation", "clearing its storage"),
            listOf("не может запретить удаление", "очистке его данных"))
        check(StrictPath.PREVENT_DISABLING.warningRes,
            listOf("cannot prevent", "force stop", "loss of permissions", "safe mode"),
            listOf("не может предотвратить", "принудительную остановку", "отзыв разрешений", "безопасном режиме"))
        check(StrictPath.CONTROL_SYSTEM_SETTINGS.warningRes,
            listOf("does not lock Android Settings", "Google Play", "installers"),
            listOf("не закрывает доступ к настройкам Android", "не блокирует Google Play", "установщики"))
        check(StrictPath.IN_APP_EXIT.warningRes,
            listOf("not available", "not been verified"), listOf("недоступны", "не испытаны на устройстве"))
        check(StrictPath.ELAPSED_TIMER.warningRes,
            listOf("clock", "not been verified"), listOf("перевода часов", "не проверена"))
        for (occasion in StrictDisclosure.entries) {
            assertEquals(R.string.protection_strict_advanced_protection, occasion.advancedProtectionNoticeRes)
            check(occasion.advancedProtectionNoticeRes,
                listOf("Android 17", "Advanced Protection", "may limit", "accessibility"),
                listOf("Android 17", "усиленная защита", "может ограничивать", "специальных возможностей"))
        }
    }
}
