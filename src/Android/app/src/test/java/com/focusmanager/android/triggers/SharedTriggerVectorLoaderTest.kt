package com.focusmanager.android.triggers

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], manifest = Config.NONE)
class SharedTriggerVectorLoaderTest {
    @Test
    fun failsOnMissingFile() {
        assertThrows(IllegalArgumentException::class.java) {
            SharedTriggerVectorLoader.load("missing-t093-timer-vector.json", "trigger-timers")
        }
    }

    @Test
    fun failsOnMissingOrUnknownOrCoercedVersion() {
        for (value in listOf("", "2", "\"1\"", "1.0", "true")) {
            val field = if (value.isEmpty()) "" else "\"version\":$value,"
            assertThrows(IllegalArgumentException::class.java) {
                parse("""{${field}"suite":"timers","cases":[{"id":"a"}]}""")
            }
        }
    }

    @Test
    fun failsOnWrongSuiteAndMissingOrUnknownGroups() {
        for (text in listOf(
            """{"version":1,"suite":"other","cases":[{"id":"a"}]}""",
            """{"version":1,"suite":"timers"}""",
            """{"version":1,"suite":"timers","cases":[{"id":"a"}],"extra":[]}""",
        )) {
            assertThrows(IllegalArgumentException::class.java) { parse(text) }
        }
    }

    @Test
    fun failsOnEmptyGroupsAndBlankOrDuplicateIds() {
        for (cases in listOf("[]", """[{}]""", """[{"id":" "}]""", """[{"id":"a"},{"id":"a"}]""")) {
            assertThrows(IllegalArgumentException::class.java) {
                parse("""{"version":1,"suite":"timers","cases":$cases}""")
            }
        }
    }

    @Test
    fun supportsDeclaredMultiGroupSuitesWithoutDroppingCases() {
        val grouped = SharedTriggerVectorLoader.parse(
            """{"version":1,"suite":"sample","cases":[{"id":"a"},{"id":"b"}],"checks":[{"id":"c"}]}""",
            "sample.json",
            "sample",
            expectedGroups = setOf("cases", "checks"),
        )
        assertEquals(listOf("a", "b"), grouped.getValue("cases").map(VectorCase::id))
        assertEquals(listOf("c"), grouped.getValue("checks").map(VectorCase::id))
    }

    private fun parse(input: String) = SharedTriggerVectorLoader.parse(input, "timers.json", "timers")
}
