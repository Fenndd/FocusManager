package com.focusmanager.android.protection.domain

import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.ProtectedTimeReading

enum class WaitScreenState { Visible, Hidden, DeviceLocked, DisplayOff }
data class VisibleWaitSnapshot(val creditedMillis: Long)
data class VisibleWaitProgress(val creditedMillis: Long, val requiredMillis: Long, val isComplete: Boolean)

/** The host supplies fresh visibility signals; wall time and reboot downtime never credit a wait. */
class VisibleWait(
    private val clock: ProtectedClock,
    val requiredMillis: Long,
    private val freshnessMillis: Long = 5_000,
    saved: VisibleWaitSnapshot? = null,
) {
    init {
        require(requiredMillis >= 0 && freshnessMillis > 0) { "Invalid waiting interval" }
    }

    val stateLost = saved != null && saved.creditedMillis < 0
    var timeUnverified = false
        private set
    private var credited = saved?.creditedMillis?.coerceIn(0, requiredMillis) ?: 0
    private var anchor = clock.read()
    private var vouchStart: Long? = null

    @Synchronized
    fun report(state: WaitScreenState): VisibleWaitProgress {
        credit(clock.read())
        vouchStart = if (state == WaitScreenState.Visible) anchor.monotonicMillis else null
        return progress()
    }

    @Synchronized
    fun evaluate(): VisibleWaitProgress {
        credit(clock.read())
        return progress()
    }

    @Synchronized
    fun snapshot() = VisibleWaitSnapshot(evaluate().creditedMillis)

    private fun progress() = VisibleWaitProgress(credited, requiredMillis, credited >= requiredMillis)

    private fun credit(now: ProtectedTimeReading) {
        val previous = anchor.monotonicMillis
        val current = now.monotonicMillis
        val start = vouchStart
        if (current == null || (previous != null && (now.bootId != anchor.bootId || current < previous))) {
            timeUnverified = true
            vouchStart = null
        } else if (previous != null && start != null && credited < requiredMillis) {
            val end = if (start > Long.MAX_VALUE - freshnessMillis) Long.MAX_VALUE else start + freshnessMillis
            val overlapStart = maxOf(previous, start)
            val overlapEnd = minOf(current, end)
            if (overlapEnd > overlapStart) {
                credited += minOf(requiredMillis - credited, overlapEnd - overlapStart)
            }
        }
        anchor = now
    }
}

enum class PhraseInputMethod { Typed, Pasted }
enum class PhraseResult { Accepted, WaitNotComplete, PasteNotAllowed, Mismatch, NoPhraseRequired, Cancelled }
enum class RecoveryLanguage { English, Russian }

data class ExitChallengeStatus(
    val wait: VisibleWaitProgress,
    val phraseRequired: Boolean,
    val phraseAccepted: Boolean,
    val isCancelled: Boolean,
) {
    val isComplete: Boolean get() = !isCancelled && wait.isComplete && (!phraseRequired || phraseAccepted)
}

class ExitChallenge private constructor(private val wait: VisibleWait, private val phrase: String?) {
    private var phraseAccepted = false
    private var cancelled = false
    val stateLost: Boolean get() = wait.stateLost
    val timeUnverified: Boolean @Synchronized get() = wait.timeUnverified

    @Synchronized
    fun reportScreen(state: WaitScreenState) = status(if (cancelled) wait.evaluate() else wait.report(state))

    @Synchronized
    fun evaluate() = status(wait.evaluate())

    @Synchronized
    fun submitPhrase(entered: String, method: PhraseInputMethod): PhraseResult {
        val progress = wait.evaluate()
        if (cancelled) return PhraseResult.Cancelled
        val required = phrase ?: return PhraseResult.NoPhraseRequired
        if (!progress.isComplete) return PhraseResult.WaitNotComplete
        if (method != PhraseInputMethod.Typed) return PhraseResult.PasteNotAllowed
        if (!matchesPhrase(required, entered)) return PhraseResult.Mismatch
        phraseAccepted = true
        return PhraseResult.Accepted
    }

    @Synchronized
    fun saveProgress() = if (cancelled) VisibleWaitSnapshot(0) else wait.snapshot()

    @Synchronized
    fun cancel() { cancelled = true }

    private fun status(progress: VisibleWaitProgress) = ExitChallengeStatus(
        if (cancelled) VisibleWaitProgress(0, progress.requiredMillis, false) else progress,
        phrase != null, phraseAccepted, cancelled,
    )

    companion object {
        fun friction(config: FrictionConfig, clock: ProtectedClock, saved: VisibleWaitSnapshot? = null, freshnessMillis: Long = 5_000): ExitChallenge {
            require(ProtectionPolicy.validateFriction(config).isEmpty()) { "Invalid friction configuration" }
            return ExitChallenge(VisibleWait(clock, config.waitSeconds * 1_000L, freshnessMillis, saved),
                config.requiredPhrase?.trim(::sharedWhitespace)?.takeIf { it.isNotEmpty() })
        }

        fun recovery(config: PasswordConfig, language: RecoveryLanguage, clock: ProtectedClock,
                     saved: VisibleWaitSnapshot? = null, freshnessMillis: Long = 5_000): ExitChallenge {
            require(config.recoveryWaitMinutes in 1..30) { "Invalid recovery interval" }
            val phrase = when (language) {
                RecoveryLanguage.English -> "I deliberately disable protection"
                RecoveryLanguage.Russian -> "Я осознанно отключаю защиту"
            }
            return ExitChallenge(VisibleWait(clock, config.recoveryWaitMinutes * 60_000L, freshnessMillis, saved), phrase)
        }

        internal fun matchesPhrase(required: String, entered: String): Boolean {
            val a = required.trim(::sharedWhitespace)
            val b = entered.trim(::sharedWhitespace)
            if (a.length != b.length) return false
            var index = 0
            while (index < a.length) {
                val x = a.codePointAt(index)
                val y = b.codePointAt(index)
                if (x != y && ((x < 128) != (y < 128) || Character.toUpperCase(x) != Character.toUpperCase(y))) return false
                index += Character.charCount(x)
            }
            return true
        }
    }
}
