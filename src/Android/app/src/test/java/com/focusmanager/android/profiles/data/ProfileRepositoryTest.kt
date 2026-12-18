package com.focusmanager.android.profiles.data

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.apps.InstalledAppSource
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.SharedProfileVectorLoader
import com.focusmanager.android.profiles.composition.ProfileCompositionEvaluator
import com.focusmanager.android.profiles.composition.ProfileMode
import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.flow.collect
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.withTimeout
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProfileRepositoryTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private val apps = FakeInstalledApps(setOf("org.editor", "org.chat", "org.game"))

    @Test
    fun crudValidatesLocalAppAndSiteRulesAndKeepsPerProfileStateSeparate() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps) { 17L }
            assertEquals(ProfileWrite.Invalid, store.create(ProfileSettings("  ")))
            assertEquals(ProfileWrite.Invalid, store.create(ProfileSettings("A".repeat(121))))
            assertEquals(ProfileWrite.Invalid, store.create(ProfileSettings("Invalid order", sortOrder = -1)))
            val first = store.make(" Focus ", sortOrder = 2)
            val second = store.make("Another", sortOrder = 1)
            assertEquals(listOf(second, first), store.snapshot().profiles.map { it.id })

            assertEquals(ProfileWrite.Invalid, store.addApp(first, "bad pkg"))
            assertEquals(ProfileWrite.NotInstalled, store.addApp(first, "org.missing"))
            assertEquals(ProfileWrite.Applied(first), store.addApp(first, " org.editor "))
            assertEquals(ProfileWrite.Duplicate, store.addApp(first, "org.editor"))
            assertEquals(ProfileWrite.NotInstalled, store.addApp(first, "org.EDITOR"))

            assertEquals(ProfileWrite.Applied(first), store.addSite(first, "https://Example.COM/path"))
            assertEquals(ProfileWrite.Duplicate, store.addSite(first, "example.com/"))
            assertEquals(ProfileWrite.Invalid, store.addSite(first, "https://bad host"))
            assertEquals(ProfileWrite.Applied(first), store.update(first, ProfileSettings("Edited", ProfileMode.BLOCKLIST)))
            val profile = store.snapshot().profiles.single { it.id == first }
            assertEquals(ProfileMode.BLOCKLIST, profile.settings.mode)
            assertEquals("Edited", profile.settings.name)
            assertEquals(listOf("org.editor"), profile.applications)
            assertEquals(listOf("example.com"), profile.websites)
            assertEquals(1, profile.schemaVersion)
            assertEquals(17L, profile.createdAtEpochMs)
            assertEquals(4L, profile.revision)
            assertTrue(store.snapshot().profiles.single { it.id == second }.websites.isEmpty())
            assertEquals(ProfileWrite.Applied(first), store.removeSite(first, "https://example.com/"))
            assertEquals(ProfileWrite.NotFound, store.removeSite(first, "example.com"))
            assertEquals(ProfileWrite.Applied(first), store.removeApp(first, "org.editor"))
            assertEquals(ProfileWrite.NotFound, store.removeApp(first, "org.editor"))
            assertEquals(ProfileWrite.Applied(first), store.delete(first))
            assertEquals(ProfileWrite.NotFound, store.delete(first))
        }
    }

    @Test
    fun profileNamesFollowTheSharedCodePointLengthVectors() = runTest {
        val cases = SharedProfileVectorLoader.load("profile-name-length.json", "profile-name-length")
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val editable = store.make("Original")
            for (index in 0 until cases.length()) {
                val vector = cases.getJSONObject(index)
                val id = vector.getString("id")
                val name = vector.getString("unit").repeat(vector.getInt("copies"))
                val settings = ProfileSettings(name)
                val before = store.snapshot()
                val created = store.create(settings)
                val updated = store.update(editable, settings)
                val after = store.snapshot()
                if (vector.getBoolean("valid")) {
                    assertTrue("$id create: $created", created is ProfileWrite.Applied)
                    assertEquals("$id update", ProfileWrite.Applied(editable), updated)
                    assertEquals("$id created name", name, after.profiles.single { it.id == (created as ProfileWrite.Applied).profileId }.settings.name)
                    assertEquals("$id updated name", name, after.profiles.single { it.id == editable }.settings.name)
                } else {
                    assertEquals("$id create", ProfileWrite.Invalid, created)
                    assertEquals("$id update", ProfileWrite.Invalid, updated)
                    assertEquals("$id preserves existing names", before, after)
                }
            }
        }
    }

    @Test
    fun replacementRejectsDuplicatesAsAUnitAndKeepsExistingRowsUntilSuccess() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val id = store.make("Keep")
            store.addApp(id, "org.editor")
            val preserved = store.snapshot()
            val replacement = ProfileSettings("Replacement", ProfileMode.BLOCKLIST)
            assertEquals(ProfileWrite.Duplicate, store.replace(id, replacement, listOf("org.chat", " org.chat"), emptyList()))
            assertEquals(ProfileWrite.Duplicate, store.replace(id, replacement, emptyList(), listOf("https://a.com", "A.COM")))
            assertEquals(ProfileWrite.Invalid, store.replace(id, replacement, listOf("bad pkg"), emptyList()))
            assertEquals(ProfileWrite.NotInstalled, store.replace(id, replacement, listOf("org.missing"), emptyList()))
            assertEquals(preserved, store.snapshot())
            assertEquals(ProfileWrite.Applied(id), store.replace(id, replacement, listOf("org.chat"), listOf("https://a.com")))
            val actual = store.snapshot().profiles.single()
            assertEquals(replacement, actual.settings)
            assertEquals(listOf("org.chat"), actual.applications)
            assertEquals(listOf("a.com"), actual.websites)
            assertEquals(preserved.profiles.single().createdAtEpochMs, actual.createdAtEpochMs)
            assertEquals(preserved.profiles.single().revision + 1L, actual.revision)
        }
    }

    @Test
    fun rejectsNewInvalidSiteRulesButAllowsRemovingTheExactLegacyRowOnlyWhileInactive() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val id = store.make("Legacy websites")
            val tooLong = "*." + listOf("a".repeat(63), "b".repeat(63), "c".repeat(63), "d".repeat(62))
                .joinToString(".")
            val invalidRules = listOf(tooLong, "[:::]")
            for (pattern in invalidRules) {
                assertEquals(ProfileWrite.Invalid, store.addSite(id, pattern))
                assertEquals(ProfileWrite.Invalid, store.removeSite(id, pattern))
                assertTrue(db.profileDao().addSite(ProfileSiteRow(id, pattern)) > 0)
            }

            val session = store.start(id).single()
            for (pattern in invalidRules) {
                assertEquals(ProfileWrite.RejectedActive, store.removeSite(id, pattern))
            }
            assertEquals(invalidRules.toSet(), store.snapshot().profiles.single().websites.toSet())
            assertEquals(ProfileCloseResult.ENDED, store.endNormalSession(session.id))

            for (pattern in invalidRules) {
                assertEquals(ProfileWrite.Applied(id), store.removeSite(id, pattern))
            }
            assertTrue(store.snapshot().profiles.single().websites.isEmpty())
        }
    }

    @Test
    fun everyMutationRejectedWhenActiveAtEveryProtectionLevelButUnrelatedProfilesRemainWritable() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val inactive = store.make("Inactive")
            for (level in ProfileProtectionLevel.entries) {
                val id = store.make(level.name, level = level)
                assertEquals(ProfileWrite.Applied(id), store.addApp(id, "org.editor"))
                assertEquals(ProfileWrite.Applied(id), store.addSite(id, "a.com"))
                val active = store.start(id).single()
                val original = store.snapshot().profiles.single { it.id == id }
                val allWrites = listOf(
                    store.update(id, ProfileSettings("mutated")),
                    store.replace(id, ProfileSettings("replace"), listOf("org.game"), listOf("b.com")),
                    store.delete(id),
                    store.addApp(id, "org.game"),
                    store.removeApp(id, "org.editor"),
                    store.addSite(id, "b.com"),
                    store.removeSite(id, "a.com"),
                )
                assertTrue(allWrites.all { it == ProfileWrite.RejectedActive })
                assertEquals(original, store.snapshot().profiles.single { it.id == id })
                assertEquals(ProfileWrite.Applied(inactive), store.update(inactive, ProfileSettings("Changed")))
                if (level == ProfileProtectionLevel.NORMAL) {
                    assertEquals(ProfileCloseResult.ENDED, store.endNormalSession(active.id))
                } else {
                    assertEquals(ProfileCloseResult.PROTECTED, store.endNormalSession(active.id))
                    assertEquals(listOf(active), store.snapshot().sessions)
                    // Synthetic fixture teardown substitutes for the future authorized T103 ending.
                    assertEquals(1, db.profileDao().endSession(active.id))
                }
                assertEquals(ProfileWrite.Applied(id), store.delete(id))
            }
        }
    }

    @Test
    fun launchabilityCheckRacingSessionStartStillCannotMutateActiveRules() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val startedLookup = CompletableDeferred<Unit>()
            val finishLookup = CompletableDeferred<Unit>()
            val slowSource = object : InstalledAppSource by apps {
                override suspend fun isLaunchable(packageName: String): Boolean {
                    startedLookup.complete(Unit)
                    finishLookup.await()
                    return true
                }
            }
            val store = ProfileRepository(db, slowSource)
            val id = store.make("Race")
            val editing = async { store.addApp(id, "org.game") }
            startedLookup.await()
            store.start(id)
            finishLookup.complete(Unit)
            assertEquals(ProfileWrite.RejectedActive, editing.await())
            assertTrue(store.snapshot().profiles.single().applications.isEmpty())
        }
    }

    @Test
    fun twoSessionsPersistAfterFileReopenAndEndingOneLeavesTheOtherRules() = runTest {
        val name = "profiles-reopen-test.db"
        context.deleteDatabase(name)
        try {
            val started = FocusManagerDatabase.create(context, name).useDatabase { db ->
                val store = ProfileRepository(db, apps)
                val first = store.make("No chat")
                val second = store.make("No games")
                for (id in listOf(first, second)) store.update(id, ProfileSettings(id, ProfileMode.BLOCKLIST))
                store.addApp(first, "org.chat")
                store.addApp(second, "org.game")
                assertEquals(ProfileSessionStart.InvalidSelection, store.startProfiles(listOf(first, "missing")))
                assertTrue(store.snapshot().sessions.isEmpty())
                store.start(first, second).also {
                    assertEquals(2, it.size)
                    assertEquals(ProfileSessionStart.AlreadyActive(it), store.startProfiles(listOf(first, second, first)))
                }
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val store = ProfileRepository(db, apps)
                val evaluator = ProfileCompositionEvaluator()
                val combined = store.snapshot()
                assertEquals(started.toSet(), combined.sessions.toSet())
                assertEquals(started.map { it.profileId }.toSet(), combined.lastUsedProfileIds.toSet())
                assertFalse(evaluator.evaluateApplicationStart("org.game", combined.activeRules).isAllowed)
                assertFalse(evaluator.evaluateApplicationStart("org.chat", combined.activeRules).isAllowed)
                assertEquals(ProfileCloseResult.ENDED, store.endNormalSession(started[0].id))
                assertEquals(ProfileCloseResult.NOT_FOUND, store.endNormalSession(started[0].id))
                val remaining = store.snapshot()
                assertEquals(listOf(started[1]), remaining.sessions)
                assertEquals(listOf(started[1].profileId), remaining.lastUsedProfileIds)
                assertTrue(evaluator.evaluateApplicationStart("org.chat", remaining.activeRules).isAllowed)
                assertFalse(evaluator.evaluateApplicationStart("org.game", remaining.activeRules).isAllowed)
                assertNull(db.sessionStateDao().getSessionState())
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun startupLastUsedOnlyObservesActiveManualWhileExplicitSelectionRemainsSeparate() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val manual = store.make("Manual")
            val auto = store.make("Auto")
            val spare = store.make("Spare")
            val active = store.start(manual).single()
            assertTrue(store.startProfiles(listOf(auto), ProfileSessionSource.AUTO_START) is ProfileSessionStart.Applied)
            val prefs = AndroidStartupSelection(true, StartupProfileMode.LAST_USED, listOf(spare, auto))
            assertTrue(store.setStartup(prefs))
            assertEquals(listOf(manual), store.snapshot().lastUsedProfileIds)
            assertTrue(store.snapshot().explicitLaunchProfileIds.isEmpty())
            assertEquals(ProfileCloseResult.ENDED, store.endNormalSession(active.id))
            assertTrue(store.snapshot().lastUsedProfileIds.isEmpty())
            assertEquals(listOf(auto), store.snapshot().sessions.map { it.profileId })
            assertFalse(store.setStartup(prefs.copy(explicitProfileIds = listOf(spare, spare))))
            assertFalse(store.setStartup(prefs.copy(explicitProfileIds = listOf("missing"))))
            assertEquals(prefs, store.snapshot().startup)
            val explicit = prefs.copy(mode = StartupProfileMode.EXPLICIT)
            assertTrue(store.setStartup(explicit))
            assertEquals(listOf(spare, auto), store.snapshot().explicitLaunchProfileIds)
            assertEquals(listOf(auto), store.snapshot().sessions.map { it.profileId })
            assertEquals(ProfileWrite.Applied(spare), store.delete(spare))
            assertEquals(listOf(auto), store.snapshot().explicitLaunchProfileIds)
            assertTrue(store.setStartup(explicit.copy(enabled = false, explicitProfileIds = listOf(auto))))
            assertTrue(store.snapshot().explicitLaunchProfileIds.isEmpty())
        }
    }

    @Test
    fun manualAndExplicitStartsNeverAddOrReclassifyARowForAnActiveProfile() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val auto = store.make("Active via explicit auto-start")
            val manual = store.make("Active via manual")
            val other = store.make("Not active")
            val autoRow = (store.startProfiles(listOf(auto), ProfileSessionSource.AUTO_START) as ProfileSessionStart.Applied)
                .started.single()

            assertEquals(ProfileSessionStart.AlreadyActive(listOf(autoRow)), store.startProfiles(listOf(auto)))
            assertTrue(store.snapshot().lastUsedProfileIds.isEmpty())
            val manualRow = store.start(manual).single()
            assertEquals(
                ProfileSessionStart.AlreadyActive(listOf(manualRow)),
                store.startProfiles(listOf(manual), ProfileSessionSource.AUTO_START),
            )
            val mixed = store.startProfiles(listOf(auto, other, manual, auto)) as ProfileSessionStart.Applied
            assertEquals(listOf(autoRow, manualRow), mixed.alreadyActive)
            assertEquals(other, mixed.started.single().profileId)
            val persisted = store.snapshot()
            assertEquals(setOf(autoRow, manualRow, mixed.started.single()), persisted.sessions.toSet())
            assertEquals(setOf(manual, other), persisted.lastUsedProfileIds.toSet())
        }
    }

    @Test
    fun concurrentRepositoriesShareOneSourceAndSessionForSameProfile() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val first = ProfileRepository(db, apps)
            val second = ProfileRepository(db, apps)
            val profile = first.make("One identity")
            val gate = CompletableDeferred<Unit>()
            val manual = async {
                gate.await()
                first.startProfiles(listOf(profile), ProfileSessionSource.MANUAL)
            }
            val automatic = async {
                gate.await()
                second.startProfiles(listOf(profile), ProfileSessionSource.AUTO_START)
            }
            gate.complete(Unit)
            val results = listOf(manual.await(), automatic.await())
            val started = results.filterIsInstance<ProfileSessionStart.Applied>().single().started.single()
            assertEquals(ProfileSessionStart.AlreadyActive(listOf(started)), results.filterIsInstance<ProfileSessionStart.AlreadyActive>().single())
            val snapshot = first.snapshot()
            assertEquals(listOf(started), snapshot.sessions)
            assertEquals(if (started.source == ProfileSessionSource.MANUAL) listOf(profile) else emptyList<String>(), snapshot.lastUsedProfileIds)
        }
    }

    @Test
    fun visibleStartAcceptsOnlyReadableNormalProfilesAndIsAtomicForMixedSelection() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val normal = store.make("Normal")
            for (level in ProfileProtectionLevel.entries.filter { it != ProfileProtectionLevel.NORMAL }) {
                val protected = store.make(level.name, level = level)
                assertEquals(ProfileSessionStart.InvalidSelection, store.startNormalProfiles(listOf(normal, protected)))
                assertFalse(store.hasActiveSessions())
            }
            val unknown = store.make("Unknown")
            val sql = db.openHelper.writableDatabase
            sql.execSQL("UPDATE profiles SET schema_version = 99 WHERE profile_id = ?", arrayOf(unknown))
            assertEquals(ProfileSessionStart.InvalidSelection, store.startNormalProfiles(listOf(normal, unknown)))
            assertFalse(store.hasActiveSessions())
            val started = (store.startNormalProfiles(listOf(normal)) as ProfileSessionStart.Applied).started.single()
            assertEquals(ProfileSessionStart.AlreadyActive(listOf(started)), store.startNormalProfiles(listOf(normal)))
            assertEquals(listOf(started), store.activeSet().sessions)
        }
    }

    @Test
    fun knownProtectedActiveRowsRemainQ4NoOpsEvenInAMixedManualStart() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val protected = store.make("Previously saved", level = ProfileProtectionLevel.STRICT)
            val normal = store.make("Normal")
            val original = (store.startProfiles(listOf(protected), ProfileSessionSource.AUTO_START) as ProfileSessionStart.Applied)
                .started.single()
            assertEquals(ProfileSessionStart.AlreadyActive(listOf(original)), store.startNormalProfiles(listOf(protected)))
            assertTrue(store.snapshot().lastUsedProfileIds.isEmpty())
            val mixed = store.startNormalProfiles(listOf(normal, protected)) as ProfileSessionStart.Applied
            assertEquals(listOf(original), mixed.alreadyActive)
            assertEquals(listOf(normal), mixed.started.map { it.profileId })
            assertEquals(setOf(original, mixed.started.single()), store.snapshot().sessions.toSet())
            assertEquals(listOf(normal), store.snapshot().lastUsedProfileIds)
        }
    }

    @Test
    fun unknownProtectionModeSourceOrSchemaHasNoPermissiveEndFallback() = runTest {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val profile = store.make("Unknown future protection")
            val active = store.start(profile).single()
            val sql = db.openHelper.writableDatabase
            sql.execSQL("UPDATE profiles SET protection_level = ? WHERE profile_id = ?", arrayOf("future", profile))
            assertEquals(ProfileCloseResult.UNAVAILABLE, store.endNormalSession(active.id))
            sql.execSQL("UPDATE profiles SET protection_level = 'normal', mode = 'future' WHERE profile_id = ?", arrayOf(profile))
            assertEquals(ProfileCloseResult.UNAVAILABLE, store.endNormalSession(active.id))
            sql.execSQL("UPDATE profiles SET mode = 'allowlist', schema_version = 99 WHERE profile_id = ?", arrayOf(profile))
            assertEquals(ProfileCloseResult.UNAVAILABLE, store.endNormalSession(active.id))
            sql.execSQL("UPDATE profiles SET schema_version = 1 WHERE profile_id = ?", arrayOf(profile))
            sql.execSQL("UPDATE active_profile_sessions SET source = 'future' WHERE session_id = ?", arrayOf(active.id))
            assertEquals(ProfileCloseResult.UNAVAILABLE, store.endNormalSession(active.id))
            assertTrue(store.hasActiveSessions())
        }
    }

    @Test
    fun observersReceiveChangesEvenWhenRowCountsDoNotChange() = runBlocking {
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val store = ProfileRepository(db, apps)
            val id = store.make("Before")
            val observed = Channel<ProfileStorageSnapshot>(Channel.UNLIMITED)
            val collector = launch { store.observeSnapshot().collect { observed.send(it) } }
            try {
                assertEquals("Before", withTimeout(5_000) { observed.receive() }.profiles.single().settings.name)
                store.update(id, ProfileSettings("After"))
                assertEquals("After", withTimeout(5_000) { observed.receive() }.profiles.single().settings.name)
            } finally {
                collector.cancel()
            }
        }
    }

    private suspend fun ProfileRepository.make(
        name: String,
        sortOrder: Int = 0,
        level: ProfileProtectionLevel = ProfileProtectionLevel.NORMAL,
    ): String = (create(ProfileSettings(name, sortOrder = sortOrder, protectionLevel = level)) as ProfileWrite.Applied).profileId

    private suspend fun ProfileRepository.start(vararg ids: String): List<ActiveProfileSession> =
        (startProfiles(ids.toList()) as ProfileSessionStart.Applied).started
}
