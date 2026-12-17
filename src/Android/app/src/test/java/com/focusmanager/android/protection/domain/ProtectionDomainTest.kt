package com.focusmanager.android.protection.domain

import com.focusmanager.android.triggers.ScriptedProtectedClock
import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.io.File
import java.time.LocalDate
import java.time.ZoneOffset
import java.util.concurrent.CountDownLatch
import java.util.concurrent.Executors
import java.util.concurrent.TimeUnit
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

class ProtectionDomainTest {
    @Test
    fun pureSourcesExistAndDoNotImportAndroidFrameworkOrAndroidX() {
        val vectors = File(checkNotNull(System.getProperty("focusmanager.testVectorsDir")))
        val packageDir = vectors.canonicalFile.parentFile.resolve(
            "src/Android/app/src/main/java/com/focusmanager/android/protection/domain")
        assertTrue("Expected exact production package directory", packageDir.isDirectory)
        val sources = packageDir.walkTopDown().filter { it.isFile && it.extension == "kt" }.toList()
        assertTrue("No Kotlin files were scanned", sources.isNotEmpty())
        for (source in sources) {
            val frameworkImport = Regex("^\\s*import\\s+(android|androidx)\\.", RegexOption.MULTILINE)
            assertFalse(source.name, frameworkImport.containsMatchIn(source.readText(Charsets.UTF_8)))
        }
    }

    @Test
    fun credentialMaterialIsNotPrintedOrEchoedOnInvalidInputs() {
        val secret = "fixture-not-for-logs".repeat(4)
        val stored = PasswordConfig(secret, secret, secret)
        assertFalse(stored.toString().contains(secret))
        assertFalse(ProtectionConfig(ProtectionLevel.Password, password = stored).toString().contains(secret))
        assertFalse(FrictionConfig(30, secret).toString().contains(secret))
        val failure = assertThrows(IllegalArgumentException::class.java) {
            PasswordCode.create(secret, byteArrayOf(1), 1)
        }
        assertFalse(failure.toString().contains(secret))
        assertEquals(CodeVerification.UnsupportedAlgorithm, PasswordCode.verify(stored, secret))
        assertEquals(CodeVerification.MalformedStoredHash,
            PasswordCode.verify(PasswordConfig(secret, PasswordCode.algorithm, secret), secret))
    }

    @Test
    fun phrasesUseOrdinalComparisonNotTheJvmDottedIOrControlTrim() {
        assertTrue(ExitChallenge.matchesPhrase("ПРИМЕР", "\u0085пример\u00A0"))
        assertTrue(ExitChallenge.matchesPhrase("Σ", "ς"))
        assertFalse(ExitChallenge.matchesPhrase("I", "İ"))
        assertFalse(ExitChallenge.matchesPhrase("I", "ı"))
        assertFalse(ExitChallenge.matchesPhrase("S", "ſ"))
        assertFalse(ExitChallenge.matchesPhrase("a", "\u001Ca"))
    }

    @Test
    fun legacyHashVerificationIsIndependentOfNewCodeRulesAndMalformedUtf16MatchesDotnet() {
        val stored = PasswordCode.create("a\uFFFDbc", byteArrayOf(1, 2), 2)
        assertEquals(CodeVerification.Match, PasswordCode.verify(stored, "a\uD800bc"))
        val expected = PasswordCode.deriveKey("", byteArrayOf(2), 3, 16)
        val key = java.util.Base64.getEncoder().encodeToString(expected)
        val legacy = PasswordConfig("pbkdf2-sha256\$v1\$i=3\$$key", PasswordCode.algorithm, "Ag==")
        assertEquals(CodePolicyResult.Empty, PasswordCode.validateNewCode(""))
        assertEquals(CodeVerification.Match, PasswordCode.verify(legacy, ""))
    }

    @Test
    fun lostMonotonicAndRebootNeverCreditEvenTrustedWallTime() {
        val clock = ScriptedProtectedClock(wallTrusted = true)
        val wait = VisibleWait(clock, 30_000)
        wait.report(WaitScreenState.Visible)
        clock.advance(2_000)
        assertEquals(2_000L, wait.evaluate().creditedMillis)
        clock.monotonicMillis = null
        clock.setWallClock(300_000)
        assertEquals(2_000L, wait.evaluate().creditedMillis)
        assertTrue(wait.timeUnverified)
        clock.reboot(1_000_000, 1_200)
        clock.advance(25_000)
        assertEquals(2_000L, wait.evaluate().creditedMillis)
        val reopened = VisibleWait(clock, 30_000, saved = wait.snapshot())
        clock.advance(60_000)
        assertEquals(2_000L, reopened.evaluate().creditedMillis)
    }

    @Test
    fun boundedVisibleCreditCannotOverflowCloseToMaximumClock() {
        val clock = ScriptedProtectedClock(monotonicMillis = Long.MAX_VALUE - 10)
        val wait = VisibleWait(clock, 30_000)
        wait.report(WaitScreenState.Visible)
        clock.advance(10)
        assertEquals(10L, wait.evaluate().creditedMillis)
    }

    @Test
    fun twoReadySessionsCannotBothSpendTheOnlyAllowance() {
        val ledger = EmergencyLedger(EmergencyConfig(delayMinutes = 1))
        val clock = ScriptedProtectedClock()
        val protection = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
        val calendar = DeviceCalendar { it.atOffset(ZoneOffset.UTC).toLocalDate() }
        val ready = listOf("s1", "s2").map { id ->
            EmergencyExit(id, protection, clock, calendar, ledger).apply { request(EmergencyWaitSnapshot(id, ledger.settings, VisibleWaitSnapshot(60_000))) }
        }
        val pool = Executors.newFixedThreadPool(2)
        val go = CountDownLatch(1)
        try {
            val futures = ready.map { machine -> pool.submit<EmergencyStatus> { go.await(); machine.confirm() } }
            go.countDown()
            val results = futures.map { it.get(5, TimeUnit.SECONDS) }
            val granted = results.single { it.state == EmergencyState.Granted }
            assertEquals(granted.sessionId, granted.grant?.sessionId)
            assertEquals(EmergencyDenial.AllowanceExhausted, results.single { it.state == EmergencyState.Denied }.denial)
            assertEquals(mapOf(LocalDate.EPOCH to 1), ledger.snapshot().usesByDate)
        } finally {
            pool.shutdownNow()
        }
    }

    @Test
    fun finalConfirmationDoesNotAuthorizeWhenCalendarOrStoreIsUnavailable() {
        val ledger = EmergencyLedger(EmergencyConfig(delayMinutes = 1))
        val protection = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
        val clock = ScriptedProtectedClock()
        var missingWall = false
        val sampled = ProtectedClock {
            if (missingWall) ProtectedTimeReading(clock.monotonicMillis, clock.bootId) else clock.read()
        }
        val calendar = DeviceCalendar { it.atOffset(ZoneOffset.UTC).toLocalDate() }
        val pending = EmergencyExit("s1", protection, sampled, calendar, ledger)
        pending.request(EmergencyWaitSnapshot("s1", ledger.settings, VisibleWaitSnapshot(60_000)))
        missingWall = true
        assertEquals(EmergencyDenial.CalendarUnavailable, pending.confirm().denial)
        assertTrue(ledger.snapshot().usesByDate.orEmpty().isEmpty())
        missingWall = false
        val rejects = object : EmergencyAllowance by ledger {
            override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig) = EmergencyCommit.AllowanceUnavailable
        }
        val failedDebit = EmergencyExit("s2", protection, sampled, calendar, rejects)
        failedDebit.request(EmergencyWaitSnapshot("s2", ledger.settings, VisibleWaitSnapshot(60_000)))
        assertNull(failedDebit.confirm().grant)
        assertTrue(ledger.snapshot().usesByDate.orEmpty().isEmpty())
    }

    @Test
    fun staleSettingsCannotSpendEvenIfWaitCompletedBeforeThePolicyChanged() {
        val initial = EmergencyConfig(delayMinutes = 2)
        val clock = ScriptedProtectedClock()
        val protection = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
        val calendar = DeviceCalendar { it.atOffset(ZoneOffset.UTC).toLocalDate() }
        val changes = listOf(initial.copy(enabled = false), initial.copy(period = AllowancePeriod.Week),
            initial.copy(maxUsesPerPeriod = 2), initial.copy(delayMinutes = 1))
        var storage = EmergencyLedger(initial)
        var attempted = 0
        val ledger = object : EmergencyAllowance {
            override val settings get() = storage.settings
            override val stateLost get() = storage.stateLost
            override fun status(deviceDate: LocalDate) = storage.status(deviceDate)
            override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig): EmergencyCommit {
                attempted++
                return storage.tryCommit(sessionId, deviceDate, expectedSettings)
            }
        }
        for (changed in changes) {
            storage = EmergencyLedger(initial)
            val pending = EmergencyExit("s1", protection, clock, calendar, ledger)
            pending.request(EmergencyWaitSnapshot("s1", initial, VisibleWaitSnapshot(120_000)))
            val saved = checkNotNull(pending.saveWait())
            storage = EmergencyLedger(changed)
            assertEquals(EmergencyDenial.SettingsChanged, pending.confirm().denial)
            assertTrue(storage.snapshot().usesByDate.orEmpty().isEmpty())
            if (changed.enabled) {
                assertEquals(EmergencyDenial.SettingsChanged, pending.request(saved).denial)
                assertEquals(0L, pending.request().wait.creditedMillis)
                assertEquals(EmergencyState.Cancelled, pending.cancel().state)
            }
        }
        assertEquals(0, attempted)
    }

    @Test
    fun finalCommitCanRejectARaceAndOnlyFinishTheSelectedSessionOnce() {
        val initial = EmergencyConfig(delayMinutes = 1, maxUsesPerPeriod = 2)
        val clock = ScriptedProtectedClock()
        val protection = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
        val calendar = DeviceCalendar { it.atOffset(ZoneOffset.UTC).toLocalDate() }
        val stable = EmergencyLedger(initial)
        val changed = EmergencyLedger(initial.copy(period = AllowancePeriod.Week))
        val racing = object : EmergencyAllowance by stable {
            // The setting changes after the state machine read it but before the atomic write.
            override fun tryCommit(sessionId: String, deviceDate: LocalDate, expectedSettings: EmergencyConfig) =
                changed.tryCommit(sessionId, deviceDate, expectedSettings)
        }
        val exit = EmergencyExit("s1", protection, clock, calendar, racing)
        assertEquals(EmergencyDenial.SettingsChanged,
            exit.request(EmergencyWaitSnapshot("s2", initial, VisibleWaitSnapshot(60_000))).denial)
        exit.request(EmergencyWaitSnapshot("s1", initial, VisibleWaitSnapshot(60_000)))
        assertEquals(EmergencyDenial.SettingsChanged, exit.confirm().denial)
        assertTrue(changed.snapshot().usesByDate.orEmpty().isEmpty())
        assertEquals(EmergencyCommit.Committed, stable.tryCommit("s1", LocalDate.EPOCH, initial))
        assertEquals(EmergencyCommit.SessionNotActive, stable.tryCommit("s1", LocalDate.EPOCH, initial))
        assertEquals(mapOf(LocalDate.EPOCH to 1), stable.snapshot().usesByDate)
    }
    @Test
    fun corruptLedgerIsExplicitAndCannotOverflowWeeklyQuota() {
        val config = EmergencyConfig(period = AllowancePeriod.Week)
        val ledger = EmergencyLedger(config, EmergencyLedgerSnapshot(mapOf(LocalDate.EPOCH to Int.MAX_VALUE)))
        assertTrue(ledger.stateLost)
        assertEquals(mapOf(LocalDate.EPOCH to Int.MAX_VALUE), ledger.snapshot().usesByDate)
        assertNull(ledger.status(LocalDate.EPOCH))
        assertEquals(EmergencyCommit.AllowanceUnavailable, ledger.tryCommit("s1", LocalDate.EPOCH, config))
        assertTrue(checkNotNull(EmergencyLedger(config).status(LocalDate.EPOCH)).usedInPeriod == 0)
        val protection = ProtectionConfig(ProtectionLevel.Strict, strict = StrictConfig())
        val exit = EmergencyExit("s1", protection, ScriptedProtectedClock(),
            DeviceCalendar { it.atOffset(ZoneOffset.UTC).toLocalDate() }, ledger)
        assertEquals(EmergencyDenial.AllowanceUnavailable, exit.request().denial)
        assertNull(exit.confirm().grant)
        val bounded = EmergencyLedger(config, EmergencyLedgerSnapshot(mapOf(LocalDate.EPOCH to 10_000)))
        assertTrue(checkNotNull(bounded.status(LocalDate.EPOCH.plusDays(1))).isExhausted)
        assertEquals(EmergencyCommit.AllowanceExhausted, bounded.tryCommit("s1", LocalDate.EPOCH.plusDays(1), config))
    }
}
