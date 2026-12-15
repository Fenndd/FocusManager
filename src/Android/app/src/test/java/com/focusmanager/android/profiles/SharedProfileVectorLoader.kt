package com.focusmanager.android.profiles

import java.io.File
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue

/** Loads shared profile vectors from the repository directory configured by the Android Gradle test. */
internal object SharedProfileVectorLoader {
    private const val SUPPORTED_VERSION = 1
    private const val VECTORS_DIR_PROPERTY = "focusmanager.testVectorsDir"

    fun load(fileName: String, expectedSuite: String): JSONArray {
        val configured = System.getProperty(VECTORS_DIR_PROPERTY)
            ?: throw AssertionError("System property $VECTORS_DIR_PROPERTY is not set by Gradle")
        val directory = File(configured)
        assertTrue("Shared test-vectors directory not found: ${directory.absolutePath}", directory.isDirectory)

        val file = File(directory, fileName)
        assertTrue("Missing shared vector file: ${file.absolutePath}", file.isFile)
        return parse(file.readText(Charsets.UTF_8), fileName, expectedSuite)
    }

    fun parse(json: String, fileName: String, expectedSuite: String): JSONArray {
        val root = JSONObject(json)
        assertTrue("Missing version in $fileName", root.has("version"))
        assertEquals("Unknown version in $fileName", SUPPORTED_VERSION, root.getInt("version"))
        assertEquals("Unexpected suite in $fileName", expectedSuite, root.getString("suite"))
        val cases = root.getJSONArray("cases")
        assertTrue("Vector suite $fileName must contain cases", cases.length() > 0)
        return cases
    }
}
