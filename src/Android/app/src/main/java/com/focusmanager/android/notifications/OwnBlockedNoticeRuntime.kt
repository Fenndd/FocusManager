package com.focusmanager.android.notifications

import android.os.SystemClock
import androidx.annotation.MainThread
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.enforcement.DenialReason
import java.nio.ByteBuffer
import java.security.GeneralSecurityException
import java.security.ProviderException
import java.security.SecureRandom
import java.util.UUID
import javax.crypto.Mac
import javax.crypto.spec.SecretKeySpec
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** One application-process owner for the E8 choice and the NTF-002 monotonic gate. */
internal class OwnBlockedNoticeRuntime(
    private val readChoice: () -> BlockedNoticeSetting,
    private val saveChoice: (Boolean) -> BlockedNoticeSaveResult,
    private val handoff: OwnBlockedNoticeHandoff,
    private val observeRoute: () -> OwnNoticeRouteObservation,
    private val elapsed: () -> Long,
    private val scope: CoroutineScope,
    private val io: CoroutineDispatcher,
) {
    var control by mutableStateOf(BlockedNoticeSettingControlState())
        private set
    private val firstRead = Mutex()
    private var loaded = false
    private var saving: BlockedNoticeSaveIntent? = null
    private val applicationIds by lazy { ProcessOpaqueApplicationIds() }

    @MainThread
    suspend fun loadOnce() = firstRead.withLock {
        if (!loaded) {
            val choice = preferenceIo(BlockedNoticeSetting.UNAVAILABLE, readChoice)
            control = BlockedNoticeSettingControlState(choice)
            loaded = true
        }
    }

    /** Re-read only an observed read failure. A stale UI and an unconfirmed save cannot retry this path. */
    @MainThread
    fun retryRead(observed: BlockedNoticeSettingControlState) {
        if (!loaded || control !== observed) return
        val choice = (observed.snapshot as? BlockedNoticeControlSnapshot.Observed)?.choice ?: return
        if (choice != BlockedNoticeSetting.UNAVAILABLE) return
        val pending = BlockedNoticeSettingControlState()
        control = pending
        scope.launch(start = CoroutineStart.UNDISPATCHED) {
            var result = BlockedNoticeSetting.UNAVAILABLE
            try {
                result = preferenceIo(BlockedNoticeSetting.UNAVAILABLE, readChoice)
            } finally {
                if (control === pending) control = BlockedNoticeSettingControlState(result)
            }
        }
    }

    /** The shared UI enters Saving synchronously before invoking this callback. */
    @MainThread
    fun save(intent: BlockedNoticeSaveIntent) {
        val pending = control.snapshot as? BlockedNoticeControlSnapshot.Saving ?: return
        if (intent !== pending.intent || saving != null) return
        saving = intent
        scope.launch {
            try {
                val result = preferenceIo(BlockedNoticeSaveResult.UNAVAILABLE) { saveChoice(intent.enabled) }
                control.completeSave(intent, result)
            } finally {
                saving = null
            }
        }
    }

    /** Only the first acknowledgement path calls this; revalidate after the worker read. */
    @MainThread
    suspend fun onApplicationDisplayed(
        packageName: String,
        reason: DenialReason,
        stillConfirmed: suspend () -> Boolean,
    ) {
        loadOnce()
        val observed = control.snapshot as? BlockedNoticeControlSnapshot.Observed ?: return
        val choice = observed.choice
        if (choice.enabled != true || !stillConfirmed() || control.snapshot !== observed) return
        val target = applicationIds.identify(packageName) ?: return
        val confirmedReason = when (reason) {
            DenialReason.BLOCKLIST -> OwnBlockedReason.APP_ON_BLOCKLIST
            DenialReason.OUTSIDE_ALLOWLIST -> OwnBlockedReason.APP_OUTSIDE_ALLOWLIST
        }
        handoff.consider(
            OwnBlockEvidence(target, confirmedReason),
            choice,
            activeSession = true,
            elapsedRealtimeMs = elapsed(),
            route = observeRoute(),
        )
    }

    private suspend fun <T> preferenceIo(unavailable: T, action: () -> T): T = withContext(io) {
        try {
            action()
        } catch (cancelled: CancellationException) {
            throw cancelled
        } catch (_: RuntimeException) {
            unavailable
        }
    }

    companion object {
        fun forApplication(app: FocusManagerApplication): OwnBlockedNoticeRuntime {
            val store = BlockedNoticePreferenceStore(privateDirectory = { app.noBackupFilesDir?.toPath() })
            val port = AndroidOwnBlockedNoticePort.forApplication(app)
            return OwnBlockedNoticeRuntime(
                store::read, store::save, OwnBlockedNoticeHandoff(port = port),
                port::observeRoute, SystemClock::elapsedRealtime,
                CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate), Dispatchers.IO,
            )
        }
    }
}

/** Process-private repeat key only. Neither labels nor raw package IDs are retained here. */
private class ProcessOpaqueApplicationIds {
    private val key = cryptoOrNull {
        SecretKeySpec(ByteArray(32).also { SecureRandom().nextBytes(it) }, "HmacSHA256")
    }

    fun identify(packageName: String): UUID? {
        val processKey = key ?: return null
        if (packageName.length > 255 || !PACKAGE.matches(packageName)) return null
        return cryptoOrNull {
            val bytes = Mac.getInstance("HmacSHA256").apply { init(processKey) }
                .doFinal(packageName.toByteArray(Charsets.UTF_8))
            val digest = ByteBuffer.wrap(bytes)
            UUID(digest.long, digest.long).takeUnless { it == NIL }
        }
    }

    private inline fun <T> cryptoOrNull(action: () -> T?): T? = try {
        action()
    } catch (_: GeneralSecurityException) {
        null
    } catch (_: ProviderException) {
        null
    } catch (_: SecurityException) {
        null
    }

    private companion object {
        val PACKAGE = Regex("[A-Za-z][A-Za-z0-9_]*(?:\\.[A-Za-z][A-Za-z0-9_]*)+")
        val NIL = UUID(0, 0)
    }
}
