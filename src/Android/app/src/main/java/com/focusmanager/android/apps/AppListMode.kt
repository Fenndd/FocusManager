package com.focusmanager.android.apps

/** Application list mode (PRF-002). [ALLOWLIST] is the default. */
enum class AppListMode(val storageValue: String) {
    ALLOWLIST("allowlist"),
    BLOCKLIST("blocklist"),
    ;

    companion object {
        val DEFAULT: AppListMode = ALLOWLIST

        fun fromStorage(value: String?): AppListMode =
            entries.firstOrNull { it.storageValue == value } ?: DEFAULT
    }
}
