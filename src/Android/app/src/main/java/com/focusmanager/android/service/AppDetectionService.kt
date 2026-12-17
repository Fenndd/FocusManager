package com.focusmanager.android.service

import android.accessibilityservice.AccessibilityService
import android.content.Context
import android.content.Intent
import android.view.accessibility.AccessibilityEvent
import androidx.core.content.edit
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow

/**
 * Optional, package-only source for user-initiated offline sessions. No screen content, nodes,
 * gestures or event logs. An OS grant alone does not count as in-app consent.
 */
class AppDetectionService : AccessibilityService() {
    override fun onServiceConnected() {
        if (!consented(this)) {
            disableSelf()
            return
        }
        connected = this
    }

    override fun onAccessibilityEvent(event: AccessibilityEvent?) {
        if (connected !== this || event?.eventType != AccessibilityEvent.TYPE_WINDOW_STATE_CHANGED) return
        val listener = onPackage ?: return
        event.packageName?.toString()?.let(listener)
    }

    override fun onInterrupt() = Unit

    override fun onUnbind(intent: Intent?): Boolean {
        disconnect()
        return super.onUnbind(intent)
    }

    override fun onDestroy() {
        disconnect()
        super.onDestroy()
    }

    private fun disconnect() {
        if (connected === this) connected = null
    }

    companion object {
        private val connection = MutableStateFlow(false)
        internal val isConnected = connection.asStateFlow()
        internal var connected: AppDetectionService? = null
            private set(value) {
                field = value
                connection.value = value != null
            }
        internal var onPackage: ((String) -> Unit)? = null

        private const val CONSENT = "app_detection_consent_v1"
        internal fun consented(context: Context): Boolean =
            context.getSharedPreferences(CONSENT, MODE_PRIVATE).getBoolean(CONSENT, false)

        internal fun setConsent(context: Context, enabled: Boolean) {
            context.getSharedPreferences(CONSENT, MODE_PRIVATE).edit { putBoolean(CONSENT, enabled) }
            if (!enabled) {
                val service = connected
                connected = null
                service?.disableSelf()
            }
        }
    }
}
