package com.focusmanager.android.triggers.data

import com.focusmanager.android.profiles.composition.ProfileProtectionLevel
import com.focusmanager.android.triggers.core.TimerState
import java.util.UUID

/**
 * Reserved local checkpoint namespace, separate from general-purpose timer IDs without altering
 * the public manual source or UUID session ID. Ownership is established by the atomic insert,
 * not by a UUID-shaped session or a readable timer alone. A new start gets its own generation.
 */
internal object ManualProfileTimerBinding {
    private const val NAMESPACE = "profile-manual/"
    private const val V1_PREFIX = NAMESPACE + "v1/"

    fun reserves(timerId: String): Boolean = timerId.startsWith(NAMESPACE)

    fun timerId(sessionId: String): String? = if (isSessionId(sessionId)) V1_PREFIX + sessionId else null

    fun sessionId(timerId: String): String? =
        if (timerId.startsWith(V1_PREFIX)) timerId.removePrefix(V1_PREFIX).takeIf(::isSessionId) else null

    fun isNormalCheckpoint(state: TimerState): Boolean =
        sessionId(state.identity.timerId) != null &&
            state.identity.generation.isRandomUuid() &&
            state.protection == ProfileProtectionLevel.NORMAL

    private fun isSessionId(text: String): Boolean = try {
        val uuid = UUID.fromString(text)
        uuid.toString() == text && uuid.isRandomUuid()
    } catch (_: IllegalArgumentException) {
        false
    }

    private fun UUID.isRandomUuid(): Boolean = version() == 4 && variant() == 2
}
