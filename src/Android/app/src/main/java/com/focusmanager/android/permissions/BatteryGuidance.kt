package com.focusmanager.android.permissions

import android.content.ActivityNotFoundException
import android.content.Intent
import android.provider.Settings
import com.focusmanager.android.R
import java.util.Locale

/** Optional app-level guidance. A system Settings visit never proves a change. */
internal object BatteryGuidance {
    fun advisory(exempt: Boolean?): Advisory = when (exempt) {
        true -> Advisory.NO_KNOWN_RESTRICTION
        false -> Advisory.RESTRICTED
        null -> Advisory.UNKNOWN
    }

    fun statusDescription(advisory: Advisory): Int = when (advisory) {
        Advisory.NO_KNOWN_RESTRICTION -> R.string.permission_status_battery_no_known_restriction
        Advisory.RESTRICTED -> R.string.permission_status_battery_restricted
        Advisory.UNKNOWN -> R.string.permission_status_battery_unknown
    }

    /** A recognized manufacturer is a menu hint, not proof this model has the menu. */
    fun manufacturerHint(manufacturer: String?): Int? = when (manufacturer?.trim()?.lowercase(Locale.ROOT)) {
        "samsung" -> R.string.battery_guidance_samsung
        "xiaomi" -> R.string.battery_guidance_xiaomi
        "oppo", "realme" -> R.string.battery_guidance_oppo_realme
        "huawei" -> R.string.battery_guidance_huawei
        "vivo" -> R.string.battery_guidance_vivo
        "google" -> R.string.battery_guidance_pixel
        else -> null
    }

    fun openSettings(launch: (Intent) -> Unit): Boolean = try {
        // General Settings list only. No package URI, exemption request or fallback action.
        launch(Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS))
        true
    } catch (_: ActivityNotFoundException) {
        false
    } catch (_: SecurityException) {
        false
    }
}
