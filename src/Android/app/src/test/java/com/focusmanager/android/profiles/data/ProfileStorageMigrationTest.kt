package com.focusmanager.android.profiles.data

import android.app.Application
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import kotlinx.coroutines.test.runTest
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import java.io.File

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProfileStorageMigrationTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun productionBuilderMigratesExportedV3WithoutImportingOrErasingLegacyRows() = runTest {
        val name = "profiles-export-v3-test.db"
        context.deleteDatabase(name)
        try {
            createLegacy(name, 3) {
                execSQL("INSERT INTO session_state VALUES (1, 1, 123)")
                execSQL("INSERT INTO app_packages (package_name) VALUES ('org.legacy.app')")
                execSQL("INSERT INTO app_rule_settings VALUES (1, 'blocklist')")
                execSQL("INSERT INTO site_patterns (pattern) VALUES ('legacy.example')")
                execSQL("INSERT INTO site_rule_settings VALUES (1, 'allowlist')")
                execSQL("INSERT INTO default_exception_states VALUES ('calculator', 1)")
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val data = ProfileRepository(db, FakeInstalledApps()).snapshot()
                assertEquals(6, db.openHelper.writableDatabase.version)
                assertNull(db.profileDao().claimedBootCount())
                assertEquals(emptySnapshot(), data)
                assertEquals(listOf("org.legacy.app"), db.appRuleDao().getPackages())
                assertEquals("blocklist", db.appRuleDao().getMode())
                assertEquals(listOf("legacy.example"), db.siteRuleDao().getPatterns())
                assertEquals("allowlist", db.siteRuleDao().getMode())
                val overrides = db.appRuleDao().getDefaultExceptionStates()
                assertEquals("calculator", overrides.single().functionKey)
                assertTrue(overrides.single().isRemoved)
                val old = checkNotNull(db.sessionStateDao().getSessionState())
                assertTrue(old.isSessionActive)
                assertEquals(123L, old.updatedAtEpochMs)
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun productionBuilderRegistersWholeMigrationChainWithFreshStorageParity() = runTest {
        for (version in listOf(1, 2)) {
            val name = "profiles-export-v${version}-test.db"
            context.deleteDatabase(name)
            try {
                createLegacy(name, version) {
                    execSQL("INSERT INTO session_state VALUES (1, 0, 321)")
                    if (version == 2) execSQL("INSERT INTO site_patterns (pattern) VALUES ('legacy.example')")
                }
                FocusManagerDatabase.create(context, name).useDatabase { db ->
                    assertEquals(emptySnapshot(), ProfileRepository(db, FakeInstalledApps()).snapshot())
                    assertEquals(6, db.openHelper.writableDatabase.version)
                    assertNull(db.profileDao().claimedBootCount())
                    assertEquals(321L, db.sessionStateDao().getSessionState()?.updatedAtEpochMs)
                    assertEquals(if (version == 2) listOf("legacy.example") else emptyList<String>(), db.siteRuleDao().getPatterns())
                    assertTrue(db.appRuleDao().getDefaultExceptionStates().isEmpty())
                }
            } finally {
                context.deleteDatabase(name)
            }
        }
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            assertEquals(emptySnapshot(), ProfileRepository(db, FakeInstalledApps()).snapshot())
            assertEquals(6, db.openHelper.writableDatabase.version)
            assertNull(db.profileDao().claimedBootCount())
        }
    }

    @Test
    fun migrationFromExportedV4PreservesAllKindsOfDataAndDoesNotClaimOrStart() = runTest {
        val name = "profiles-export-v4-test.db"
        context.deleteDatabase(name)
        try {
            createLegacy(name, 4) {
                execSQL("INSERT INTO session_state VALUES (1, 1, 123)")
                execSQL("INSERT INTO default_exception_states VALUES ('calculator', 1)")
                execSQL("INSERT INTO profiles VALUES ('p', 1, 'Existing', 'allowlist', 0, 'normal', 1, 2, 1)")
                execSQL("INSERT INTO profile_apps VALUES ('p', 'org.example.app')")
                execSQL("INSERT INTO profile_sites VALUES ('p', 'example.org')")
                execSQL("INSERT INTO profile_startup VALUES (1, 1, 'explicit')")
                execSQL("INSERT INTO profile_startup_explicit VALUES ('p', 0)")
                execSQL("INSERT INTO active_profile_sessions VALUES ('s', 'p', 'manual', 3)")
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val repo = ProfileRepository(db, FakeInstalledApps())
                val data = repo.snapshot()
                assertEquals(6, db.openHelper.writableDatabase.version)
                assertNull(db.profileDao().claimedBootCount())
                assertEquals(listOf("org.example.app"), data.profiles.single().applications)
                assertEquals(listOf("example.org"), data.profiles.single().websites)
                assertEquals(listOf(ActiveProfileSession("s", "p", ProfileSessionSource.MANUAL, 3)), data.sessions)
                assertEquals(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf("p")), data.startup)
                assertEquals(123L, db.sessionStateDao().getSessionState()?.updatedAtEpochMs)
                assertEquals("calculator", db.appRuleDao().getDefaultExceptionStates().single().functionKey)
                assertTrue(db.appRuleDao().getDefaultExceptionStates().single().isRemoved)
                repo.applyBootStartup(0)
                assertEquals(0, db.profileDao().claimedBootCount())
                assertEquals(data, repo.snapshot())
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun v5ToV6KeepsRulesSessionsAndBootClaim() = runTest {
        val name = "p56.db"
        context.deleteDatabase(name)
        try {
            createLegacy(name, 5) {
                execSQL("INSERT INTO session_state VALUES (1, 1, 123)")
                execSQL("INSERT INTO site_patterns (pattern) VALUES ('legacy.example')")
                execSQL("INSERT INTO app_packages (package_name) VALUES ('org.legacy.app')")
                execSQL("INSERT INTO default_exception_states VALUES ('calculator', 1)")
                execSQL("INSERT INTO profiles VALUES ('p', 1, 'Existing', 'allowlist', 0, 'strict', 1, 2, 1)")
                execSQL("INSERT INTO profile_apps VALUES ('p', 'org.example.app')")
                execSQL("INSERT INTO profile_sites VALUES ('p', 'example.org')")
                execSQL("INSERT INTO profile_startup VALUES (1, 1, 'explicit')")
                execSQL("INSERT INTO profile_startup_explicit VALUES ('p', 0)")
                execSQL("INSERT INTO active_profile_sessions VALUES ('s', 'p', 'manual', 3)")
                execSQL("INSERT INTO profile_boot_claim VALUES (1, 41)")
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val repo = ProfileRepository(db, FakeInstalledApps())
                assertEquals(6, db.openHelper.writableDatabase.version)
                assertEquals(41, db.profileDao().claimedBootCount())
                assertEquals(listOf("org.legacy.app"), db.appRuleDao().getPackages())
                assertEquals(listOf("legacy.example"), db.siteRuleDao().getPatterns())
                assertEquals("calculator", db.appRuleDao().getDefaultExceptionStates().single().functionKey)
                assertEquals(123L, db.sessionStateDao().getSessionState()?.updatedAtEpochMs)
                assertEquals(listOf("org.example.app"), repo.snapshot().profiles.single().applications)
                assertEquals(listOf("example.org"), repo.snapshot().profiles.single().websites)
                assertEquals(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf("p")), repo.snapshot().startup)
                assertEquals(listOf(ActiveProfileSession("s", "p", ProfileSessionSource.MANUAL, 3)), repo.snapshot().sessions)
                assertTrue(repo.activeSet().hasUnsupportedSessions)
                assertTrue(repo.activeSet().sessions.isEmpty())
                db.openHelper.readableDatabase.query("SELECT COUNT(*) FROM started_with_protection").use {
                    assertTrue(it.moveToFirst())
                    assertEquals(0, it.getInt(0))
                }
            }
        } finally {
            context.deleteDatabase(name)
        }
    }
    private fun createLegacy(name: String, version: Int, populate: SQLiteDatabase.() -> Unit) {
        val path = context.getDatabasePath(name)
        path.parentFile?.mkdirs()
        SQLiteDatabase.openOrCreateDatabase(path, null).use { db ->
            if (version == 1) {
                // T009 predates tracked schema exports. The only v1 table is session_state.
                db.execSQL(
                    "CREATE TABLE session_state (id INTEGER NOT NULL PRIMARY KEY, " +
                        "is_session_active INTEGER NOT NULL, updated_at_epoch_ms INTEGER NOT NULL)",
                )
            } else {
                val vectors = File(checkNotNull(System.getProperty("focusmanager.testVectorsDir")))
                val schema = checkNotNull(vectors.parentFile).resolve(
                    "src/Android/app/schemas/com.focusmanager.android.data.FocusManagerDatabase/$version.json",
                )
                val definition = JSONObject(schema.readText()).getJSONObject("database")
                val entities = definition.getJSONArray("entities")
                for (i in 0 until entities.length()) {
                    val entity = entities.getJSONObject(i)
                    val table = entity.getString("tableName")
                    db.execSQL(entity.getString("createSql").replace("\${TABLE_NAME}", table))
                    val indices = entity.optJSONArray("indices") ?: continue
                    for (n in 0 until indices.length()) {
                        db.execSQL(indices.getJSONObject(n).getString("createSql").replace("\${TABLE_NAME}", table))
                    }
                }
                val setup = definition.getJSONArray("setupQueries")
                for (i in 0 until setup.length()) db.execSQL(setup.getString(i))
            }
            db.version = version
            db.populate()
        }
    }

    private fun emptySnapshot() = ProfileStorageSnapshot(emptyList(), emptyList(), AndroidStartupSelection())
}

internal class FakeInstalledApps(private val packages: Set<String> = emptySet()) : InstalledAppSource {
    override suspend fun listLaunchable(): List<InstalledApp> = packages.map { InstalledApp(it, it, null) }
    override suspend fun isLaunchable(packageName: String): Boolean = packageName in packages
    override suspend fun labelFor(packageName: String): String? = packageName.takeIf { it in packages }
}

internal inline fun <T> FocusManagerDatabase.useDatabase(block: (FocusManagerDatabase) -> T): T =
    try {
        block(this)
    } finally {
        close()
    }
