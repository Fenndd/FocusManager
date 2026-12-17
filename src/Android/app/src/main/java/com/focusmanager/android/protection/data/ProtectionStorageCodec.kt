package com.focusmanager.android.protection.data

import android.util.JsonReader
import android.util.JsonToken
import com.focusmanager.android.protection.domain.AllowancePeriod
import com.focusmanager.android.protection.domain.EmergencyConfig
import com.focusmanager.android.protection.domain.FrictionConfig
import com.focusmanager.android.protection.domain.PasswordConfig
import com.focusmanager.android.protection.domain.ProtectionConfig
import com.focusmanager.android.protection.domain.ProtectionLevel
import com.focusmanager.android.protection.domain.ProtectionPolicy
import com.focusmanager.android.protection.domain.StrictConfig
import com.focusmanager.android.triggers.core.ProtectedTimeReading
import java.io.IOException
import org.json.JSONObject

internal sealed interface ProtectionRead<out T> {
    data class Valid<T>(val value: T) : ProtectionRead<T>
    data object Missing : ProtectionRead<Nothing>
    data object Corrupt : ProtectionRead<Nothing>
    data object UnsupportedVersion : ProtectionRead<Nothing>
    data object Unavailable : ProtectionRead<Nothing>
}

internal data class FiniteDeadline(val bootId: String, val monotonicMillis: Long) {
    fun isPending(reading: ProtectedTimeReading) = reading.bootId == bootId &&
        reading.monotonicMillis?.let { it in 0 until monotonicMillis } == true
}

internal data class StartedProtection(val protection: ProtectionConfig, val deadline: FiniteDeadline?)
internal data class VersionedEmergencySettings(val revision: Long, val config: EmergencyConfig)
internal enum class SavedWaitKind(val key: String) { Friction("friction"), Recovery("recovery"), Emergency("emergency") }
internal data class StoredWait(val id: String, val creditedMillis: Long, val requiredMillis: Long, val policyRevision: Long?)

internal object ProtectionStorageCodec {
    const val currentVersion = "1"
    const val maximumPayloadChars = 12_288

    fun started(value: StartedProtection): String = with(value.protection) {
        json(
            "level" to level.name, "frictionWait" to friction?.waitSeconds, "requiredPhrase" to friction?.requiredPhrase,
            "codeHash" to password?.codeHash, "algorithm" to password?.hashAlgorithm, "salt" to password?.salt,
            "recoveryMinutes" to password?.recoveryWaitMinutes, "uninstallConsent" to strict?.uninstallProtectionConsent,
            "blockSettings" to strict?.blockSystemSettings, "deadlineBoot" to value.deadline?.bootId,
            "deadlineMillis" to value.deadline?.monotonicMillis,
        )
    }

    fun started(row: StartedProtectionRow): ProtectionRead<StartedProtection> = read(row.stateVersion, row.payload) {
        fields("level", "frictionWait", "requiredPhrase", "codeHash", "algorithm", "salt", "recoveryMinutes",
            "uninstallConsent", "blockSettings", "deadlineBoot", "deadlineMillis")
        val level = named<ProtectionLevel>(string("level"))
        val friction = if (level == ProtectionLevel.Friction) FrictionConfig(int("frictionWait"), text("requiredPhrase"))
            else { absent("frictionWait", "requiredPhrase"); null }
        val password = if (level == ProtectionLevel.Password) {
            PasswordConfig(string("codeHash"), string("algorithm"), string("salt"), int("recoveryMinutes"))
        } else { absent("codeHash", "algorithm", "salt", "recoveryMinutes"); null }
        val strict = if (level == ProtectionLevel.Strict) StrictConfig(bool("uninstallConsent"), bool("blockSettings"))
            else { absent("uninstallConsent", "blockSettings"); null }
        val boot = text("deadlineBoot")
        val deadlineTime = numberOrNull("deadlineMillis")
        require((boot == null) == (deadlineTime == null))
        StartedProtection(ProtectionConfig(level, friction, password, strict),
            boot?.let { FiniteDeadline(it, checkNotNull(deadlineTime)) }).also { require(valid(it)) }
    }

    fun valid(value: StartedProtection): Boolean {
        val p = value.protection
        if (p.windowsAccountSwitchRestriction || ProtectionPolicy.validate(p).isNotEmpty()) return false
        if (p.level != ProtectionLevel.Friction && p.friction != null) return false
        if (p.level != ProtectionLevel.Password && p.password != null) return false
        if (p.level != ProtectionLevel.Strict && p.strict != null) return false
        if (p.level == ProtectionLevel.Strict && value.deadline == null) return false
        if (value.deadline?.let { it.bootId.isBlank() || it.bootId.length > 200 || it.monotonicMillis <= 0 } == true) return false
        return p.password?.let {
            (it.codeHash?.length ?: 0) in 1..512 && (it.hashAlgorithm?.length ?: 0) in 1..64 && (it.salt?.length ?: 0) in 1..1_400
        } ?: true
    }

    fun settings(row: EmergencySettingsRow): ProtectionRead<VersionedEmergencySettings> = read(row.stateVersion, row.payload) {
        fields("revision", "enabled", "maxUses", "period", "delay")
        val revision = number("revision")
        require(row.id == 1 && revision > 0)
        val config = EmergencyConfig(bool("enabled"), int("maxUses"), named<AllowancePeriod>(string("period")), int("delay"))
        require(config.validate().isEmpty())
        VersionedEmergencySettings(revision, config)
    }

    fun settings(value: VersionedEmergencySettings) = json("revision" to value.revision, "enabled" to value.config.enabled,
        "maxUses" to value.config.maxUsesPerPeriod, "period" to value.config.period.name, "delay" to value.config.delayMinutes)

    fun uses(row: EmergencyUseRow): ProtectionRead<Int> = read(row.stateVersion, row.payload) {
        fields("uses")
        int("uses").also { require(it in 1..10_000) }
    }

    fun uses(count: Int) = json("uses" to count)

    fun wait(row: ResumableWaitRow): ProtectionRead<StoredWait> = read(row.stateVersion, row.payload) {
        fields("id", "credited", "required", "policyRevision")
        val id = string("id")
        val credited = number("credited")
        val required = number("required")
        val revision = numberOrNull("policyRevision")
        require(id.length in 1..100 && id.isNotBlank() && required in 0..3_600_000 && credited in 0..required)
        require(revision == null || revision > 0)
        StoredWait(id, credited, required, revision)
    }

    fun wait(value: StoredWait) = json("id" to value.id, "credited" to value.creditedMillis,
        "required" to value.requiredMillis, "policyRevision" to value.policyRevision)

    private fun json(vararg entries: Pair<String, Any?>): String =
        JSONObject().also { json -> entries.forEach { (key, value) -> json.put(key, value ?: JSONObject.NULL) } }.toString()

    private fun <T> read(version: String, payload: String, parse: FlatJson.() -> T): ProtectionRead<T> {
        val versionNumber = version.toIntOrNull() ?: return ProtectionRead.Corrupt
        if (versionNumber > 1) return ProtectionRead.UnsupportedVersion
        if (version != currentVersion || payload.length > maximumPayloadChars) return ProtectionRead.Corrupt
        return try {
            ProtectionRead.Valid(FlatJson(payload).parse())
        } catch (_: IllegalArgumentException) {
            ProtectionRead.Corrupt
        } catch (_: IllegalStateException) {
            ProtectionRead.Corrupt
        } catch (_: IOException) {
            ProtectionRead.Corrupt
        }
    }

    private inline fun <reified T : Enum<T>> named(name: String): T =
        enumValues<T>().firstOrNull { it.name == name } ?: throw IllegalArgumentException("Invalid enum")

    /** Strict scalar JSON: no duplicate keys, coercions or synthesized missing fields. */
    private class FlatJson(payload: String) {
        private val map = linkedMapOf<String, Any?>()
        init {
            JsonReader(payload.reader()).use {
                it.beginObject()
                while (it.hasNext()) {
                    val key = it.nextName()
                    require(!map.containsKey(key) && map.size < 16)
                    map[key] = when (it.peek()) {
                        JsonToken.NULL -> { it.nextNull(); null }
                        JsonToken.STRING -> it.nextString()
                        JsonToken.NUMBER -> it.nextString().toLongOrNull() ?: throw IllegalArgumentException("Invalid integer")
                        JsonToken.BOOLEAN -> it.nextBoolean()
                        else -> throw IllegalArgumentException("Expected a scalar")
                    }
                }
                it.endObject()
                require(it.peek() == JsonToken.END_DOCUMENT)
            }
        }
        fun fields(vararg names: String) { require(map.keys == names.toSet()) }
        fun absent(vararg names: String) { require(names.all { map[it] == null }) }
        fun string(key: String) = requireNotNull(text(key))
        fun bool(key: String) = map[key] as? Boolean ?: throw IllegalArgumentException("Invalid boolean")
        fun text(key: String): String? = map[key]?.let { require(it is String); it }
        fun number(key: String) = requireNotNull(numberOrNull(key))
        fun numberOrNull(key: String): Long? = map[key]?.let { require(it is Long); it }
        fun int(key: String) = number(key).let { require(it in Int.MIN_VALUE.toLong()..Int.MAX_VALUE.toLong()); it.toInt() }
    }
}
