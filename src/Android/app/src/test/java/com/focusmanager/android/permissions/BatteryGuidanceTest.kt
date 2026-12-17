package com.focusmanager.android.permissions

import android.app.Application
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.content.res.Configuration
import android.provider.Settings
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.R
import java.util.Locale
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class BatteryGuidanceTest {
    @Test
    fun onlyAConfirmedExemptionSuppressesTheKnownRestrictionWithoutInventingAStatus() {
        assertEquals(Advisory.RESTRICTED, BatteryGuidance.advisory(false))
        assertEquals(Advisory.UNKNOWN, BatteryGuidance.advisory(null))
        assertEquals(Advisory.NO_KNOWN_RESTRICTION, BatteryGuidance.advisory(true))
        assertEquals(R.string.permission_status_battery_restricted, BatteryGuidance.statusDescription(Advisory.RESTRICTED))
        assertEquals(R.string.permission_status_battery_unknown, BatteryGuidance.statusDescription(Advisory.UNKNOWN))
        assertEquals(
            R.string.permission_status_battery_no_known_restriction,
            BatteryGuidance.statusDescription(Advisory.NO_KNOWN_RESTRICTION),
        )
    }

    @Test
    fun manufacturerHintsAreLocalizedAndUnrecognizedDevicesGetOnlyGenericGuidance() {
        val known = mapOf(
            " SAMSUNG " to R.string.battery_guidance_samsung,
            "Xiaomi" to R.string.battery_guidance_xiaomi,
            "OPPO" to R.string.battery_guidance_oppo_realme,
            "realme" to R.string.battery_guidance_oppo_realme,
            "HUAWEI" to R.string.battery_guidance_huawei,
            "vivo" to R.string.battery_guidance_vivo,
            "Google" to R.string.battery_guidance_pixel,
        )
        known.forEach { (manufacturer, id) -> assertEquals(id, BatteryGuidance.manufacturerHint(manufacturer)) }
        listOf(null, "", "unknown", "Not Google", "generic_x86").forEach {
            assertNull(BatteryGuidance.manufacturerHint(it))
        }

        val en = locale("en")
        val ru = locale("ru")
        val resources = known.values.toSet() + listOf(
            R.string.battery_guidance_show,
            R.string.battery_guidance_hide,
            R.string.battery_guidance_fallback,
            R.string.battery_guidance_limits,
            R.string.battery_guidance_open_settings,
            R.string.battery_guidance_settings_unavailable,
        )
        assertEquals(12, resources.size)
        resources.forEach { id ->
            val english = en.getString(id)
            val russian = ru.getString(id)
            assertTrue("Empty English text for $id", english.isNotBlank())
            assertTrue("Russian localization missing for $id", russian.any { it in '\u0400'..'\u04ff' })
            assertNotEquals(english, russian)
        }
    }

    @Test
    fun explicitActionMakesOneGeneralSettingsRequestWithNoPackageOrExtras() {
        val launches = mutableListOf<Intent>()
        assertTrue(BatteryGuidance.openSettings { launches.add(it) })
        val intent = launches.single()
        assertEquals(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS, intent.action)
        assertNull(intent.data)
        assertNull(intent.getPackage())
        assertNull(intent.component)
        assertNull(intent.extras)
        assertEquals(0, intent.flags)
    }

    @Test
    fun unavailableOrUnauthorizedSettingsDoesNotTryAnotherAction() {
        var calls = 0
        assertFalse(BatteryGuidance.openSettings {
            calls++
            throw ActivityNotFoundException("synthetic unresolved intent")
        })
        assertFalse(BatteryGuidance.openSettings {
            calls++
            throw SecurityException("synthetic rejected intent")
        })
        assertEquals(2, calls)
    }

    private fun locale(language: String): Context {
        val app = ApplicationProvider.getApplicationContext<Context>()
        val configuration = Configuration(app.resources.configuration).apply { setLocale(Locale.forLanguageTag(language)) }
        return app.createConfigurationContext(configuration)
    }
}
