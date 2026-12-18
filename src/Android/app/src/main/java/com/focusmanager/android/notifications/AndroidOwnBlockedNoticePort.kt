package com.focusmanager.android.notifications

import android.Manifest
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.content.ContextCompat
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.R
import java.util.concurrent.CancellationException

internal enum class OwnBlockedNoticeChannelState { ABSENT, ENABLED, DISABLED, UNKNOWN }

/** Own app and own channel only; this boundary has no notification reader or Settings route. */
internal interface OwnBlockedNoticePlatform {
    fun postNotificationsGranted(): Boolean?
    fun appNotificationsEnabled(): Boolean?
    fun channelState(): OwnBlockedNoticeChannelState
    fun createChannel()
    fun submitNotice(text: BlockedNoticeText): OwnNoticePortReceipt
}

/** Android implementation of the own-notice sink. An active producer must supply confirmed evidence. */
internal class AndroidOwnBlockedNoticePort(
    private val api: Int,
    private val platform: OwnBlockedNoticePlatform,
) : OwnBlockedNoticePort {
    /** Side-effect-free readiness check; offer independently rechecks before writing. */
    @Synchronized
    fun observeRoute(): OwnNoticeRouteObservation = try {
        when {
            api < Build.VERSION_CODES.O -> OwnNoticeRouteObservation.UNSUPPORTED
            appGate() != null -> OwnNoticeRouteObservation.UNAVAILABLE
            else -> when (platform.channelState()) {
                OwnBlockedNoticeChannelState.ABSENT,
                OwnBlockedNoticeChannelState.ENABLED -> OwnNoticeRouteObservation.READY
                OwnBlockedNoticeChannelState.DISABLED,
                OwnBlockedNoticeChannelState.UNKNOWN -> OwnNoticeRouteObservation.UNAVAILABLE
            }
        }
    } catch (cancelled: CancellationException) {
        throw cancelled
    } catch (_: RuntimeException) {
        OwnNoticeRouteObservation.UNAVAILABLE
    }

    @Synchronized
    override fun offer(text: BlockedNoticeText): OwnNoticePortReceipt {
        try {
            if (api < Build.VERSION_CODES.O) return OwnNoticePortReceipt.UNAVAILABLE
            appGate()?.let { return it }
            var channel = platform.channelState()
            if (channel == OwnBlockedNoticeChannelState.ABSENT) {
                platform.createChannel()
                appGate()?.let { return it }
                channel = platform.channelState()
            }
            when (channel) {
                OwnBlockedNoticeChannelState.ENABLED -> Unit
                OwnBlockedNoticeChannelState.DISABLED -> return OwnNoticePortReceipt.REJECTED
                OwnBlockedNoticeChannelState.UNKNOWN,
                OwnBlockedNoticeChannelState.ABSENT -> return OwnNoticePortReceipt.UNAVAILABLE
            }
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            // No submission was attempted; an unreadable route is unavailable, not a denial.
            return OwnNoticePortReceipt.UNAVAILABLE
        }

        return try {
            platform.submitNotice(text)
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: SecurityException) {
            OwnNoticePortReceipt.REJECTED
        } catch (_: RuntimeException) {
            // A publication call can throw after crossing the boundary. Never retry.
            OwnNoticePortReceipt.OUTCOME_UNKNOWN
        }
    }

    private fun appGate(): OwnNoticePortReceipt? {
        if (api >= Build.VERSION_CODES.TIRAMISU) {
            allowance(platform.postNotificationsGranted())?.let { return it }
        }
        return allowance(platform.appNotificationsEnabled())
    }

    private fun allowance(observation: Boolean?): OwnNoticePortReceipt? = when (observation) {
        true -> null
        false -> OwnNoticePortReceipt.REJECTED
        null -> OwnNoticePortReceipt.UNAVAILABLE
    }

    companion object {
        fun forApplication(application: FocusManagerApplication): AndroidOwnBlockedNoticePort =
            AndroidOwnBlockedNoticePort(Build.VERSION.SDK_INT, SystemOwnBlockedNoticePlatform(application))
    }
}

private class SystemOwnBlockedNoticePlatform(
    private val application: FocusManagerApplication,
) : OwnBlockedNoticePlatform {
    private val manager: NotificationManager?
        get() = application.getSystemService(NotificationManager::class.java)

    override fun postNotificationsGranted(): Boolean =
        ContextCompat.checkSelfPermission(application, Manifest.permission.POST_NOTIFICATIONS) ==
            PackageManager.PERMISSION_GRANTED

    override fun appNotificationsEnabled(): Boolean? = manager?.areNotificationsEnabled()

    override fun channelState(): OwnBlockedNoticeChannelState {
        val ownManager = manager ?: return OwnBlockedNoticeChannelState.UNKNOWN
        val channel = ownManager.getNotificationChannel(OwnBlockedNoticeAndroidContent.CHANNEL_ID)
            ?: return OwnBlockedNoticeChannelState.ABSENT
        return when (channel.importance) {
            NotificationManager.IMPORTANCE_NONE -> OwnBlockedNoticeChannelState.DISABLED
            NotificationManager.IMPORTANCE_MIN, NotificationManager.IMPORTANCE_LOW,
            NotificationManager.IMPORTANCE_DEFAULT, NotificationManager.IMPORTANCE_HIGH,
            NotificationManager.IMPORTANCE_MAX -> OwnBlockedNoticeChannelState.ENABLED
            else -> OwnBlockedNoticeChannelState.UNKNOWN
        }
    }

    override fun createChannel() {
        manager?.createNotificationChannel(OwnBlockedNoticeAndroidContent.channel(application))
    }

    override fun submitNotice(text: BlockedNoticeText): OwnNoticePortReceipt {
        val ownManager = manager ?: return OwnNoticePortReceipt.UNAVAILABLE
        val notice = OwnBlockedNoticeAndroidContent.notification(application, text)
        // Reconfirm the existing grant directly before the binder call; never prompt for it.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(application, Manifest.permission.POST_NOTIFICATIONS) !=
            PackageManager.PERMISSION_GRANTED
        ) {
            return OwnNoticePortReceipt.REJECTED
        }
        // Keep only the latest category/reason. This reserved pair cannot replace the untagged service notice.
        ownManager.notify(LATEST_BLOCKED_NOTICE_TAG, BLOCKED_NOTICE_ID, notice)
        return OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION
    }

    private companion object {
        const val LATEST_BLOCKED_NOTICE_TAG = "focus_blocking_notice:latest"
        const val BLOCKED_NOTICE_ID = 1
    }
}

/** Constructs inert, local-only notices from predefined category/reason text. No action targets. */
internal object OwnBlockedNoticeAndroidContent {
    const val CHANNEL_ID = "focus_blocking_notices"

    fun channel(context: Context): NotificationChannel = NotificationChannel(
        CHANNEL_ID,
        context.getString(R.string.blocked_notice_channel_name),
        NotificationManager.IMPORTANCE_LOW,
    ).apply {
        description = context.getString(R.string.blocked_notice_channel_description)
        setShowBadge(false)
    }

    fun notification(context: Context, text: BlockedNoticeText): Notification =
        NotificationCompat.Builder(context, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_stat_focus)
            .setContentTitle(context.getString(text.title))
            .setContentText(context.getString(text.explanation))
            .setCategory(NotificationCompat.CATEGORY_STATUS)
            .setLocalOnly(true)
            .setVisibility(NotificationCompat.VISIBILITY_SECRET)
            .build()
}
