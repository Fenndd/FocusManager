package com.focusmanager.android.protection.data

import android.app.Application
import android.content.Context
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.data.FocusManagerDatabase
import com.focusmanager.android.profiles.data.ProfileRow
import com.focusmanager.android.profiles.data.ProfileSessionRow
import com.focusmanager.android.profiles.data.useDatabase
import com.focusmanager.android.protection.domain.EmergencyConfig
import com.focusmanager.android.protection.domain.EmergencyState
import com.focusmanager.android.protection.domain.FrictionConfig
import com.focusmanager.android.protection.domain.PasswordCode
import com.focusmanager.android.protection.domain.ProtectionConfig
import com.focusmanager.android.protection.domain.ProtectionLevel
import com.focusmanager.android.protection.domain.RecoveryLanguage
import com.focusmanager.android.protection.domain.StrictConfig
import com.focusmanager.android.protection.domain.WaitScreenState
import com.focusmanager.android.triggers.ScriptedProtectedClock
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.withContext
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class ProtectionStorageTest {
    private val context get() = ApplicationProvider.getApplicationContext<Context>()
    private fun clock() = ScriptedProtectedClock("boot-fixture", 1_000, Instant.parse("2026-12-14T10:00:00Z"))
    private fun store(db: FocusManagerDatabase, clock: ScriptedProtectedClock) =
        ProtectionStorage(db, clock) { it.atOffset(ZoneOffset.UTC).toLocalDate() }
    private val monday = LocalDate.parse("2026-12-14")

    @Test
    fun snapshotAndVisibleWaitSurviveReopen() = runTest {
        val clock = clock()
        val name = "p1.db"
        context.getDatabasePath(name).parentFile?.mkdirs()
        val cfg = ProtectionConfig(ProtectionLevel.Password,
            password = PasswordCode.create("fixture-only-password", byteArrayOf(1, 2), 2))
        try {
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val storage = store(db, clock)
                insert(db, storage, "p", "s", StartedProtection(cfg, null))
                valid(storage.saveSettings(EmergencyConfig()))
                val wait = valid(storage.openExitChallenge("s", SavedWaitKind.Recovery, RecoveryLanguage.English))
                valid(wait.report(WaitScreenState.Visible))
                clock.advance(2_000)
                assertEquals(2_000L, valid(wait.report(WaitScreenState.Hidden)).wait.creditedMillis)
                clock.advance(60_000)
            }
            FocusManagerDatabase.create(context, name).useDatabase { db ->
                val storage = store(db, clock)
                assertEquals(StartedProtection(cfg, null), valid(storage.started("s")))
                assertEquals(EmergencyConfig(), valid(storage.settings()).config)
                assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
                val wait = valid(storage.openExitChallenge("s", SavedWaitKind.Recovery, RecoveryLanguage.English))
                assertEquals(2_000L, valid(wait.evaluate()).wait.creditedMillis)
                assertFalse(valid(wait.evaluate()).isComplete)
                // No typed phrase, verification result or runtime authority was persisted.
                withContext(Dispatchers.IO) {
                    assertFalse(db.protectionDao().wait("s", SavedWaitKind.Recovery.key)!!.payload.contains("fixture-only"))
                    assertFalse(db.protectionDao().started("s")!!.payload.contains("fixture-only-password"))
                }
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun atomicDebitEndsExactlyOneSessionAndDoesNotChargeCancellationOrPrematureConfirm() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            strict(db, storage, "p1", "s1")
            strict(db, storage, "p2", "s2")
            val first = valid(storage.openEmergency("s1"))
            assertEquals(EmergencyState.Waiting, valid(first.confirm()).state)
            visible(clock, first)
            assertEquals(EmergencyState.Cancelled, valid(first.cancel()).state)
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
            assertNotNull(db.protectionDao().session("s1"))
            assertEquals(ProtectionRead.Unavailable, first.confirm())

            val next = valid(storage.openEmergency("s1"))
            assertEquals(0L, valid(next.evaluate()).wait.creditedMillis)
            visible(clock, next)
            val chosen = valid(next.confirm())
            assertEquals("s1", chosen.grant?.sessionId)
            assertEquals(mapOf(monday to 1), valid(storage.uses()))
            assertNull(db.protectionDao().session("s1"))
            assertEquals(ProtectionRead.Missing, storage.started("s1"))
            assertNull(db.protectionDao().wait("s1", SavedWaitKind.Emergency.key))
            assertNotNull(db.protectionDao().session("s2"))
            assertEquals(ProtectionRead.Unavailable, storage.openEmergency("s2"))
        }
    }

    @Test
    fun deviceDateRolloverAndRollbackReuseTheRecordedQuotaWithoutCreditingWallTime() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            strict(db, storage, "p1", "s1")
            strict(db, storage, "p2", "s2")
            strict(db, storage, "p3", "s3")
            val mondayWait = valid(storage.openEmergency("s1"))
            visible(clock, mondayWait)
            assertEquals(EmergencyState.Granted, valid(mondayWait.confirm()).state)
            clock.setWallClock(86_400_000)
            val next = valid(storage.openEmergency("s2"))
            clock.setWallClock(86_400_000 * 3L)
            assertEquals(0L, valid(next.evaluate()).wait.creditedMillis)
            clock.setWallClock(-86_400_000 * 3L)
            visible(clock, next)
            assertEquals(monday.plusDays(1), valid(next.confirm()).grant?.grantedOnDeviceDate)
            clock.setWallClock(-86_400_000)
            assertEquals(ProtectionRead.Unavailable, storage.openEmergency("s3"))
            assertEquals(mapOf(monday to 1, monday.plusDays(1) to 1), valid(storage.uses()))
            assertNotNull(db.protectionDao().session("s3"))
        }
    }

    @Test
    fun changedSettingsIncludingAwayAndBackCannotReviveACompletedWait() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            val initial = EmergencyConfig(delayMinutes = 1)
            assertEquals(1L, valid(storage.saveSettings(initial)).revision)
            strict(db, storage, "p", "s")
            val old = valid(storage.openEmergency("s"))
            visible(clock, old)
            assertEquals(2L, valid(storage.saveSettings(initial.copy(maxUsesPerPeriod = 2))).revision)
            assertEquals(3L, valid(storage.saveSettings(initial)).revision)
            assertEquals(ProtectionRead.Unavailable, old.confirm())
            assertEquals(ProtectionRead.Unavailable, storage.openEmergency("s"))
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
            assertNotNull(db.protectionDao().session("s"))
            valid(storage.discardStaleEmergencyWait("s"))
            val fresh = valid(storage.openEmergency("s"))
            assertEquals(0L, valid(fresh.evaluate()).wait.creditedMillis)
        }
    }

    @Test
    fun damagedFutureOrMissingRowsAreNotResetAndCannotAuthorize() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            strict(db, storage, "p", "s")
            assertEquals(ProtectionRead.Missing, storage.openEmergency("s"))
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            val held = valid(storage.openEmergency("s"))
            visible(clock, held)
            val raw = EmergencyUseRow(monday.toString(), "1", """{"uses":false}""")
            db.protectionDao().putUse(raw)
            assertEquals(ProtectionRead.Corrupt, storage.uses())
            assertEquals(ProtectionRead.Corrupt, held.confirm())
            assertEquals(listOf(raw), db.protectionDao().uses())
            assertNotNull(db.protectionDao().session("s"))
            val future = raw.copy(stateVersion = "97", payload = "{}")
            db.protectionDao().putUse(future)
            assertEquals(ProtectionRead.UnsupportedVersion, storage.openEmergency("s"))
            assertEquals(listOf(future), db.protectionDao().uses())
            val futureSettings = EmergencySettingsRow(stateVersion = "2", payload = "{}")
            db.protectionDao().putSettings(futureSettings)
            assertEquals(ProtectionRead.UnsupportedVersion, storage.saveSettings(EmergencyConfig()))
            assertEquals(listOf(futureSettings), db.protectionDao().settings())
        }
    }

    @Test
    fun corruptOrFutureWaitIsNotSilentlyOverwrittenAndNoSnapshotIsInferredForLegacy() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            db.profileDao().create(profile("legacy", ProtectionLevel.Strict))
            db.profileDao().startSession(ProfileSessionRow("legacy-session", "legacy", "manual", 123))
            assertEquals(ProtectionRead.Missing, storage.started("legacy-session"))
            assertEquals(ProtectionRead.Missing, storage.openEmergency("legacy-session"))
            strict(db, storage, "p", "s")
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            val corrupt = ResumableWaitRow("s", SavedWaitKind.Emergency.key, "1",
                """{"id":"a","credited":61000,"required":60000,"policyRevision":1}""")
            db.protectionDao().putWait(corrupt)
            assertEquals(ProtectionRead.Corrupt, storage.openEmergency("s"))
            assertEquals(corrupt, db.protectionDao().wait("s", SavedWaitKind.Emergency.key))
            val future = corrupt.copy(stateVersion = "9")
            db.protectionDao().putWait(future)
            assertEquals(ProtectionRead.UnsupportedVersion, storage.discardStaleEmergencyWait("s"))
            assertEquals(future, db.protectionDao().wait("s", SavedWaitKind.Emergency.key))
            db.openHelper.writableDatabase.execSQL("UPDATE resumable_exit_waits SET kind = 'unknown', state_version = '1' WHERE session_id = 's'")
            assertEquals(ProtectionRead.Corrupt, storage.openEmergency("s"))
            assertNull(db.protectionDao().wait("s", SavedWaitKind.Emergency.key))
            assertEquals(corrupt.copy(kind = "unknown"), db.protectionDao().wait("s", "unknown"))
        }
    }

    @Test
    fun strictNeedsAnObservedFiniteDeadlineAndCannotSpendAfterExpiryOrReboot() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            val config = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
            db.profileDao().create(profile("no-deadline", ProtectionLevel.Strict))
            assertEquals(ProtectionRead.Unavailable, storage.insertWithStartedProtection(
                ProfileSessionRow("never-started", "no-deadline", "manual", 10), 1, StartedProtection(config, null)))
            assertNull(db.protectionDao().session("never-started"))
            assertEquals(ProtectionRead.Unavailable, storage.insertWithStartedProtection(
                ProfileSessionRow("stale-profile", "no-deadline", "manual", 10), 0,
                StartedProtection(config, FiniteDeadline("boot-fixture", 62_000))))
            assertNull(db.protectionDao().session("stale-profile"))
            insert(db, storage, "p", "s", StartedProtection(config, FiniteDeadline("boot-fixture", 62_000)))
            val wait = valid(storage.openEmergency("s"))
            visible(clock, wait)
            clock.advance(1_000)
            assertEquals(ProtectionRead.Unavailable, wait.confirm())
            assertNotNull(db.protectionDao().session("s"))
            strict(db, storage, "p2", "s2")
            val beforeBoot = valid(storage.openEmergency("s2"))
            visible(clock, beforeBoot)
            clock.reboot(1_000_000, 10)
            assertEquals(ProtectionRead.Unavailable, beforeBoot.confirm())
            assertEquals(ProtectionRead.Unavailable, storage.openEmergency("s2"))
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
        }
    }

    @Test
    fun failedEndAfterDebitRollsBackAndDoesNotLeakInMemoryGrant() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            strict(db, storage, "p", "s")
            val wait = valid(storage.openEmergency("s"))
            visible(clock, wait)
            db.openHelper.writableDatabase.execSQL("""
                CREATE TRIGGER reject_finish BEFORE DELETE ON active_profile_sessions
                WHEN OLD.session_id = 's' BEGIN SELECT RAISE(ABORT, 'fixture rollback'); END
            """.trimIndent())
            assertEquals(ProtectionRead.Unavailable, wait.confirm())
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
            assertNotNull(db.protectionDao().session("s"))
            assertNotNull(db.protectionDao().started("s"))
            db.openHelper.writableDatabase.execSQL("DROP TRIGGER reject_finish")
            assertEquals(ProtectionRead.Unavailable, wait.confirm())
            val reopened = valid(storage.openEmergency("s"))
            assertEquals("s", valid(reopened.confirm()).grant?.sessionId)
            assertEquals(mapOf(monday to 1), valid(storage.uses()))
        }
    }

    @Test
    fun twoHandlesFinishOnlyOnceWithTwoUses() = runTest {
        val clock = clock()
        val name = "p2.db"
        context.getDatabasePath(name).parentFile?.mkdirs()
        try {
            FocusManagerDatabase.create(context, name).useDatabase { a ->
                FocusManagerDatabase.create(context, name).useDatabase { b ->
                    val first = store(a, clock)
                    val second = store(b, clock)
                    valid(first.saveSettings(EmergencyConfig(maxUsesPerPeriod = 2, delayMinutes = 1)))
                    strict(a, first, "p", "s")
                    strict(a, first, "other", "other-session")
                    val waiter = valid(first.openEmergency("s"))
                    visible(clock, waiter)
                    val attached = valid(second.openEmergency("s"))
                    val xa = async { waiter.confirm() }
                    val xb = async { attached.confirm() }
                    val grants = listOf(xa.await(), xb.await()).count {
                        it is ProtectionRead.Valid && it.value.grant != null
                    }
                    assertEquals(1, grants)
                    assertEquals(mapOf(monday to 1), valid(first.uses()))
                    withContext(Dispatchers.IO) {
                        assertNotNull(a.protectionDao().session("other-session"))
                    }
                }
            }
        } finally {
            context.deleteDatabase(name)
        }
    }

    @Test
    fun frictionCheckpointCancellationDoesNotPermitOldHandleToRecreateWait() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            insert(db, storage, "p", "s", StartedProtection(ProtectionConfig(ProtectionLevel.Friction, FrictionConfig(5)), null))
            val a = valid(storage.openExitChallenge("s", SavedWaitKind.Friction, RecoveryLanguage.English))
            val b = valid(storage.openExitChallenge("s", SavedWaitKind.Friction, RecoveryLanguage.English))
            valid(a.report(WaitScreenState.Visible))
            clock.advance(2_000)
            valid(a.report(WaitScreenState.Hidden))
            assertEquals(2_000L, valid(storage.openExitChallenge("s", SavedWaitKind.Friction, RecoveryLanguage.English)).let {
                valid(it.evaluate()).wait.creditedMillis
            })
            valid(a.cancel())
            val fresh = valid(storage.openExitChallenge("s", SavedWaitKind.Friction, RecoveryLanguage.English))
            assertEquals(0L, valid(fresh.evaluate()).wait.creditedMillis)
            assertEquals(ProtectionRead.Unavailable, b.report(WaitScreenState.Visible))
        }
    }

    @Test
    fun outstandingEmergencyHandleCannotUseSameTokenWithChangedImmutableWaitFields() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            strict(db, storage, "p1", "s1")
            strict(db, storage, "p2", "s2")
            val dispatcher = db.protectionDao()
            for ((id, change) in listOf<Pair<String, (StoredWait) -> StoredWait>>(
                "s1" to { previous: StoredWait -> previous.copy(requiredMillis = previous.requiredMillis + 1) },
                "s2" to { previous: StoredWait -> previous.copy(policyRevision = checkNotNull(previous.policyRevision) + 1) },
            )) {
                val handle = valid(storage.openEmergency(id))
                visible(clock, handle)
                val old = checkNotNull(dispatcher.wait(id, SavedWaitKind.Emergency.key))
                val changed = old.copy(payload = ProtectionStorageCodec.wait(change(valid(ProtectionStorageCodec.wait(old)))))
                dispatcher.putWait(changed)
                assertEquals(ProtectionRead.Unavailable, handle.confirm())
                assertEquals(changed, dispatcher.wait(id, SavedWaitKind.Emergency.key))
            }
            assertNotNull(dispatcher.session("s1"))
            assertNotNull(dispatcher.session("s2"))
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
        }
    }

    @Test
    fun outstandingFrictionHandleCannotCancelSameTokenWithDifferentDuration() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            insert(db, storage, "p", "s", StartedProtection(ProtectionConfig(ProtectionLevel.Friction, FrictionConfig(5)), null))
            val handle = valid(storage.openExitChallenge("s", SavedWaitKind.Friction, RecoveryLanguage.English))
            val dao = db.protectionDao()
            val old = checkNotNull(dao.wait("s", SavedWaitKind.Friction.key))
            val changedWait = valid(ProtectionStorageCodec.wait(old)).copy(requiredMillis = 6_000)
            val changed = old.copy(payload = ProtectionStorageCodec.wait(changedWait))
            dao.putWait(changed)
            assertEquals(ProtectionRead.Unavailable, handle.cancel())
            assertEquals(changed, dao.wait("s", SavedWaitKind.Friction.key))
            assertNotNull(dao.session("s"))
        }
    }
    @Test
    fun storageRejectsDuplicateSnapshotFieldsAndValidLookingWrongSqliteType() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            strict(db, storage, "p", "s")
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            val dao = db.protectionDao()
            val old = checkNotNull(dao.started("s"))
            val sql = db.openHelper.writableDatabase
            val duplicate = old.payload.dropLast(1) + ",\"level\":\"Strict\"}"
            sql.execSQL("UPDATE started_with_protection SET payload = ? WHERE session_id = 's'", arrayOf(duplicate))
            assertEquals(ProtectionRead.Corrupt, storage.started("s"))
            assertEquals(ProtectionRead.Corrupt, storage.openEmergency("s"))
            assertEquals(duplicate, dao.started("s")?.payload)
            sql.execSQL("UPDATE started_with_protection SET payload = CAST(? AS BLOB) WHERE session_id = 's'", arrayOf(old.payload))
            assertEquals(ProtectionRead.Corrupt, storage.started("s"))
            assertEquals(ProtectionRead.Corrupt, storage.openEmergency("s"))
            sql.query("SELECT typeof(payload) FROM started_with_protection WHERE session_id = 's'").use {
                assertTrue(it.moveToFirst())
                assertEquals("blob", it.getString(0))
            }
            assertNotNull(dao.session("s"))
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
        }
    }
    @Test
    fun startedWithSerializationMustRoundTripBeforeCreatingEitherRow() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            fun state(phrase: String) = StartedProtection(
                ProtectionConfig(ProtectionLevel.Friction, FrictionConfig(5, phrase)), null)
            val bare = "fixture"
            val padding = ProtectionStorageCodec.maximumPayloadChars - ProtectionStorageCodec.started(state(bare)).length
            val boundary = state(" ".repeat(padding) + bare)
            val oversized = state(" ".repeat(padding + 1) + bare)
            assertTrue(ProtectionStorageCodec.valid(oversized)) // T102 counts only the trimmed phrase.
            assertEquals(ProtectionStorageCodec.maximumPayloadChars, ProtectionStorageCodec.started(boundary).length)
            assertEquals(ProtectionStorageCodec.maximumPayloadChars + 1, ProtectionStorageCodec.started(oversized).length)
            insert(db, storage, "valid-p", "valid-s", boundary)
            db.profileDao().create(profile("oversized-p", ProtectionLevel.Friction))
            assertEquals(ProtectionRead.Unavailable, storage.insertWithStartedProtection(
                ProfileSessionRow("oversized-s", "oversized-p", "manual", 2), 1, oversized))
            assertNull(db.protectionDao().session("oversized-s"))
            assertNull(db.protectionDao().started("oversized-s"))
            assertTrue(boundary == valid(storage.started("valid-s")))
            assertNotNull(db.protectionDao().session("valid-s"))
        }
    }
    @Test
    fun oversizedRawSettingsSingletonCannotAliasOneOrDebit() = runTest {
        val clock = clock()
        FocusManagerDatabase.createInMemory(context).useDatabase { db ->
            val storage = store(db, clock)
            valid(storage.saveSettings(EmergencyConfig(delayMinutes = 1)))
            strict(db, storage, "p", "s")
            val handle = valid(storage.openEmergency("s"))
            visible(clock, handle)
            val sql = db.openHelper.writableDatabase
            sql.execSQL("UPDATE emergency_exit_settings SET id = 4294967297 WHERE id = 1")
            assertEquals(ProtectionRead.Corrupt, storage.settings())
            assertEquals(ProtectionRead.Corrupt, storage.saveSettings(EmergencyConfig()))
            assertEquals(ProtectionRead.Corrupt, handle.confirm())
            assertEquals(ProtectionRead.Corrupt, storage.openEmergency("s"))
            assertNotNull(db.protectionDao().session("s"))
            assertNotNull(db.protectionDao().wait("s", SavedWaitKind.Emergency.key))
            assertEquals(emptyMap<LocalDate, Int>(), valid(storage.uses()))
            sql.query("SELECT id FROM emergency_exit_settings").use {
                assertTrue(it.moveToFirst())
                assertEquals(4_294_967_297L, it.getLong(0))
                assertFalse(it.moveToNext())
            }
        }
    }
    private fun profile(id: String, level: ProtectionLevel) =
        ProfileRow(id, 1, "Fixture", "blocklist", 0, level.name.lowercase(), 1, 1, 1)

    private suspend fun strict(db: FocusManagerDatabase, storage: ProtectionStorage, p: String, s: String) {
        insert(db, storage, p, s, StartedProtection(
            ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig()), FiniteDeadline("boot-fixture", 600_000)))
    }

    private suspend fun insert(db: FocusManagerDatabase, storage: ProtectionStorage, p: String, s: String, data: StartedProtection) {
        db.profileDao().create(profile(p, data.protection.level))
        valid(storage.insertWithStartedProtection(ProfileSessionRow(s, p, "manual", 2), 1, data))
    }

    private suspend fun visible(clock: ScriptedProtectedClock, handle: ProtectionStorage.LocalEmergency) {
        valid(handle.report(WaitScreenState.Visible))
        repeat(12) {
            clock.advance(5_000)
            valid(handle.report(WaitScreenState.Visible))
        }
    }

    private fun <T> valid(result: ProtectionRead<T>): T {
        check(result is ProtectionRead.Valid) { "Expected successful storage result, got ${result::class.simpleName}" }
        return result.value
    }
}
