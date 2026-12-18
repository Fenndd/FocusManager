package com.focusmanager.android.profiles.data

import android.app.Application
import android.content.Context
import android.database.Cursor
import android.database.sqlite.SQLiteDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.statistics.StatisticsData
import com.focusmanager.android.statistics.StatisticsStore
import com.focusmanager.android.triggers.data.schedule.NormalProfileScheduleRead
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
                assertEquals(11, db.openHelper.writableDatabase.version)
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
                    assertEquals(11, db.openHelper.writableDatabase.version)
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
            assertEquals(11, db.openHelper.writableDatabase.version)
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
                assertEquals(11, db.openHelper.writableDatabase.version)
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
    fun v5ToCurrentKeepsRulesSessionsAndBootClaim() = runTest {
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
                assertEquals(11, db.openHelper.writableDatabase.version)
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
    @Test
    fun v6ToV7PreservesAllSeventeenTableDefinitionsAndRowsWithoutBackfill() = runTest {
        val name = "statistics-v6-export-migration-test.db"
        context.deleteDatabase(name)
        val rows = v6Rows
        val prior = "SELECT type, name, tbl_name, sql FROM sqlite_master ORDER BY name"
        fun legacyData(query: (String) -> Cursor) = rows.keys.associateWith { table ->
            query("SELECT * FROM `$table`").use(::readRows).also { assertEquals(1, it.size) }
        }
        fun legacyDefinitions(query: (String) -> Cursor) = query(prior).use(::readRows)
            .filter { it[2] in rows.keys }

        try {
            createLegacy(name, 6) {
                for ((table, values) in rows) execSQL("INSERT INTO `$table` VALUES ($values)")
            }
            val (beforeDefinitions, beforeRows) = SQLiteDatabase.openDatabase(
                context.getDatabasePath(name).path, null, SQLiteDatabase.OPEN_READONLY,
            ).use { db ->
                val query = { sql: String -> db.rawQuery(sql, null) }
                legacyDefinitions(query) to legacyData(query)
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val sqlite = db.openHelper.writableDatabase
                val query = { sql: String -> sqlite.query(sql) }
                assertEquals(11, sqlite.version)
                assertEquals(17, beforeDefinitions.count { it[0] == "table" })
                assertEquals(beforeDefinitions, legacyDefinitions(query))
                assertEquals(beforeRows, legacyData(query))
                val statistics = StatisticsStore(db)
                assertEquals(StatisticsData(), statistics.snapshot())
                statistics.clearAllLocalStatistics()
                assertEquals(beforeRows, legacyData(query))
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun v7ToV8PreservesAllTwentyOneEntitiesAndRowsAndDoesNotCreateATimer() = runTest {
        checkLedgerMigration(7, "timer-v7.db", v7Rows) {
            assertTrue(it.sessionTimerDao().loadAll().isEmpty())
        }
    }

    @Test
    fun v8ToV9PreservesAllTwentyTwoEntitiesAndRowsWithEmptyLimits() = runTest {
        val timer = "'timer', 1, '00000000-0000-0001-0000-000000000002', 'NORMAL', 'RUNNING', " +
            "120000, 30000, 200, 'fixture-boot', NULL, NULL, 0, 0"
        checkLedgerMigration(8, "limit-v8.db", v7Rows + ("session_timers" to timer)) { db ->
            val sqlite = db.openHelper.writableDatabase
            for (table in listOf("limit_usage_spans", "limit_launch_counts", "limit_launch_receipts")) {
                sqlite.query("SELECT COUNT(*) FROM $table").use {
                    assertTrue(it.moveToFirst())
                    assertEquals(0, it.getInt(0))
                }
            }
        }
    }

    @Test
    fun v9ToV10PreservesAllTwentyFiveEntitiesAndAddsNoScheduleDefinitions() = runTest {
        val timer = "'timer', 1, '00000000-0000-0001-0000-000000000002', 'NORMAL', 'RUNNING', " +
            "120000, 30000, 200, 'fixture-boot', NULL, NULL, 0, 0"
        val rows = v7Rows + mapOf(
            "profiles" to "'p', 1, 'Prior profile', 'allowlist', 0, 'normal', 1, 2, 1",
            "session_timers" to timer,
            "limit_usage_spans" to "'app', 'org.synthetic.app', 'boot', 12, 24, 20801, 1",
            "limit_launch_counts" to "'org.synthetic.app', 20801, 1, 2, 1",
            "limit_launch_receipts" to "X'11112222', 'org.synthetic.app', 20801, 1, 'ALLOWED'",
        )
        checkLedgerMigration(9, "schedule-v9.db", rows) { db ->
            val sqlite = db.openHelper.writableDatabase
            for (table in listOf("profile_schedule_sets", "profile_schedule_windows")) {
                sqlite.query("SELECT COUNT(*) FROM $table").use {
                    assertTrue(it.moveToFirst())
                    assertEquals(0, it.getInt(0))
                }
            }
            val repo = ProfileRepository(db, FakeInstalledApps())
            assertEquals(NormalProfileScheduleRead.NotConfigured, repo.readNormalSchedule("p"))
            assertEquals(listOf("active"), repo.snapshot().sessions.map(ActiveProfileSession::id))
            assertEquals(41, db.profileDao().claimedBootCount())
        }
    }

    @Test
    fun v10ToV11PreservesDefinitionsAndExistingSessionsWithoutBackfillingScheduleLeases() = runTest {
        val timer = "'timer', 1, '00000000-0000-0001-0000-000000000002', 'NORMAL', 'RUNNING', " +
            "120000, 30000, 200, 'fixture-boot', NULL, NULL, 0, 0"
        val rows = v7Rows + mapOf(
            "profiles" to "'p', 1, 'Prior profile', 'allowlist', 0, 'normal', 1, 2, 4",
            "session_timers" to timer,
            "limit_usage_spans" to "'app', 'org.synthetic.app', 'boot', 12, 24, 20801, 1",
            "limit_launch_counts" to "'org.synthetic.app', 20801, 1, 2, 1",
            "limit_launch_receipts" to "X'11112222', 'org.synthetic.app', 20801, 1, 'ALLOWED'",
            "profile_schedule_sets" to "'p', 1, 4, 1",
            "profile_schedule_windows" to "'p', 'week', 4, 1, 1, 540, 780, 0",
        )
        checkLedgerMigration(10, "schedule-ledger-v10.db", rows) { db ->
            val sqlite = db.openHelper.writableDatabase
            for (table in listOf("profile_schedule_leases", "profile_schedule_terminal")) {
                sqlite.query("SELECT COUNT(*) FROM $table").use {
                    assertTrue(it.moveToFirst())
                    assertEquals(0, it.getInt(0))
                }
            }
            val repo = ProfileRepository(db, FakeInstalledApps())
            val schedule = (repo.readNormalSchedule("p") as NormalProfileScheduleRead.Defined).definition
            assertEquals(4L, schedule.definitionRevision)
            assertEquals("week", schedule.windows.single().id)
            assertEquals(listOf("active"), repo.activeSet().sessions.map(ActiveProfileSession::id))
            assertEquals(41, db.profileDao().claimedBootCount())
        }
    }
    private suspend fun checkLedgerMigration(
        from: Int,
        name: String,
        rows: Map<String, String>,
        verify: suspend (FocusManagerDatabase) -> Unit,
    ) {
        context.deleteDatabase(name)
        fun data(query: (String) -> Cursor) = rows.keys.associateWith { table ->
            val columns = if (table == "limit_launch_receipts") "hex(event_id), app_id, device_day, state_version, outcome" else "*"
            query("SELECT $columns FROM $table").use(::readRows).also { assertEquals(1, it.size) }
        }
        fun definitions(query: (String) -> Cursor) =
            query("SELECT type, name, tbl_name, sql FROM sqlite_master ORDER BY name")
                .use(::readRows).filter { row -> row[2] in rows.keys }

        try {
            createLegacy(name, from) {
                for ((table, values) in rows) execSQL("INSERT INTO $table VALUES ($values)")
            }
            val (beforeDefinitions, beforeRows) = SQLiteDatabase.openDatabase(
                context.getDatabasePath(name).path, null, SQLiteDatabase.OPEN_READONLY,
            ).use { db ->
                val query = { sql: String -> db.rawQuery(sql, null) }
                definitions(query) to data(query)
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val sqlite = db.openHelper.writableDatabase
                val query = { sql: String -> sqlite.query(sql) }
                assertEquals(11, sqlite.version)
                assertEquals(rows.size, beforeDefinitions.count { it[0] == "table" })
                assertEquals(beforeDefinitions, definitions(query))
                assertEquals(beforeRows, data(query))
                verify(db)
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    private val v7Rows get() = v6Rows + mapOf(
        "statistics_sessions" to "'history', 'p', '2026-01-01T00:00:00Z', '2026-01-01T01:00:00Z', 3600, NULL, 'completed', 'UTC', 0",
        "statistics_app_usage" to "'2026-01-01', 'org.synthetic.app', 'UTC', 0, 1000",
        "statistics_app_attempts" to "'attempt', 'org.synthetic.app', '2026-01-01T00:00:00Z', 'UTC', 0",
        "statistics_usage_receipts" to "'receipt'",
    )

    private val v6Rows = linkedMapOf(
        "session_state" to "1, 1, 123",
        "site_patterns" to "4, 'legacy.example'",
        "site_rule_settings" to "1, 'allowlist'",
        "app_packages" to "6, 'org.legacy.app'",
        "app_rule_settings" to "1, 'blocklist'",
        "default_exception_states" to "'calculator', 1",
        "profiles" to "'p', 1, 'Prior profile', 'allowlist', 0, 'strict', 1, 2, 1",
        "profile_apps" to "'p', 'org.legacy.app'",
        "profile_sites" to "'p', 'legacy.example'",
        "active_profile_sessions" to "'active', 'p', 'manual', 3",
        "profile_startup" to "1, 1, 'explicit'",
        "profile_startup_explicit" to "'p', 0",
        "started_with_protection" to "'active', '1', 'synthetic-protected-state'",
        "resumable_exit_waits" to "'active', 'ordinary', '1', 'synthetic-wait'",
        "emergency_exit_settings" to "1, '1', 'synthetic-settings'",
        "emergency_exit_uses" to "'2026-11-12', '1', 'synthetic-uses'",
        "profile_boot_claim" to "1, 41",
    )

    private fun readRows(cursor: Cursor): List<List<String?>> = buildList {
        while (cursor.moveToNext()) add(List(cursor.columnCount) { index -> cursor.getString(index) })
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
