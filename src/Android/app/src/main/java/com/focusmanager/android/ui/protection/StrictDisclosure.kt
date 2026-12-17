package com.focusmanager.android.ui.protection

import com.focusmanager.android.R
import com.focusmanager.android.protection.domain.ProtectionLevel

/** The only two evidence states justified today. Neither authorizes a session or an OS action. */
internal enum class StrictEvidence { UNSUPPORTED, UNVERIFIED }

/** T030 / ADR-0014 §6 describes policy limits, not successful on-device enforcement. */
internal enum class StrictPath(val evidence: StrictEvidence, val warningRes: Int) {
    IN_APP_EXIT(StrictEvidence.UNVERIFIED, R.string.protection_strict_exit),
    ELAPSED_TIMER(StrictEvidence.UNVERIFIED, R.string.protection_strict_timer),
    PREVENT_REMOVAL(StrictEvidence.UNSUPPORTED, R.string.protection_strict_removal),
    PREVENT_DISABLING(StrictEvidence.UNSUPPORTED, R.string.protection_strict_disabling),
    CONTROL_SYSTEM_SETTINGS(StrictEvidence.UNSUPPORTED, R.string.protection_strict_settings),
}

/**
 * A7 / PROT-009: present the full limits before initial strict setup and after a material change.
 * The caller supplies the occasion; this is not an acknowledgement, permission or capability probe.
 * Only the level crosses this boundary. Stored consent flags cannot upgrade evidence.
 */
internal enum class StrictDisclosure(val titleRes: Int) {
    INITIAL_SETUP(R.string.protection_strict_setup_title),
    MATERIAL_CHANGE(R.string.protection_strict_change_title);

    val paths: List<StrictPath> get() = StrictPath.entries
    val advancedProtectionNoticeRes: Int get() = R.string.protection_strict_advanced_protection

    fun forLevel(level: ProtectionLevel): StrictDisclosure? = takeIf { level == ProtectionLevel.Strict }
}
