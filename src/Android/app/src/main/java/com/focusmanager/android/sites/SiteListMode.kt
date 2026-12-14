package com.focusmanager.android.sites

/** Website list mode (PRF-002). [ALLOWLIST] is the default. */
enum class SiteListMode(val storageValue: String) {
    ALLOWLIST("allowlist"),
    BLOCKLIST("blocklist"),
    ;

    companion object {
        val DEFAULT: SiteListMode = ALLOWLIST

        fun fromStorage(value: String?): SiteListMode =
            entries.firstOrNull { it.storageValue == value } ?: DEFAULT
    }
}
