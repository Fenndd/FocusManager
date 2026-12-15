package com.focusmanager.android.apps

import android.content.Context
import android.content.res.Configuration
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.R
import java.io.File
import java.util.Locale
import javax.xml.parsers.DocumentBuilderFactory
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

/** GEN-002 EN/RU parity for the application editor and exceptions view, and AND-003/ADR-0010 manifest limits. */
@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class AppsResourcesTest {

    private val context: Context = ApplicationProvider.getApplicationContext()

    @Test
    fun applicationStrings_areLocalizedInEnglishAndRussian() {
        val en = localized(Locale.ENGLISH)
        val ru = localized(Locale.forLanguageTag("ru"))
        val ids = stringIds().filter { (name, _) ->
            name.startsWith("apps_") || name.startsWith("exceptions_") || name == "session_open_apps"
        }
        assertTrue("T110 strings must exist", ids.size >= 50)
        for ((name, id) in ids) {
            val arg: Any = if (name == "apps_list_title") 3 else "com.example.app"
            val english = en.getString(id, arg)
            val russian = ru.getString(id, arg)
            assertTrue("English blank: $name", english.isNotBlank())
            assertTrue("Russian blank: $name", russian.isNotBlank())
            assertNotEquals("Russian not localized: $name", english, russian)
        }
    }

    @Test
    fun protectedSectionUsesTheExactL6Labels() {
        assertEquals(
            "Protected System Components",
            localized(Locale.ENGLISH).getString(R.string.exceptions_protected_title),
        )
        assertEquals(
            "Защищённые компоненты системы",
            localized(Locale.forLanguageTag("ru")).getString(R.string.exceptions_protected_title),
        )
        assertEquals(
            "Исключения по умолчанию",
            localized(Locale.forLanguageTag("ru")).getString(R.string.exceptions_screen_title),
        )
    }

    @Test
    fun englishAndRussianStringFiles_haveIdenticalKeysAndPlaceholders() {
        val en = readStrings("src/main/res/values/strings.xml")
        val ru = readStrings("src/main/res/values-ru/strings.xml")
        val translatable = en.filterValues { !it.second }.keys
        assertEquals(
            "keys missing in values-ru",
            emptySet<String>(),
            translatable - ru.keys,
        )
        assertEquals("keys only in values-ru", emptySet<String>(), ru.keys - en.keys)
        for (key in translatable) {
            assertEquals(
                "placeholder mismatch in $key",
                placeholders(en.getValue(key).first),
                placeholders(ru.getValue(key).first),
            )
        }
    }

    @Test
    fun manifest_declaresNarrowQueriesWithoutQueryAllPackages() {
        val manifest = File("src/main/AndroidManifest.xml").readText()
        assertFalse(
            "QUERY_ALL_PACKAGES declared as a permission",
            Regex("<uses-permission[^>]*QUERY_ALL_PACKAGES").containsMatchIn(manifest),
        )
        assertTrue(manifest.contains("<queries>"))
        for (needle in listOf(
            "android.intent.category.LAUNCHER",
            "android.intent.category.HOME",
            "android.view.InputMethod",
            "android.intent.action.DIAL_EMERGENCY",
            "android.intent.category.APP_CONTACTS",
            "android.intent.category.APP_CALCULATOR",
            "android.intent.action.SHOW_ALARMS",
            "android.provider.Telephony.SMS_DELIVER",
        )) {
            assertTrue("missing <queries> entry: $needle", manifest.contains(needle))
        }
        val info = context.packageManager.getPackageInfo(
            context.packageName,
            android.content.pm.PackageManager.GET_PERMISSIONS,
        )
        assertFalse(
            "QUERY_ALL_PACKAGES requested",
            info.requestedPermissions.orEmpty().contains("android.permission.QUERY_ALL_PACKAGES"),
        )
    }

    @Test
    fun sources_doNotHardcodeVendorUtilityPackages() {
        val forbidden = listOf(
            "com.google.android.", "com.samsung.", "com.miui.", "com.android.contacts",
            "com.android.deskclock", "com.android.calculator2", "com.android.settings",
            "com.android.vending", "com.android.packageinstaller",
        )
        val sources = File("src/main/java/com/focusmanager/android/apps").walkTopDown()
            .filter { it.isFile && it.extension == "kt" }
            .toList()
        assertTrue(sources.isNotEmpty())
        for (file in sources) {
            val text = file.readText()
            for (needle in forbidden) {
                assertFalse("${file.name} hardcodes $needle", text.contains(needle))
            }
        }
    }

    private fun stringIds(): List<Pair<String, Int>> =
        R.string::class.java.fields
            .filter { it.type == Int::class.javaPrimitiveType }
            .map { it.name to it.getInt(null) }

    private fun localized(locale: Locale): Context {
        val config = Configuration(context.resources.configuration)
        config.setLocale(locale)
        return context.createConfigurationContext(config)
    }

    /** Returns key -> (text, translatable == false). */
    private fun readStrings(path: String): Map<String, Pair<String, Boolean>> {
        val document = DocumentBuilderFactory.newInstance().newDocumentBuilder().parse(File(path))
        val nodes = document.getElementsByTagName("string")
        return (0 until nodes.length).associate { index ->
            val node = nodes.item(index)
            val name = node.attributes.getNamedItem("name").nodeValue
            val untranslatable = node.attributes.getNamedItem("translatable")?.nodeValue == "false"
            name to (node.textContent to untranslatable)
        }
    }

    private fun placeholders(text: String): List<String> =
        Regex("%\\d+\\$[sd]").findAll(text).map { it.value }.sorted().toList()
}
