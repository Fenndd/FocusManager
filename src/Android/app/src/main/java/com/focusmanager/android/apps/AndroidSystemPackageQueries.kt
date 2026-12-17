package com.focusmanager.android.apps

import android.content.Context
import android.content.Intent
import android.content.pm.ApplicationInfo
import android.content.pm.PackageManager
import android.content.pm.ResolveInfo
import android.net.Uri
import android.os.Build
import android.provider.AlarmClock
import android.provider.Settings
import android.provider.Telephony
import android.telecom.TelecomManager
import android.view.inputmethod.InputMethodManager

/**
 * [SystemPackageQueries] backed by public `PackageManager`, `TelecomManager`, `Telephony` and
 * `InputMethodManager` APIs. Visibility comes from the narrow manifest `<queries>` declarations
 * (ADR-0010); `RoleManager` is not used because it cannot report another application's role holder.
 */
class AndroidSystemPackageQueries(
    context: Context,
) : SystemPackageQueries {
    private val appContext: Context = context.applicationContext
    private val packageManager: PackageManager = appContext.packageManager

    override val sdkInt: Int = Build.VERSION.SDK_INT
    override val ownPackage: String = appContext.packageName

    // Feature metadata is independent of nullable Telecom binder responses. FEATURE_TELECOM
    // replaced FEATURE_CONNECTION_SERVICE in API 33; retain the legacy positive signal too.
    @Suppress("DEPRECATION")
    override fun callingSupport(): CallingSupport {
        val advertised = packageManager.hasSystemFeature(PackageManager.FEATURE_TELEPHONY) ||
            packageManager.hasSystemFeature(PackageManager.FEATURE_CONNECTION_SERVICE) ||
            (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU && (
                packageManager.hasSystemFeature(PackageManager.FEATURE_TELECOM) ||
                    packageManager.hasSystemFeature(PackageManager.FEATURE_TELEPHONY_CALLING)
                ))
        return if (advertised) CallingSupport.ADVERTISED else CallingSupport.NOT_ADVERTISED
    }

    override fun defaultHomePackage(): String? =
        resolveDefaultActivity(homeIntent(), PackageManager.MATCH_DEFAULT_ONLY)

    override fun homeCandidatePackages(): List<String> =
        queryActivities(homeIntent(), 0).mapNotNull { it.activityInfo?.packageName }.distinct()

    override fun defaultDialerPackage(): String? =
        telecom()?.defaultDialerPackage

    override fun systemDialerPackage(): String? =
        if (Build.VERSION.SDK_INT >= 29) telecom()?.systemDialerPackage else null

    override fun emergencyDialerPackages(): List<String> =
        EMERGENCY_DIALER_ACTIONS
            .flatMap { action -> queryActivities(Intent(action), 0) }
            .mapNotNull { it.activityInfo?.applicationInfo }
            .filter(::isSystemOrPreloaded)
            .map { it.packageName }
            .distinct()

    override fun enabledKeyboardPackages(): List<String> =
        appContext.getSystemService(InputMethodManager::class.java)
            ?.enabledInputMethodList
            .orEmpty()
            .map { it.packageName }
            .distinct()

    override fun defaultContactsPackage(): String? =
        resolveDefaultActivity(
            Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_CONTACTS),
            0,
        )

    override fun defaultSmsPackage(): String? =
        Telephony.Sms.getDefaultSmsPackage(appContext)

    override fun hasSmsDeliverReceiver(packageName: String): Boolean =
        queryReceivers(Intent(Telephony.Sms.Intents.SMS_DELIVER_ACTION).setPackage(packageName)).isNotEmpty()

    override fun defaultClockPackage(): String? =
        resolveDefaultActivity(Intent(AlarmClock.ACTION_SHOW_ALARMS), 0)

    override fun defaultCalculatorPackage(): String? =
        resolveDefaultActivity(
            Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_APP_CALCULATOR),
            0,
        )

    override fun isSettingsStoreOrInstaller(packageName: String): Boolean =
        K2_INTENTS.any { build ->
            queryActivities(build(), 0).any { it.activityInfo?.packageName == packageName }
        }

    private fun telecom(): TelecomManager? = appContext.getSystemService(TelecomManager::class.java)

    private fun homeIntent(): Intent =
        Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME)

    /**
     * Returns the package of the activity that would open [intent], or `null` when nothing handles it
     * or only the system chooser would (no chooser candidate is guessed).
     */
    private fun resolveDefaultActivity(intent: Intent, flags: Int): String? {
        val activity = resolveActivity(intent, flags)?.activityInfo ?: return null
        return if (isChooser(activity.packageName, activity.name)) null else activity.packageName
    }

    private fun isSystemOrPreloaded(info: ApplicationInfo): Boolean =
        info.flags and (ApplicationInfo.FLAG_SYSTEM or ApplicationInfo.FLAG_UPDATED_SYSTEM_APP) != 0

    private fun resolveActivity(intent: Intent, flags: Int): ResolveInfo? =
        if (Build.VERSION.SDK_INT >= 33) {
            packageManager.resolveActivity(intent, PackageManager.ResolveInfoFlags.of(flags.toLong()))
        } else {
            @Suppress("DEPRECATION")
            packageManager.resolveActivity(intent, flags)
        }

    private fun queryActivities(intent: Intent, flags: Int): List<ResolveInfo> =
        if (Build.VERSION.SDK_INT >= 33) {
            packageManager.queryIntentActivities(intent, PackageManager.ResolveInfoFlags.of(flags.toLong()))
        } else {
            @Suppress("DEPRECATION")
            packageManager.queryIntentActivities(intent, flags)
        }

    private fun queryReceivers(intent: Intent): List<ResolveInfo> =
        if (Build.VERSION.SDK_INT >= 33) {
            packageManager.queryBroadcastReceivers(intent, PackageManager.ResolveInfoFlags.of(0L))
        } else {
            @Suppress("DEPRECATION")
            packageManager.queryBroadcastReceivers(intent, 0)
        }

    companion object {
        private val EMERGENCY_DIALER_ACTIONS = listOf(
            "android.intent.action.DIAL_EMERGENCY",
            "com.android.phone.EmergencyDialer.DIAL",
        )

        /** Intents whose handlers must never be added automatically (K2, L6). */
        private val K2_INTENTS: List<() -> Intent> = listOf(
            { Intent(Settings.ACTION_SETTINGS) },
            { Intent(Intent.ACTION_VIEW, Uri.parse("market://details?id=com.example.k2probe")) },
            {
                Intent(Intent.ACTION_INSTALL_PACKAGE).setDataAndType(
                    Uri.parse("content://com.example.k2probe/probe.apk"),
                    "application/vnd.android.package-archive",
                )
            },
        )

        /** `true` for the system chooser (`ResolverActivity`/`ChooserActivity`), which owns no function. */
        fun isChooser(packageName: String, activityName: String): Boolean =
            packageName == "android" ||
                activityName.endsWith("ResolverActivity") ||
                activityName.endsWith("ChooserActivity")
    }
}
