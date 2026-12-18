package com.focusmanager.android.permissions

import android.Manifest
import android.annotation.SuppressLint
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import android.security.advancedprotection.AdvancedProtectionManager
import androidx.annotation.RequiresApi
import java.util.concurrent.CancellationException

/** Device protection status only; it is not evidence that an Accessibility service can run. */
internal enum class AdvancedProtectionStatus { NOT_APPLICABLE, UNKNOWN, ENABLED, DISABLED }

/** A single read for an explicit Permission Status action; never called by background diagnostics. */
internal class AndroidAdvancedProtectionStatus(
    private val api: Int,
    private val hasQueryPermission: () -> Boolean,
    private val queryEnabled: () -> Boolean?,
) {
    val isApplicable: Boolean get() = api >= ANDROID_17_API

    fun read(): AdvancedProtectionStatus {
        if (!isApplicable) return AdvancedProtectionStatus.NOT_APPLICABLE

        return try {
            if (!hasQueryPermission()) return AdvancedProtectionStatus.UNKNOWN
            when (queryEnabled()) {
                true -> AdvancedProtectionStatus.ENABLED
                false -> AdvancedProtectionStatus.DISABLED
                null -> AdvancedProtectionStatus.UNKNOWN
            }
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            // A denied, unavailable or failing system service does not establish that it is off.
            AdvancedProtectionStatus.UNKNOWN
        }
    }

    companion object {
        // T115 scopes the check to Android 17+. The public manager itself was added in API 36.
        private const val ANDROID_17_API = 37

        fun forApplication(context: Context): AndroidAdvancedProtectionStatus {
            val app = context.applicationContext
            return AndroidAdvancedProtectionStatus(
                api = Build.VERSION.SDK_INT,
                hasQueryPermission = {
                    app?.checkSelfPermission(Manifest.permission.QUERY_ADVANCED_PROTECTION_MODE) ==
                        PackageManager.PERMISSION_GRANTED
                },
                queryEnabled = {
                    if (Build.VERSION.SDK_INT >= ANDROID_17_API) app?.let(Api36::queryEnabled)
                    else null
                },
            )
        }
    }
}

@RequiresApi(Build.VERSION_CODES.BAKLAVA)
private object Api36 {
    // The adapter verifies its own manifest grant immediately before the query; binder can still deny it.
    @SuppressLint("MissingPermission")
    fun queryEnabled(context: Context): Boolean? =
        context.getSystemService(AdvancedProtectionManager::class.java)?.isAdvancedProtectionEnabled()
}
