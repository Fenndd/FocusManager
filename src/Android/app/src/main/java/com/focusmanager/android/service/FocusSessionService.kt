package com.focusmanager.android.service

import android.app.KeyguardManager
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import android.os.PowerManager
import android.os.SystemClock
import androidx.core.app.NotificationCompat
import androidx.core.app.ServiceCompat
import androidx.core.content.ContextCompat
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.MainActivity
import com.focusmanager.android.R
import com.focusmanager.android.apps.AndroidSystemPackageQueries
import com.focusmanager.android.apps.SystemComponentResolver
import com.focusmanager.android.enforcement.AppRuleEvaluator
import com.focusmanager.android.enforcement.BlockedAttemptRecorder
import com.focusmanager.android.enforcement.DenialDelivery
import com.focusmanager.android.enforcement.DenialTicket
import com.focusmanager.android.enforcement.Detection
import com.focusmanager.android.enforcement.SessionLifecycleListener
import com.focusmanager.android.ui.blocking.BlockingActivity
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.util.UUID

internal val Detection.message: Int
    get() = when (this) {
        Detection.EMPTY -> R.string.detection_empty
        Detection.MISSING_USAGE -> R.string.detection_need_usage
        Detection.MISSING_OVERLAY -> R.string.detection_need_overlay
        Detection.USAGE -> R.string.detection_usage
        Detection.ACCESSIBILITY -> R.string.detection_accessibility
        Detection.ACCESSIBILITY_SWITCHES_ONLY -> R.string.detection_switches_only
        Detection.AWAITING_DISPLAY -> R.string.detection_awaiting_display
        Detection.UNAVAILABLE -> R.string.detection_unavailable
    }

/** One active Room session, one main-thread coordinator, one sequential UsageStats reader. */
class FocusSessionService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private var monitor: Job? = null
    private var rules: AppRuleEvaluator? = null
    private val essentialResolver by lazy { SystemComponentResolver(AndroidSystemPackageQueries(this)) }
    private val delivery = DenialDelivery(SystemClock::elapsedRealtime) { UUID.randomUUID().toString() }
    private var revision = 0L
    private var sessionEpoch: Long? = null
    private var source: Detection? = null
    private var roleLookup: Job? = null
    private val app get() = application as FocusManagerApplication

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent?.action == ACTION_STOP) {
            stopSelf()
            return START_NOT_STICKY
        }
        ensureNotificationChannel()
        ServiceCompat.startForeground(this, NOTIFICATION_ID, buildNotification(), foregroundServiceType())
        if (monitor?.isActive != true) {
            monitor = scope.launch {
                app.sessionStateRepository.observeState().collectLatest { session ->
                    if (!session.isSessionActive) {
                        stopSelf()
                        return@collectLatest
                    }
                    try {
                        while (true) {
                            try {
                                enforce(session.updatedAtEpochMs)
                            } catch (e: CancellationException) {
                                throw e
                            } catch (_: RuntimeException) {
                                // A temporarily unavailable package manager or UsageStats source
                                // must not produce stale denials or silently end a session.
                                clearEnforcement()
                                show(Detection.UNAVAILABLE)
                                delay(2_000)
                            }
                        }
                    } finally {
                        clearEnforcement()
                    }
                }
            }
        }
        return START_STICKY
    }

    private suspend fun enforce(startedAt: Long) {
        val repository = app.appRuleRepository
        val snapshot = withContext(Dispatchers.IO) {
            AppRuleEvaluator(
                repository.getRules(),
                emptyList(), // Essential roles are dynamic; resolve them only before a denial.
                repository.getDefaultExceptions().defaults,
            )
        }
        // Recheck Room after the asynchronous package lookups. A stop may have raced startup.
        val current = app.sessionStateRepository.getState()
        if (!current.isSessionActive || current.updatedAtEpochMs != startedAt) {
            kotlinx.coroutines.awaitCancellation()
        }
        rules = snapshot
        sessionEpoch = startedAt
        acknowledgeDisplay = ::acknowledge
        dismissDisplay = ::dismiss
        lifecycleListener?.onEnforcementStarted(startedAt)
        if (!snapshot.hasRestrictions) {
            show(Detection.EMPTY)
            kotlinx.coroutines.awaitCancellation()
        }
        var windowRevision = 0L
        AppDetectionService.onPackage = { name ->
            if (AppDetectionService.connected != null) {
                windowRevision++
                process(name)
            }
        }
        var reader = UsageReader(this)
        while (true) {
            val currentSource = detector(true)
            val initial = currentSource != source
            if (initial) {
                resetObservation()
                source = currentSource
                reader = UsageReader(this)
                show(
                    if (currentSource == Detection.ACCESSIBILITY || currentSource == Detection.USAGE) {
                        Detection.AWAITING_DISPLAY
                    } else {
                        currentSource
                    },
                )
            }
            if (delivery.expire()) {
                activeDenial.value = null
                show(Detection.UNAVAILABLE)
            }
            if (currentSource == Detection.USAGE || (currentSource == Detection.ACCESSIBILITY && initial)) {
                // A window callback during this read is a newer observation.
                val requestedAt = windowRevision
                val name = withContext(Dispatchers.IO) { reader.read() }
                if (requestedAt == windowRevision && currentSource == detector(true)) process(name)
            }
            delay(POLL_MS)
        }
    }

    private fun process(name: String?) {
        val snapshot = rules ?: return
        // Android may publish a pause/our own window while presenting the blocking screen.
        if (delivery.request != null && (name == packageName || name == null)) return
        if (delivery.observe(name)) {
            revision++
            roleLookup?.cancel()
            roleLookup = null
            activeDenial.value = null
        }
        val reason = name?.let(snapshot::denial) ?: return
        if (roleLookup?.isActive == true || !delivery.canPrepare() || !mayPresent()) return
        val observed = revision
        val startedAt = sessionEpoch ?: return
        val detectedVia = detector(true)
        if (!detectedVia.permitsLaunch() || source != detectedVia) return
        roleLookup = scope.launch {
            val wait = delivery.waitBeforeLaunch()
            if (wait > 0) delay(wait)
            if (observed != revision || detector(true) != detectedVia || !mayPresent()) return@launch
            val packageState = withContext(Dispatchers.IO) { essentialResolver.resolveCurrentProtected() }
            val active = sessionStillActive(startedAt)
            if (observed != revision || !active || !mayPresent() || detector(true) != detectedVia
            ) return@launch
            if (packageState == null) {
                delivery.invalidate()
                show(Detection.UNAVAILABLE)
                return@launch
            }
            if (packageState.any { it.packageName == name }) {
                // Re-evaluate only on a fresh foreground observation, not every poll.
                delivery.invalidate()
                return@launch
            }
            val launcher: Context = AppDetectionService.connected ?: this@FocusSessionService
            val ticket = delivery.launch(reason) ?: return@launch
            if (activeDetection.value != Detection.UNAVAILABLE) show(Detection.AWAITING_DISPLAY)
            activeDenial.value = ticket
            try {
                launcher.startActivity(
                    Intent(launcher, BlockingActivity::class.java)
                        .putExtra(EXTRA_DENIAL_TOKEN, ticket.token)
                        .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP),
                )
            } catch (_: RuntimeException) {
                delivery.invalidate()
                activeDenial.value = null
                show(Detection.UNAVAILABLE)
            }
        }
    }

    private fun acknowledge(token: String) {
        val path = source ?: return
        if (!path.permitsLaunch() || detector(true) != path || !mayPresent()) return
        val observed = revision
        val startedAt = sessionEpoch ?: return
        scope.launch {
            val active = sessionStillActive(startedAt)
            if (observed != revision || !active ||
                activeDenial.value?.token != token || detector(true) != path || !mayPresent()
            ) return@launch
            val ticket = delivery.acknowledge(token) ?: return@launch
            show(path)
            attemptRecorder?.onBlocked(ticket.packageName, ticket.reason, System.currentTimeMillis())
        }
    }

    private suspend fun sessionStillActive(startedAt: Long): Boolean {
        val persisted = try {
            app.sessionStateRepository.getState()
        } catch (e: CancellationException) {
            throw e
        } catch (_: RuntimeException) {
            return false
        }
        return sessionEpoch == startedAt && persisted.isSessionActive && persisted.updatedAtEpochMs == startedAt
    }

    private fun dismiss(token: String) {
        if (delivery.request?.token != token) return
        revision++
        delivery.invalidate()
        activeDenial.value = null
    }

    private fun resetObservation() {
        revision++
        roleLookup?.cancel()
        roleLookup = null
        delivery.reset()
        activeDenial.value = null
    }

    private fun Detection.permitsLaunch(): Boolean =
        this == Detection.USAGE || this == Detection.ACCESSIBILITY || this == Detection.ACCESSIBILITY_SWITCHES_ONLY

    private fun mayPresent(): Boolean =
        getSystemService(PowerManager::class.java)?.isInteractive == true &&
            getSystemService(KeyguardManager::class.java)?.isKeyguardLocked != true

    private fun clearEnforcement() {
        AppDetectionService.onPackage = null
        acknowledgeDisplay = null
        dismissDisplay = null
        sessionEpoch = null
        source = null
        resetObservation()
        if (rules != null) {
            rules = null
            lifecycleListener?.onEnforcementStopped()
        }
    }

    override fun onDestroy() {
        scope.cancel()
        clearEnforcement()
        activeDetection.value = null
        stopForeground(STOP_FOREGROUND_REMOVE)
        super.onDestroy()
    }

    private fun show(value: Detection) {
        if (activeDetection.value == value) return
        activeDetection.value = value
        ServiceCompat.startForeground(this, NOTIFICATION_ID, buildNotification(), foregroundServiceType())
    }

    private fun ensureNotificationChannel() {
        val manager = getSystemService(NotificationManager::class.java) ?: return
        val channel = NotificationChannel(
            CHANNEL_ID,
            getString(R.string.notification_channel_name),
            NotificationManager.IMPORTANCE_LOW,
        ).apply {
            description = getString(R.string.notification_channel_description)
            setShowBadge(false)
        }
        manager.createNotificationChannel(channel)
    }

    private fun buildNotification(): Notification {
        val launchIntent = Intent(this, MainActivity::class.java).apply {
            flags = Intent.FLAG_ACTIVITY_SINGLE_TOP or Intent.FLAG_ACTIVITY_CLEAR_TOP
        }
        val contentIntent = PendingIntent.getActivity(
            this, 0, launchIntent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
        )
        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setSmallIcon(R.drawable.ic_stat_focus)
            .setContentTitle(getString(R.string.notification_title))
            .setContentText(getString(activeDetection.value?.message ?: R.string.notification_text))
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .setCategory(NotificationCompat.CATEGORY_SERVICE)
            .setContentIntent(contentIntent)
            .build()
    }

    private fun foregroundServiceType(): Int =
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE
        } else {
            0
        }

    companion object {
        const val CHANNEL_ID: String = "focus_session_status"
        const val NOTIFICATION_ID: Int = 1001
        const val ACTION_START: String = "com.focusmanager.android.action.START_SESSION_SERVICE"
        const val ACTION_STOP: String = "com.focusmanager.android.action.STOP_SESSION_SERVICE"
        private const val POLL_MS = 250L

        private val activeDetection = MutableStateFlow<Detection?>(null)
        internal val detection = activeDetection.asStateFlow()
        internal const val EXTRA_DENIAL_TOKEN = "com.focusmanager.android.extra.DENIAL_TOKEN"
        private val activeDenial = MutableStateFlow<DenialTicket?>(null)
        internal var acknowledgeDisplay: ((String) -> Unit)? = null
            private set
        internal var dismissDisplay: ((String) -> Unit)? = null
            private set
        internal val denial = activeDenial.asStateFlow()

        // In-process integration points for limits, protection, and statistics. No history is
        // persisted by this service and callbacks fire only for a displayed activity.
        var attemptRecorder: BlockedAttemptRecorder? = null
        var lifecycleListener: SessionLifecycleListener? = null

        fun start(context: Context) {
            val intent = Intent(context, FocusSessionService::class.java).setAction(ACTION_START)
            ContextCompat.startForegroundService(context, intent)
        }

        fun stop(context: Context) {
            val intent = Intent(context, FocusSessionService::class.java)
            context.stopService(intent)
        }
    }
}
