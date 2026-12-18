package com.focusmanager.android.permissions

import android.Manifest
import android.app.AppOpsManager
import android.app.NotificationManager
import android.content.pm.PackageManager
import android.os.Build
import android.os.PowerManager
import android.os.Process
import android.provider.Settings
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.service.FocusSessionService
import java.util.concurrent.CancellationException

/** Own-app read boundary; no permission names, UID, package or channel come from a caller. */
internal interface OwnPermissionReads {
    fun usageAccessMode(): Int?
    fun overlayAllowed(): Boolean?
    fun postNotificationsGrant(): Int?
    fun legacyAppNotificationsEnabled(): Boolean?
    fun sessionChannelImportance(): Int?
    fun batteryOptimizationExempt(): Boolean?
}

/** One best-effort observation, not an atomic snapshot, collector or proof of enforcement. */
internal class AndroidPermissionSnapshot(private val api: Int, private val reads: OwnPermissionReads) {
    fun capture(): PermissionObservations {
        require(api >= Build.VERSION_CODES.O) { "Android API 26 or higher is required" }

        val detection = captureDetectionGrants()
        return PermissionObservations(
            api = api,
            usageAccess = detection.usageAccess,
            overlayAllowed = detection.overlayAllowed,
            notificationPermission = if (api < Build.VERSION_CODES.TIRAMISU) null else {
                when (readFact { reads.postNotificationsGrant() }) {
                    PackageManager.PERMISSION_GRANTED -> true
                    PackageManager.PERMISSION_DENIED -> false
                    else -> null
                }
            },
            // At 33+ this platform method aliases the permission, not a second app-wide reason.
            notificationsEnabled = if (api < Build.VERSION_CODES.TIRAMISU) {
                readFact { reads.legacyAppNotificationsEnabled() }
            } else null,
            sessionNotificationChannelEnabled = when (readFact { reads.sessionChannelImportance() }) {
                NotificationManager.IMPORTANCE_NONE -> false
                NotificationManager.IMPORTANCE_MIN, NotificationManager.IMPORTANCE_LOW,
                NotificationManager.IMPORTANCE_DEFAULT, NotificationManager.IMPORTANCE_HIGH,
                NotificationManager.IMPORTANCE_MAX -> true
                else -> null
            },
            batteryOptimizationExempt = captureBatteryExemption(),
            // Optional Accessibility has no evidence in this read boundary. Both fields stay unknown.
        )
    }

    /** Own app only; observing these grants is not a request or proof that app detection works. */
    fun captureDetectionGrants(): AppDetectionGrants = AppDetectionGrants(
        api = api,
        usageAccess = when (readFact { reads.usageAccessMode() }) {
            AppOpsManager.MODE_ALLOWED -> true
            AppOpsManager.MODE_IGNORED -> false
            // Default, foreground-only, errors and unrecognized modes do not establish the grant.
            else -> null
        },
        overlayAllowed = if (api >= Build.VERSION_CODES.Q) readFact { reads.overlayAllowed() } else null,
    )

    /** Read this advisory alone without touching other permission or Settings sources. */
    fun captureBatteryExemption(): Boolean? = readFact { reads.batteryOptimizationExempt() }

    companion object {
        /** The host chooses the exact own-app observation needed for its screen. */
        fun forApplication(application: FocusManagerApplication): AndroidPermissionSnapshot =
            AndroidPermissionSnapshot(Build.VERSION.SDK_INT, PlatformOwnPermissionReads(application))
    }
}

private class PlatformOwnPermissionReads(application: FocusManagerApplication) : OwnPermissionReads {
    private val app = readFact {
        application.takeIf { it.applicationContext === it && it.applicationInfo.uid == Process.myUid() }
    }

    @Suppress("DEPRECATION")
    override fun usageAccessMode(): Int? {
        val ctx = app ?: return null
        val ops = ctx.getSystemService(AppOpsManager::class.java) ?: return null
        val op = AppOpsManager.OPSTR_GET_USAGE_STATS
        val uid = Process.myUid()
        return when {
            Build.VERSION.SDK_INT >= Build.VERSION_CODES.BAKLAVA ->
                ops.checkOpRawNoThrow(op, uid, ctx.packageName, null)
            Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q -> ops.unsafeCheckOpRawNoThrow(op, uid, ctx.packageName)
            else -> ops.checkOpNoThrow(op, uid, ctx.packageName)
        }
    }

    override fun overlayAllowed(): Boolean? = app?.let(Settings::canDrawOverlays)

    override fun postNotificationsGrant(): Int? =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            app?.checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)
        } else null

    override fun legacyAppNotificationsEnabled(): Boolean? =
        app?.getSystemService(NotificationManager::class.java)?.areNotificationsEnabled()

    override fun sessionChannelImportance(): Int? =
        app?.getSystemService(NotificationManager::class.java)
            ?.getNotificationChannel(FocusSessionService.CHANNEL_ID)?.importance

    override fun batteryOptimizationExempt(): Boolean? =
        app?.let { it.getSystemService(PowerManager::class.java)?.isIgnoringBatteryOptimizations(it.packageName) }
}

/** Combine only app-purpose consent with the already observed app-service connection. */
internal fun PermissionObservations.withOwnAppAccessibility(
    connected: Boolean,
    readAppDetectionConsent: () -> Boolean,
): PermissionObservations = copy(
    appAccessibilityConsent = readFact(readAppDetectionConsent),
    appAccessibilityConnected = connected,
)

/** A connection transition invalidates prior consent evidence until it is sampled again. */
internal fun PermissionObservations.forCurrentAppAccessibilityConnection(connected: Boolean): PermissionObservations =
    if (appAccessibilityConnected == connected) this
    else copy(appAccessibilityConsent = null, appAccessibilityConnected = null)

private inline fun <T> readFact(read: () -> T?): T? = try {
    read()
} catch (cancelled: CancellationException) {
    throw cancelled
} catch (_: RuntimeException) {
    // An unavailable or throwing platform source is not proof of denial.
    null
}
