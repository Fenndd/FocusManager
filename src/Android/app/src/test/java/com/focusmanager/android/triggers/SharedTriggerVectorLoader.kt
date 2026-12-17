package com.focusmanager.android.triggers

import java.io.File
import org.json.JSONArray
import org.json.JSONObject

internal data class VectorCase(val id: String, val body: JSONObject)

/** Loads versioned project vectors in place. Also serves T102's multi-group protection suites. */
internal object SharedTriggerVectorLoader {
    private const val VECTORS_DIR = "focusmanager.testVectorsDir"

    fun load(
        fileName: String,
        expectedSuite: String,
        expectedVersion: Int = 1,
        expectedGroups: Set<String> = setOf("cases"),
    ): Map<String, List<VectorCase>> {
        require(File(fileName).name == fileName) { "Expected a shared vector file name" }
        val dir = File(checkNotNull(System.getProperty(VECTORS_DIR)) { "Gradle did not supply $VECTORS_DIR" })
        require(dir.isDirectory) { "Shared vector directory does not exist: $dir" }
        val file = dir.resolve(fileName)
        require(file.isFile) { "Missing shared vector file: $file" }
        return parse(file.readText(Charsets.UTF_8), fileName, expectedSuite, expectedVersion, expectedGroups)
    }

    fun parse(
        input: String,
        fileName: String,
        expectedSuite: String,
        expectedVersion: Int = 1,
        expectedGroups: Set<String> = setOf("cases"),
    ): Map<String, List<VectorCase>> {
        val root = JSONObject(input)
        val version = root.opt("version")
        require(version == expectedVersion) { "$fileName: missing or unsupported version $version" }
        require(root.opt("suite") == expectedSuite) { "$fileName: expected suite $expectedSuite" }
        val groups = root.keys().asSequence().filter { root.opt(it) is JSONArray }.toSet()
        require(expectedGroups.isNotEmpty() && groups == expectedGroups) {
            "$fileName: expected case groups $expectedGroups; found $groups"
        }
        return expectedGroups.associateWith { name ->
            val array = root.getJSONArray(name)
            require(array.length() > 0) { "$fileName: group $name must not be empty" }
            val ids = mutableSetOf<String>()
            List(array.length()) { index ->
                val body = array.getJSONObject(index)
                val id = (body.opt("id") as? String).orEmpty()
                require(id.isNotBlank() && ids.add(id)) { "$fileName: blank or repeated ID in $name[$index]" }
                VectorCase(id, body)
            }
        }
    }
}
