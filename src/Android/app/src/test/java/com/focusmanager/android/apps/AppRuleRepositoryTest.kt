package com.focusmanager.android.apps

import android.content.Context
import android.database.sqlite.SQLiteDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.data.SessionStateRepository
import com.focusmanager.android.sites.SiteRuleMutationResult
import com.focusmanager.android.sites.SiteRuleRepository
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class AppRuleRepositoryTest {

    private lateinit var context: Context
    private val openDatabases = mutableListOf<FocusManagerDatabase>()
    private val installed = FakeInstalledAppSource(
        "com.example.notes" to "Notes",
        "com.example.chat" to "Chat",
    )
    private val queries = FakeSystemPackageQueries(sdkInt = 34).apply {
        contacts = "contacts.pkg"
        sms = "sms.pkg"
        smsReceivers = setOf("sms.pkg")
        clock = "clock.pkg"
        calculator = "calc.pkg"
    }

    @Before
    fun setUp() {
        context = ApplicationProvider.getApplicationContext()
        context.deleteDatabase(TEST_DB)
    }

    @After
    fun tearDown() {
        openDatabases.forEach { it.close() }
        context.deleteDatabase(TEST_DB)
    }

    @Test
    fun emptyDatabase_defaultsToEmptyEditableAllowlist() = runTest {
        val rules = repository(inMemory()).observeRules().first()
        assertEquals(AppListMode.ALLOWLIST, rules.mode)
        assertTrue(rules.packages.isEmpty())
        assertFalse(rules.isReadOnly)
    }

    @Test
    fun addPackage_storesExactPackageAndRejectsDuplicateNonexistentAndBlank() = runTest {
        val repository = repository(inMemory())
        assertEquals(AppRuleMutationResult.Applied, repository.addPackage("com.example.notes"))
        assertEquals(AppRuleMutationResult.Duplicate, repository.addPackage("com.example.notes"))
        assertEquals(AppRuleMutationResult.Duplicate, repository.addPackage("  com.example.notes  "))
        // Package names are exact identifiers (APP-002): a different case is a different, nonexistent package.
        assertEquals(AppRuleMutationResult.NotInstalled, repository.addPackage("com.example.NOTES"))
        assertEquals(AppRuleMutationResult.NotInstalled, repository.addPackage("com.example.missing"))
        assertEquals(AppRuleMutationResult.Invalid, repository.addPackage("   "))
        assertEquals(AppRuleMutationResult.Invalid, repository.addPackage("com.example notes"))
        assertEquals(AppRuleMutationResult.Applied, repository.addPackage("com.example.chat"))
        assertEquals(listOf("com.example.notes", "com.example.chat"), repository.getRules().packages)
    }

    @Test
    fun removePackage_andMode_updateTheSingleRuleSet() = runTest {
        val repository = repository(inMemory())
        repository.addPackage("com.example.notes")
        assertEquals(AppRuleMutationResult.Applied, repository.removePackage("com.example.notes"))
        assertEquals(AppRuleMutationResult.NotFound, repository.removePackage("com.example.notes"))
        assertEquals(AppRuleMutationResult.Applied, repository.setMode(AppListMode.BLOCKLIST))
        val rules = repository.getRules()
        assertEquals(AppListMode.BLOCKLIST, rules.mode)
        assertTrue(rules.packages.isEmpty())
    }

    @Test
    fun activeSession_rejectsEveryMutationAndAllowsEditingAfterwards() = runTest {
        val database = inMemory()
        val repository = repository(database)
        val session = SessionStateRepository(database.sessionStateDao())
        repository.addPackage("com.example.notes")

        session.setSessionActive(true)
        assertTrue(repository.getRules().isReadOnly)
        assertEquals(AppRuleMutationResult.RejectedActive, repository.addPackage("com.example.chat"))
        assertEquals(AppRuleMutationResult.RejectedActive, repository.removePackage("com.example.notes"))
        assertEquals(AppRuleMutationResult.RejectedActive, repository.setMode(AppListMode.BLOCKLIST))
        assertEquals(
            AppRuleMutationResult.RejectedActive,
            repository.setDefaultExceptionRemoved(DefaultFunction.CLOCK, true),
        )
        assertEquals(listOf("com.example.notes"), repository.getRules().packages)
        assertTrue(repository.getDefaultExceptions().defaults.none { it.isRemoved })

        session.setSessionActive(false)
        assertEquals(AppRuleMutationResult.Applied, repository.addPackage("com.example.chat"))
    }

    @Test
    fun defaultExceptions_removeAndReEnable_persistAcrossReopen() = runTest {
        val first = FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add)
        val repository = repository(first)
        repository.addPackage("com.example.notes")
        repository.setMode(AppListMode.BLOCKLIST)
        assertTrue(repository.getDefaultExceptions().defaults.all { it.isEnabled })

        assertEquals(AppRuleMutationResult.Applied, repository.setDefaultExceptionRemoved(DefaultFunction.CLOCK, true))
        assertEquals(AppRuleMutationResult.Applied, repository.setDefaultExceptionRemoved(DefaultFunction.CONTACTS, true))
        assertEquals(AppRuleMutationResult.Applied, repository.setDefaultExceptionRemoved(DefaultFunction.CONTACTS, false))
        first.close()
        openDatabases.remove(first)

        val reopened = repository(FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add))
        val removedByFunction = reopened.getDefaultExceptions().defaults.associate { it.function to it.isRemoved }
        assertEquals(
            mapOf(
                DefaultFunction.CONTACTS to false,
                DefaultFunction.MESSAGES to false,
                DefaultFunction.CLOCK to true,
                DefaultFunction.CALCULATOR to false,
            ),
            removedByFunction,
        )
        assertEquals(listOf("com.example.notes"), reopened.getRules().packages)
        assertEquals(AppListMode.BLOCKLIST, reopened.getRules().mode)
    }

    @Test
    fun migration2To3_preservesExistingTablesAndCreatesEmptyAppRules() = runTest {
        val path = context.getDatabasePath(TEST_DB).apply { parentFile?.mkdirs() }
        SQLiteDatabase.openOrCreateDatabase(path, null).use { legacy ->
            legacy.execSQL(
                "CREATE TABLE `session_state` (`id` INTEGER NOT NULL, " +
                    "`is_session_active` INTEGER NOT NULL, `updated_at_epoch_ms` INTEGER NOT NULL, " +
                    "PRIMARY KEY(`id`))",
            )
            legacy.execSQL("INSERT INTO session_state VALUES (1, 0, 1700000000000)")
            legacy.execSQL(
                "CREATE TABLE `site_patterns` (`id` INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL, " +
                    "`pattern` TEXT NOT NULL)",
            )
            legacy.execSQL("CREATE UNIQUE INDEX `index_site_patterns_pattern` ON `site_patterns` (`pattern`)")
            legacy.execSQL("INSERT INTO site_patterns (pattern) VALUES ('docs.example.com')")
            legacy.execSQL(
                "CREATE TABLE `site_rule_settings` (`id` INTEGER NOT NULL, `mode` TEXT NOT NULL, PRIMARY KEY(`id`))",
            )
            legacy.execSQL("INSERT INTO site_rule_settings VALUES (1, 'blocklist')")
            legacy.version = 2
        }

        // Room validates the migrated schema against the version 3 entities when it opens.
        val migrated = FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add)
        assertEquals(1_700_000_000_000L, migrated.sessionStateDao().getSessionState()?.updatedAtEpochMs)
        val sites = SiteRuleRepository(migrated).getRules()
        assertEquals(listOf("docs.example.com"), sites.patterns)
        assertEquals("blocklist", sites.mode.storageValue)
        assertEquals(SiteRuleMutationResult.Duplicate("docs.example.com"), SiteRuleRepository(migrated).addPattern("docs.example.com"))

        val repository = repository(migrated)
        val rules = repository.getRules()
        assertTrue(rules.packages.isEmpty())
        assertEquals(AppListMode.ALLOWLIST, rules.mode)
        assertTrue(repository.getDefaultExceptions().defaults.all { it.isEnabled })
        assertEquals(AppRuleMutationResult.Applied, repository.addPackage("com.example.notes"))
    }

    @Test
    fun migration1To3_chainsThroughTheWebsiteMigration() = runTest {
        val path = context.getDatabasePath(TEST_DB).apply { parentFile?.mkdirs() }
        SQLiteDatabase.openOrCreateDatabase(path, null).use { legacy ->
            legacy.execSQL(
                "CREATE TABLE `session_state` (`id` INTEGER NOT NULL, " +
                    "`is_session_active` INTEGER NOT NULL, `updated_at_epoch_ms` INTEGER NOT NULL, " +
                    "PRIMARY KEY(`id`))",
            )
            legacy.execSQL("INSERT INTO session_state VALUES (1, 1, 1700000000000)")
            legacy.version = 1
        }
        val migrated = FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add)
        val repository = repository(migrated)
        assertTrue(repository.getRules().isReadOnly)
        assertEquals(AppRuleMutationResult.RejectedActive, repository.addPackage("com.example.notes"))
    }

    private fun repository(database: FocusManagerDatabase) =
        AppRuleRepository(database, installed, SystemComponentResolver(queries))

    private fun inMemory(): FocusManagerDatabase =
        FocusManagerDatabase.createInMemory(context).also(openDatabases::add)

    private companion object {
        const val TEST_DB = "t110-app-rules-test.db"
    }
}
