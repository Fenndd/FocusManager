package com.focusmanager.android.profiles.startup

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledApp
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.profiles.data.*
import com.focusmanager.android.profiles.data.useDatabase
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class BootStartupPersistenceTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()

    @Test
    fun offAndLastUsedConsumeTheBootWithoutStartingOrErasingManualSessions() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val manual = addProfile(repo, "Manual")
            val explicit = addProfile(repo, "Explicit")
            val original = (repo.startNormalProfiles(listOf(manual)) as ProfileSessionStart.Applied).started.single()
            repo.setStartup(AndroidStartupSelection(false, StartupProfileMode.EXPLICIT, listOf(explicit)))
            repo.applyBootStartup(0)
            assertEquals(0, db.profileDao().claimedBootCount())
            assertEquals(listOf(original), repo.activeSet().sessions)

            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(explicit)))
            repo.applyBootStartup(0)
            assertEquals(listOf(original), repo.activeSet().sessions)
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.LAST_USED, listOf(explicit)))
            repo.applyBootStartup(1)
            assertEquals(1, db.profileDao().claimedBootCount())
            assertEquals(listOf(manual), repo.snapshot().lastUsedProfileIds)
            repo.endNormalSession(original.id)
            repo.applyBootStartup(2)
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.snapshot().lastUsedProfileIds.isEmpty())
            assertEquals(listOf(explicit), db.profileDao().explicitIds())
            assertEquals(2, db.profileDao().claimedBootCount())
        }
    }

    @Test
    fun onlyEligibleExplicitNormalProfilesStartWhileRawExistingAndPreferenceRowsRemainUnchanged() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val normal = addProfile(repo, "Normal")
            val removed = addProfile(repo, "Removed")
            val protected = addProfile(repo, "Protected", ProfileProtectionLevel.STRICT)
            val unknown = addProfile(repo, "Unknown")
            val alreadyManual = addProfile(repo, "Manual")
            val alreadyUnknown = addProfile(repo, "Active future source")
            val original = (repo.startNormalProfiles(listOf(alreadyManual)) as ProfileSessionStart.Applied).started.single()
            assertTrue(repo.setStartup(AndroidStartupSelection(
                true, StartupProfileMode.EXPLICIT, listOf(removed, protected, unknown, alreadyManual, alreadyUnknown, normal),
            )))
            assertTrue(repo.delete(removed) is ProfileWrite.Applied)
            db.openHelper.writableDatabase.execSQL("UPDATE profiles SET schema_version = 99 WHERE profile_id = ?", arrayOf(unknown))
            db.openHelper.writableDatabase.execSQL(
                "INSERT INTO active_profile_sessions VALUES ('future', ?, 'future-source', 100)", arrayOf(alreadyUnknown),
            )
            val settingsBefore = db.profileDao().startup()
            val idsBefore = db.profileDao().explicitIds()

            repo.applyBootStartup(8)
            val committed = repo.activeSet()
            assertEquals(listOf(original), committed.sessions.filter { it.profileId == alreadyManual })
            assertEquals(listOf(normal), committed.sessions.filter { it.source == ProfileSessionSource.AUTO_START }.map { it.profileId })
            assertTrue(committed.hasUnsupportedSessions)
            assertTrue(db.profileDao().sessions().any { it.id == "future" && it.source == "future-source" })
            assertEquals(3, db.profileDao().sessions().size)
            assertEquals(settingsBefore, db.profileDao().startup())
            assertEquals(idsBefore, db.profileDao().explicitIds())
            assertEquals(listOf(alreadyManual), repo.snapshot().lastUsedProfileIds)
        }
    }

    @Test
    fun missingUnknownOrEmptyPreferencesConsumeFreshCountsButDoNotStart() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val id = addProfile(repo, "Normal")
            repo.applyBootStartup(-1)
            assertNull(db.profileDao().claimedBootCount())
            repo.applyBootStartup(0) // missing preferences
            assertEquals(0, db.profileDao().claimedBootCount())
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT))
            repo.applyBootStartup(1)
            assertEquals(1, db.profileDao().claimedBootCount())
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(id)))
            db.openHelper.writableDatabase.execSQL("UPDATE profile_startup SET mode = 'future' WHERE id = 1")
            repo.applyBootStartup(7)
            assertEquals(7, db.profileDao().claimedBootCount())
            assertEquals("future", db.profileDao().startup()?.mode)
            assertEquals(listOf(id), db.profileDao().explicitIds())
            assertTrue(repo.activeSet().sessions.isEmpty())
            val explicit = AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(id))
            assertFalse(repo.setStartup(explicit)) // T142 intentionally won't overwrite unreadable prefs.
            db.openHelper.writableDatabase.execSQL("UPDATE profile_startup SET mode = 'explicit' WHERE id = 1")
            listOf(0, 6, 7).forEach { repo.applyBootStartup(it) }
            assertEquals(7, db.profileDao().claimedBootCount())
            assertTrue(repo.activeSet().sessions.isEmpty())
            db.openHelper.writableDatabase.execSQL("UPDATE profile_startup SET enabled = 2 WHERE id = 1")
            repo.applyBootStartup(9)
            assertEquals(9, db.profileDao().claimedBootCount())
            assertTrue(repo.activeSet().sessions.isEmpty())
            assertTrue(repo.setStartup(explicit))
            repo.applyBootStartup(10)
            assertEquals(listOf(id), repo.activeSet().sessions.map { it.profileId })
        }
    }

    @Test
    fun corruptPersistedMarkerIsNeverCoercedOrResetAndRecoveryStillRuns() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val chosen = addProfile(repo, "Explicit")
            val existing = addProfile(repo, "Existing")
            val original = (repo.startNormalProfiles(listOf(existing)) as ProfileSessionStart.Applied).started.single()
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(chosen)))
            val sql = db.openHelper.writableDatabase
            fun rawMarker(): Pair<String, String> = sql.query(
                "SELECT typeof(boot_count), CAST(boot_count AS TEXT) FROM profile_boot_claim WHERE id = 1",
            ).use { cursor ->
                check(cursor.moveToFirst())
                cursor.getString(0) to cursor.getString(1)
            }
            for ((stored, expected) in listOf(
                "4294967297" to ("integer" to "4294967297"),
                "-1" to ("integer" to "-1"),
                "0.5" to ("real" to "0.5"),
                "'not-a-count'" to ("text" to "not-a-count"),
            )) {
                sql.execSQL("INSERT OR REPLACE INTO profile_boot_claim VALUES (1, $stored)")
                var recovered = false
                AndroidStartupLaunch({ 7 }, repo::applyBootStartup) {
                    assertEquals(listOf(original), repo.activeSet().sessions)
                    recovered = true
                }.handle()
                assertTrue(recovered)
                assertEquals(expected, rawMarker())
                assertEquals(-1, db.profileDao().claimedBootCount())
            }
        }
    }

    @Test
    fun concurrentEntrypointsPersistOneClaimAndDoNotResurrectAfterEndAndReopen() = runTest {
        val name = "t144-boot-replay.db"
        context.deleteDatabase(name)
        try {
            var selected = ""
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val first = repository(db)
                val second = repository(db)
                selected = addProfile(first, "Explicit")
                first.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(selected)))
                val bootReceiver = AndroidStartupLaunch({ 13 }, first::applyBootStartup, {})
                val visibleEntry = AndroidStartupLaunch({ 13 }, second::applyBootStartup, {})
                listOf(async { bootReceiver.handle() }, async { visibleEntry.handle() }).awaitAll()
                val session = first.activeSet().sessions.single()
                assertEquals(ProfileSessionSource.AUTO_START, session.source)
                assertEquals(13, db.profileDao().claimedBootCount())
                assertEquals(ProfileCloseResult.ENDED, first.endNormalSession(session.id))
            }
            FocusManagerDatabase.create(context, name).useDatabase { reopened ->
                val repo = repository(reopened)
                repo.applyBootStartup(13)
                assertTrue(repo.activeSet().sessions.isEmpty())
                repo.applyBootStartup(14)
                assertEquals(listOf(selected), repo.activeSet().sessions.map { it.profileId })
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun manualVersusAutomaticRaceKeepsOneCauseAndItsOriginalSource() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val id = addProfile(repo, "Selected")
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(id)))
            val manual = async { repo.startNormalProfiles(listOf(id)) }
            val boot = async { repo.applyBootStartup(13) }
            val reported = when (val result = manual.await()) {
                is ProfileSessionStart.Applied -> result.started.single()
                is ProfileSessionStart.AlreadyActive -> result.sessions.single()
                else -> error("Expected one known active cause")
            }
            boot.await()
            assertEquals(listOf(reported), repo.activeSet().sessions)
            assertEquals(13, db.profileDao().claimedBootCount())
            assertEquals(
                if (reported.source == ProfileSessionSource.MANUAL) listOf(id) else emptyList<String>(),
                repo.snapshot().lastUsedProfileIds,
            )
        }
    }

    @Test
    fun failedSecondInsertRollsBackClaimAndFirstInsertThenAllowsWholeRetry() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val one = addProfile(repo, "One")
            val two = addProfile(repo, "Two")
            repo.applyBootStartup(6)
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(one, two)))
            db.openHelper.writableDatabase.execSQL(
                "CREATE TRIGGER smoke_abort_second BEFORE INSERT ON active_profile_sessions " +
                    "WHEN NEW.profile_id = '$two' BEGIN SELECT RAISE(ABORT, 'synthetic rollback'); END",
            )
            val failure = runCatching { repo.applyBootStartup(7) }.exceptionOrNull()
            assertNotNull(failure)
            assertEquals(6, db.profileDao().claimedBootCount())
            assertTrue(repo.activeSet().sessions.isEmpty())
            db.openHelper.writableDatabase.execSQL("DROP TRIGGER smoke_abort_second")
            repo.applyBootStartup(7)
            assertEquals(setOf(one, two), repo.activeSet().sessions.map { it.profileId }.toSet())
            assertEquals(7, db.profileDao().claimedBootCount())
        }
    }

    @Test
    fun deniedRuntimeAfterCommitDoesNotRollBackOrStartNewReasonOnLaterOpen() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val repo = repository(db)
            val id = addProfile(repo, "Explicit")
            repo.setStartup(AndroidStartupSelection(true, StartupProfileMode.EXPLICIT, listOf(id)))
            val denied = AndroidStartupLaunch({ 8 }, repo::applyBootStartup) {
                assertEquals(8, db.profileDao().claimedBootCount())
                throw SecurityException("synthetic FGS restriction")
            }
            assertTrue(runCatching { denied.handle() }.exceptionOrNull() is SecurityException)
            val first = repo.activeSet().sessions.single()
            val retry = AndroidStartupLaunch({ 8 }, repo::applyBootStartup) {
                assertEquals(listOf(first), repo.activeSet().sessions)
            }
            retry.handle()
            assertEquals(listOf(first), repo.activeSet().sessions)
        }
    }

    private fun repository(db: FocusManagerDatabase) = ProfileRepository(db, object : InstalledAppSource {
        override suspend fun listLaunchable(): List<InstalledApp> = emptyList()
        override suspend fun isLaunchable(packageName: String): Boolean = false
        override suspend fun labelFor(packageName: String): String? = null
    })

    private suspend fun addProfile(
        repo: ProfileRepository,
        name: String,
        protection: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL,
    ): String = (repo.create(ProfileSettings(name, protectionLevel = protection)) as ProfileWrite.Applied).profileId
}
