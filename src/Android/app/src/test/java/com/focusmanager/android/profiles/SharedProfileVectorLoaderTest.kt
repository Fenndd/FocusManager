package com.focusmanager.android.profiles

import org.junit.Assert.assertThrows
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class SharedProfileVectorLoaderTest {

    @Test
    fun missingVectorFileFails() {
        assertThrows(AssertionError::class.java) {
            SharedProfileVectorLoader.load("missing-t139-vector.json", "profile-composition")
        }
    }

    @Test
    fun unknownVectorVersionFails() {
        assertThrows(AssertionError::class.java) {
            SharedProfileVectorLoader.parse(
                """{"version":2,"suite":"profile-composition","cases":[{}]}""",
                "profile-composition.json",
                "profile-composition",
            )
        }
    }
}
