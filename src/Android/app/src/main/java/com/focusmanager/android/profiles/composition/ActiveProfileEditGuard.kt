package com.focusmanager.android.profiles.composition

/** The profile protection levels. Active-profile editability is identical at every level (SM-005, B1). */
enum class ProfileProtectionLevel {
    NORMAL,
    FRICTION,
    PASSWORD,
    STRICT,
}

/** Supported mutations of a stored profile. */
enum class ProfileMutation {
    WRITE,
    REPLACE,
    DELETE,
}

/**
 * Pure enforcement-boundary check for profile mutations (SM-005, owner decision B1).
 *
 * A profile is read-only while active, regardless of mutation kind or protection level. The caller
 * supplies the active IDs at the time of the write; identifiers are compared exactly.
 */
object ActiveProfileEditGuard {
    fun canMutate(
        profileId: String,
        activeProfileIds: Collection<String>,
        mutation: ProfileMutation,
        protectionLevel: ProfileProtectionLevel,
    ): Boolean {
        val isActive = profileId in activeProfileIds
        return when (mutation) {
            ProfileMutation.WRITE -> isInactiveAt(protectionLevel, isActive)
            ProfileMutation.REPLACE -> isInactiveAt(protectionLevel, isActive)
            ProfileMutation.DELETE -> isInactiveAt(protectionLevel, isActive)
        }
    }

    private fun isInactiveAt(level: ProfileProtectionLevel, isActive: Boolean): Boolean = when (level) {
        ProfileProtectionLevel.NORMAL -> !isActive
        ProfileProtectionLevel.FRICTION -> !isActive
        ProfileProtectionLevel.PASSWORD -> !isActive
        ProfileProtectionLevel.STRICT -> !isActive
    }
}
