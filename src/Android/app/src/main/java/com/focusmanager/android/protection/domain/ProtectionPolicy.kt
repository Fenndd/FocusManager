package com.focusmanager.android.protection.domain

enum class ProtectionLevel { Normal, Friction, Password, Strict }
enum class ProtectionAction { EndSession, PauseSession, ShortenSession, ExtendSession, ControlledServiceStop, EditActiveProfile }
enum class RequiredCheck { None, Confirmation, FrictionChallenge, PasswordOrRecovery }
enum class DenialReason { None, StrictNoEarlyExit, StrictBlocksServiceStop, ActiveProfileReadOnly, StrictRequiresFiniteDeadline }
enum class DecisionKind { Allowed, CheckRequired, Denied }
enum class ProtectionChange { Unchanged, Strengthened, Weakened, Mixed }
enum class ProtectionIssue {
    FrictionMissing, PasswordMissing, StrictMissing, FrictionNoTask, FrictionWaitOutOfRange, FrictionPhraseInvalid,
    RecoveryWaitOutOfRange,
}

data class FrictionConfig(val waitSeconds: Int, val requiredPhrase: String? = null) {
    override fun toString() = "FrictionConfig(waitSeconds=$waitSeconds, phraseRequired=${requiredPhrase != null})"
}
data class PasswordConfig(
    val codeHash: String?,
    val hashAlgorithm: String?,
    val salt: String?,
    val recoveryWaitMinutes: Int = 5,
) {
    override fun toString() = "PasswordConfig(recoveryWaitMinutes=$recoveryWaitMinutes, credential=<redacted>)"
}
data class StrictConfig(val uninstallProtectionConsent: Boolean = false, val blockSystemSettings: Boolean = false)
data class ProtectionConfig(
    val level: ProtectionLevel,
    val friction: FrictionConfig? = null,
    val password: PasswordConfig? = null,
    val strict: StrictConfig? = null,
    // Compatibility with shared records only. No Android mechanism is attached.
    val windowsAccountSwitchRestriction: Boolean = false,
)

data class ProtectionDecision(
    val kind: DecisionKind,
    val check: RequiredCheck = RequiredCheck.None,
    val reason: DenialReason = DenialReason.None,
)

object ProtectionPolicy {
    private val allow = ProtectionDecision(DecisionKind.Allowed)
    private fun requireCheck(check: RequiredCheck) = ProtectionDecision(DecisionKind.CheckRequired, check)
    private fun deny(reason: DenialReason) = ProtectionDecision(DecisionKind.Denied, reason = reason)

    fun decide(level: ProtectionLevel, action: ProtectionAction): ProtectionDecision = when (action) {
        ProtectionAction.EndSession, ProtectionAction.PauseSession, ProtectionAction.ShortenSession -> earlyExit(level)
        ProtectionAction.ExtendSession -> if (level == ProtectionLevel.Normal) allow else requireCheck(RequiredCheck.Confirmation)
        ProtectionAction.ControlledServiceStop ->
            if (level == ProtectionLevel.Strict) deny(DenialReason.StrictBlocksServiceStop) else earlyExit(level)
        ProtectionAction.EditActiveProfile -> deny(DenialReason.ActiveProfileReadOnly)
    }

    fun decideStart(level: ProtectionLevel, hasFiniteDeadline: Boolean): ProtectionDecision =
        if (level == ProtectionLevel.Strict && !hasFiniteDeadline) deny(DenialReason.StrictRequiresFiniteDeadline) else allow

    fun decideServiceStop(levels: Collection<ProtectionLevel>): List<ProtectionDecision> =
        if (ProtectionLevel.Strict in levels) listOf(deny(DenialReason.StrictBlocksServiceStop))
        else levels.distinct().sorted().filter { it != ProtectionLevel.Normal }.map(::earlyExit).ifEmpty { listOf(allow) }

    private fun earlyExit(level: ProtectionLevel) = when (level) {
        ProtectionLevel.Normal -> allow
        ProtectionLevel.Friction -> requireCheck(RequiredCheck.FrictionChallenge)
        ProtectionLevel.Password -> requireCheck(RequiredCheck.PasswordOrRecovery)
        ProtectionLevel.Strict -> deny(DenialReason.StrictNoEarlyExit)
    }

    fun validate(config: ProtectionConfig): List<ProtectionIssue> = buildList {
        when (config.level) {
            ProtectionLevel.Normal -> Unit
            ProtectionLevel.Friction -> if (config.friction == null) add(ProtectionIssue.FrictionMissing)
            ProtectionLevel.Password -> if (config.password == null) add(ProtectionIssue.PasswordMissing)
            ProtectionLevel.Strict -> if (config.strict == null) add(ProtectionIssue.StrictMissing)
        }
        config.friction?.let { addAll(validateFriction(it)) }
        if (config.password?.recoveryWaitMinutes?.let { it !in 1..30 } == true) {
            add(ProtectionIssue.RecoveryWaitOutOfRange)
        }
    }

    fun validateFriction(config: FrictionConfig): List<ProtectionIssue> = buildList {
        val trimmed = config.requiredPhrase?.trim(::sharedWhitespace).orEmpty()
        if (config.waitSeconds != 0 && config.waitSeconds !in 5..1800) add(ProtectionIssue.FrictionWaitOutOfRange)
        if (config.requiredPhrase != null && (trimmed.isEmpty() || trimmed.codePointCount(0, trimmed.length) > 200)) {
            add(ProtectionIssue.FrictionPhraseInvalid)
        } else if (config.waitSeconds == 0 && trimmed.isEmpty()) {
            add(ProtectionIssue.FrictionNoTask)
        }
    }

    /** Informational only. It never authorizes a mutation to a running profile. */
    fun compare(before: ProtectionConfig, after: ProtectionConfig): ProtectionChange {
        var weaker = false
        var stronger = false
        fun compareNumber(a: Int, b: Int) {
            weaker = weaker || b < a
            stronger = stronger || b > a
        }
        fun compareFlag(a: Boolean, b: Boolean) = compareNumber(if (a) 1 else 0, if (b) 1 else 0)
        if (before.level != after.level) compareNumber(before.level.ordinal, after.level.ordinal)
        else when (before.level) {
            ProtectionLevel.Normal -> Unit
            ProtectionLevel.Friction -> {
                val a = before.friction
                val b = after.friction
                compareNumber(a?.waitSeconds ?: 0, b?.waitSeconds ?: 0)
                compareFlag(a?.requiredPhrase?.any { !sharedWhitespace(it) } == true,
                    b?.requiredPhrase?.any { !sharedWhitespace(it) } == true)
            }
            ProtectionLevel.Password ->
                compareNumber(before.password?.recoveryWaitMinutes ?: 5, after.password?.recoveryWaitMinutes ?: 5)
            ProtectionLevel.Strict -> {
                compareFlag(before.strict?.uninstallProtectionConsent == true, after.strict?.uninstallProtectionConsent == true)
                compareFlag(before.strict?.blockSystemSettings == true, after.strict?.blockSystemSettings == true)
            }
        }
        compareFlag(before.windowsAccountSwitchRestriction, after.windowsAccountSwitchRestriction)
        return when {
            weaker && stronger -> ProtectionChange.Mixed
            weaker -> ProtectionChange.Weakened
            stronger -> ProtectionChange.Strengthened
            else -> ProtectionChange.Unchanged
        }
    }
}

/** .NET's Char.IsWhiteSpace (not JVM trim's control characters). */
internal fun sharedWhitespace(c: Char): Boolean =
    c in '\u0009'..'\u000D' || c == '\u0085' || Character.isSpaceChar(c)
