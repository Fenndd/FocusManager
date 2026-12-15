package com.focusmanager.android.apps

/** Why a package is a non-removable Protected System Component (AND-003, APP-005, L6). */
enum class ProtectedReason {
    FOCUSMANAGER,
    LAUNCHER,
    SYSTEM_UI,
    DIALER,
    EMERGENCY_DIALER,
    KEYBOARD,
}

/** One Protected System Component package with every reason it is protected. */
data class ProtectedComponent(
    val packageName: String,
    val reasons: Set<ProtectedReason>,
)

/** Ordinary Default Exception functions chosen by the owner delegation (APP-007, L6). */
enum class DefaultFunction(val storageKey: String) {
    CONTACTS("contacts"),
    MESSAGES("messages"),
    CLOCK("clock"),
    CALCULATOR("calculator"),
}

/** The one package resolved for a Default Exception [function] on this device. */
data class ResolvedDefault(
    val function: DefaultFunction,
    val packageName: String,
)

/** A resolved default merged with its user state (an absent state means enabled). */
data class DefaultException(
    val function: DefaultFunction,
    val packageName: String,
    val isRemoved: Boolean,
) {
    val isEnabled: Boolean get() = !isRemoved
}

/** Result of resolving both exception groups on the current device. */
data class ExceptionResolution(
    val protectedComponents: List<ProtectedComponent>,
    val defaults: List<ResolvedDefault>,
)

/**
 * Public package-resolution queries used by [SystemComponentResolver] (AND-003 technical mapping).
 * Every function returns package names only; implementations never launch or dial anything.
 */
interface SystemPackageQueries {
    val sdkInt: Int
    val ownPackage: String

    /** Resolved default `MAIN`/`HOME` activity package, or `null` when none or only a chooser. */
    fun defaultHomePackage(): String?

    /** Every `MAIN`/`HOME` candidate; used only when no default launcher is set. */
    fun homeCandidatePackages(): List<String>

    /** `TelecomManager.getDefaultDialerPackage()` (API 23+). */
    fun defaultDialerPackage(): String?

    /** `TelecomManager.getSystemDialerPackage()`; only called on API 29+. */
    fun systemDialerPackage(): String?

    /** System or preloaded handlers of the emergency dialer intents, resolved without dialing. */
    fun emergencyDialerPackages(): List<String>

    /** Packages of the enabled input methods. */
    fun enabledKeyboardPackages(): List<String>

    fun defaultContactsPackage(): String?

    /** `Telephony.Sms.getDefaultSmsPackage()`, before confirmation by [hasSmsDeliverReceiver]. */
    fun defaultSmsPackage(): String?

    /** `true` when [packageName] declares an `SMS_DELIVER` receiver. */
    fun hasSmsDeliverReceiver(packageName: String): Boolean

    fun defaultClockPackage(): String?

    fun defaultCalculatorPackage(): String?

    /** `true` when [packageName] handles Settings, Play Store `market://` links or package installs (K2). */
    fun isSettingsStoreOrInstaller(packageName: String): Boolean
}

/**
 * Resolves Protected System Components and ordinary Default Exceptions (AND-003, APP-005, APP-007,
 * L6). It uses no hardcoded utility packages, installs nothing and never adds Settings, the Play
 * Store or a package installer (K2). `com.android.systemui` is the one fixed platform package named
 * by the specification.
 */
class SystemComponentResolver(
    private val queries: SystemPackageQueries,
) {
    fun resolve(): ExceptionResolution {
        val protectedComponents = resolveProtected()
        return ExceptionResolution(
            protectedComponents = protectedComponents,
            defaults = resolveDefaults(protectedComponents.map { it.packageName }.toSet()),
        )
    }

    fun resolveProtected(): List<ProtectedComponent> {
        val reasons = linkedMapOf<String, MutableSet<ProtectedReason>>()
        fun add(packageName: String?, reason: ProtectedReason, applyK2Guard: Boolean = false) {
            val name = packageName?.takeIf { it.isNotBlank() } ?: return
            if (applyK2Guard && guarded { queries.isSettingsStoreOrInstaller(name) } == true) return
            reasons.getOrPut(name) { linkedSetOf() }.add(reason)
        }

        add(queries.ownPackage, ProtectedReason.FOCUSMANAGER)

        val home = guarded { queries.defaultHomePackage() }
        if (home != null) {
            add(home, ProtectedReason.LAUNCHER)
        } else {
            guarded { queries.homeCandidatePackages() }.orEmpty()
                .forEach { add(it, ProtectedReason.LAUNCHER, applyK2Guard = true) }
        }

        add(SYSTEM_UI_PACKAGE, ProtectedReason.SYSTEM_UI)
        add(guarded { queries.defaultDialerPackage() }, ProtectedReason.DIALER)
        if (queries.sdkInt >= SYSTEM_DIALER_MIN_SDK) {
            add(guarded { queries.systemDialerPackage() }, ProtectedReason.DIALER)
        }
        guarded { queries.emergencyDialerPackages() }.orEmpty()
            .forEach { add(it, ProtectedReason.EMERGENCY_DIALER, applyK2Guard = true) }
        guarded { queries.enabledKeyboardPackages() }.orEmpty()
            .forEach { add(it, ProtectedReason.KEYBOARD) }

        return reasons.map { (name, why) -> ProtectedComponent(name, why) }
    }

    fun resolveDefaults(protectedPackages: Set<String>): List<ResolvedDefault> {
        val resolved = mutableListOf<ResolvedDefault>()
        for (function in DefaultFunction.entries) {
            val candidate = when (function) {
                DefaultFunction.CONTACTS -> guarded { queries.defaultContactsPackage() }
                DefaultFunction.MESSAGES -> guarded {
                    queries.defaultSmsPackage()?.takeIf { queries.hasSmsDeliverReceiver(it) }
                }
                DefaultFunction.CLOCK -> guarded { queries.defaultClockPackage() }
                DefaultFunction.CALCULATOR -> guarded { queries.defaultCalculatorPackage() }
            }?.takeIf { it.isNotBlank() } ?: continue
            if (guarded { queries.isSettingsStoreOrInstaller(candidate) } == true) continue
            // Contacts integrated into a protected package (for example Phone) is not repeated.
            if (function == DefaultFunction.CONTACTS && candidate in protectedPackages) continue
            resolved += ResolvedDefault(function, candidate)
        }
        return resolved
    }

    /** One failing platform query must not hide the other components. */
    private inline fun <T> guarded(block: () -> T): T? =
        try {
            block()
        } catch (_: RuntimeException) {
            null
        }

    companion object {
        const val SYSTEM_UI_PACKAGE: String = "com.android.systemui"
        const val SYSTEM_DIALER_MIN_SDK: Int = 29
    }
}
