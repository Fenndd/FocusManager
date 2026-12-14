package com.focusmanager.android.sites

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.R
import java.util.Locale
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/** GEN-002 localization of the website editor and absence of VPN controls (owner decision D3). */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class SiteRulesResourcesTest {

    private val context: Context = ApplicationProvider.getApplicationContext()

    @Test
    fun websiteEditorStrings_areLocalizedInEnglishAndRussian() {
        val en = localized(Locale.ENGLISH)
        val ru = localized(Locale.forLanguageTag("ru"))
        val ids = editorStringIds()
        assertTrue("editor strings must exist", ids.size >= 20)
        for ((name, id) in ids) {
            val arg: Any = if (name == "sites_list_title") 3 else "example.com"
            val english = en.getString(id, arg)
            val russian = ru.getString(id, arg)
            assertTrue("English string blank: $name", english.isNotBlank())
            assertTrue("Russian string blank: $name", russian.isNotBlank())
            assertNotEquals("Russian string not localized: $name", english, russian)
        }
        assertNotEquals(
            en.getString(R.string.sites_list_title, 3),
            ru.getString(R.string.sites_list_title, 3),
        )
    }

    @Test
    fun appDeclaresNoVpnServiceAndNoVpnText() {
        @Suppress("DEPRECATION")
        val info = context.packageManager.getPackageInfo(
            context.packageName,
            PackageManager.GET_SERVICES or PackageManager.GET_PERMISSIONS,
        )
        info.services.orEmpty().forEach { service ->
            assertNotEquals(
                "VPN service declared: ${service.name}",
                Manifest.permission.BIND_VPN_SERVICE,
                service.permission,
            )
        }
        assertFalse(
            "VPN-related permission requested",
            info.requestedPermissions.orEmpty().any { it.contains("VPN", ignoreCase = true) },
        )

        for (locale in listOf(Locale.ENGLISH, Locale.forLanguageTag("ru"))) {
            val resources = localized(locale)
            for ((name, id) in allStringIds()) {
                assertFalse(
                    "VPN control text in $name ($locale)",
                    resources.getString(id).contains("VPN", ignoreCase = true),
                )
            }
        }
    }

    private fun editorStringIds(): List<Pair<String, Int>> =
        allStringIds().filter { (name, _) ->
            name.startsWith("sites_") || name == "session_open_sites" || name == "navigation_back"
        }

    private fun allStringIds(): List<Pair<String, Int>> =
        R.string::class.java.fields
            .filter { it.type == Int::class.javaPrimitiveType }
            .map { it.name to it.getInt(null) }
            .filter { (_, id) -> context.resources.getResourceEntryName(id) != null }
            .filter { (_, id) -> context.resources.getResourcePackageName(id) == context.packageName }

    private fun localized(locale: Locale): Context {
        val config = Configuration(context.resources.configuration)
        config.setLocale(locale)
        return context.createConfigurationContext(config)
    }
}
