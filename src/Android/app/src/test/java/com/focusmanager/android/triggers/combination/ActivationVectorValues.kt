package com.focusmanager.android.triggers.combination

import org.json.JSONArray
import org.json.JSONObject

internal fun JSONArray.objects(): List<JSONObject> = List(length()) { getJSONObject(it) }

internal fun JSONArray.strings(): List<String> = List(length()) { getString(it) }

internal fun JSONObject.textOrNull(key: String): String? = if (isNull(key)) null else getString(key)

internal fun JSONObject.millis(key: String): Long = Math.multiplyExact(getLong(key), 1000L)

internal fun JSONObject.millisOrNull(key: String): Long? = if (isNull(key)) null else millis(key)

internal fun Enum<*>.wire(): String = name.lowercase().split('_').reduce { lower, next ->
    lower + next.replaceFirstChar { it.uppercaseChar() }
}

internal inline fun <reified T : Enum<T>> wireValue(text: String): T =
    enumValues<T>().singleOrNull { it.wire() == text } ?: error("Unknown ${T::class.simpleName}: $text")

internal fun JSONObject.requireFields(where: String, vararg allowed: String) {
    val unknown = keys().asSequence().toSet() - allowed.toSet()
    require(unknown.isEmpty()) { "$where: unsupported expected fields $unknown" }
}
