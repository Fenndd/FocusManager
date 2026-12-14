package com.focusmanager.android.sites

import android.content.Context
import android.database.sqlite.SQLiteDatabase
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.data.SessionStateRepository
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
class SiteRuleRepositoryTest {

    private lateinit var context: Context
    private val openDatabases = mutableListOf<FocusManagerDatabase>()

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
        val repository = SiteRuleRepository(inMemory())
        val rules = repository.observeRules().first()
        assertEquals(SiteListMode.ALLOWLIST, rules.mode)
        assertTrue(rules.patterns.isEmpty())
        assertFalse(rules.isReadOnly)
    }

    @Test
    fun addPattern_normalizesValidInputAndRejectsInvalidAndDuplicates() = runTest {
        val repository = SiteRuleRepository(inMemory())

        assertEquals(
            SiteRuleMutationResult.Applied("docs.example.com"),
            repository.addPattern("  https://Docs.Example.Com:8443/guide  "),
        )
        assertEquals(SiteRuleMutationResult.Applied("*.wiki.org"), repository.addPattern("/*.Wiki.ORG/"))
        assertEquals(SiteRuleMutationResult.Invalid, repository.addPattern("exa mple.com"))
        assertEquals(SiteRuleMutationResult.Invalid, repository.addPattern("sub.*.example.com"))
        assertEquals(SiteRuleMutationResult.Invalid, repository.addPattern("   "))
        assertEquals(
            SiteRuleMutationResult.Duplicate("docs.example.com"),
            repository.addPattern("DOCS.EXAMPLE.COM/"),
        )

        assertEquals(listOf("docs.example.com", "*.wiki.org"), repository.getRules().patterns)
    }

    @Test
    fun activeSession_rejectsEveryMutationAndLeavesRulesUnchanged() = runTest {
        val database = inMemory()
        val repository = SiteRuleRepository(database)
        val session = SessionStateRepository(database.sessionStateDao())
        repository.addPattern("example.com")
        repository.setMode(SiteListMode.BLOCKLIST)

        session.setSessionActive(active = true, updatedAtEpochMs = 1L)
        assertTrue(repository.observeRules().first().isReadOnly)
        assertEquals(SiteRuleMutationResult.RejectedActive, repository.addPattern("other.org"))
        assertEquals(SiteRuleMutationResult.RejectedActive, repository.removePattern("example.com"))
        assertEquals(SiteRuleMutationResult.RejectedActive, repository.setMode(SiteListMode.ALLOWLIST))
        // An invalid input is still rejected as read-only first: no edit path is open.
        assertEquals(SiteRuleMutationResult.RejectedActive, repository.addPattern("bad host"))

        val frozen = repository.getRules()
        assertEquals(listOf("example.com"), frozen.patterns)
        assertEquals(SiteListMode.BLOCKLIST, frozen.mode)

        session.setSessionActive(active = false, updatedAtEpochMs = 2L)
        assertEquals(SiteRuleMutationResult.Applied(), repository.removePattern("example.com"))
        assertEquals(SiteRuleMutationResult.Applied(), repository.setMode(SiteListMode.ALLOWLIST))
        val edited = repository.getRules()
        assertTrue(edited.patterns.isEmpty())
        assertEquals(SiteListMode.ALLOWLIST, edited.mode)
        assertFalse(edited.isReadOnly)
    }

    @Test
    fun removeMissingPattern_reportsNotFound() = runTest {
        assertEquals(SiteRuleMutationResult.NotFound, SiteRuleRepository(inMemory()).removePattern("absent.org"))
    }

    @Test
    fun rules_persistAcrossDatabaseRestart() = runTest {
        val first = FocusManagerDatabase.create(context, TEST_DB)
        SiteRuleRepository(first).apply {
            addPattern("example.com")
            addPattern("*.study.org")
            setMode(SiteListMode.BLOCKLIST)
        }
        first.close()

        val reopened = FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add)
        val rules = SiteRuleRepository(reopened).getRules()
        assertEquals(listOf("example.com", "*.study.org"), rules.patterns)
        assertEquals(SiteListMode.BLOCKLIST, rules.mode)
    }

    @Test
    fun migration1To2_preservesSessionStateAndCreatesEmptyWebsiteRules() = runTest {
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

        // Room validates the migrated schema against the version 2 entities on open.
        val migrated = FocusManagerDatabase.create(context, TEST_DB).also(openDatabases::add)
        val session = migrated.sessionStateDao().getSessionState()
        assertEquals(true, session?.isSessionActive)
        assertEquals(1_700_000_000_000L, session?.updatedAtEpochMs)

        val repository = SiteRuleRepository(migrated)
        val rules = repository.getRules()
        assertTrue(rules.patterns.isEmpty())
        assertEquals(SiteListMode.ALLOWLIST, rules.mode)
        assertTrue(rules.isReadOnly)
        assertEquals(SiteRuleMutationResult.RejectedActive, repository.addPattern("example.com"))
    }

    private fun inMemory(): FocusManagerDatabase =
        FocusManagerDatabase.createInMemory(context).also(openDatabases::add)

    private companion object {
        const val TEST_DB = "t112-site-rules-test.db"
    }
}
