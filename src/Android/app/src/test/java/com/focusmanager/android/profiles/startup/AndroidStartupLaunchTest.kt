package com.focusmanager.android.profiles.startup

import android.app.Application
import android.content.Context
import android.provider.Settings
import androidx.test.core.app.ApplicationProvider
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.test.runTest
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = Application::class)
class AndroidStartupLaunchTest {
    @Test
    fun settingsPortDistinguishesRealZeroFromAbsentMalformedNegativeAndOverflow() {
        val resolver = ApplicationProvider.getApplicationContext<Context>().contentResolver
        // Robolectric's Global shadow stores typed values, unlike the platform's string store.
        listOf(null, "bogus", "2147483648").forEach { invalid ->
            Settings.Global.putString(resolver, Settings.Global.BOOT_COUNT, invalid)
            assertNull(readAndroidBootCount(resolver))
        }
        listOf(-1, 0, 7).forEach { value ->
            Settings.Global.putInt(resolver, Settings.Global.BOOT_COUNT, value)
            assertEquals(value.takeIf { it >= 0 }, readAndroidBootCount(resolver))
        }
    }

    @Test
    fun unavailableOrUnauthorizedBootCountStillRecoversWithoutApplyingStartup() = runTest {
        val readers: List<suspend () -> Int?> = listOf({ null }, { -1 }, { throw SecurityException() })
        readers.forEach { read ->
            var recoveries = 0
            AndroidStartupLaunch(read, { fail("Unexpected startup") }, { recoveries++ }).handle()
            assertEquals(1, recoveries)
        }
    }

    @Test
    fun startupStorageFailureStillAttemptsIndependentRecovery() = runTest {
        val calls = mutableListOf<String>()
        AndroidStartupLaunch(
            { 7 },
            { calls += "claim $it"; throw IllegalStateException() },
            { calls += "recover" },
        ).handle()
        assertEquals(listOf("claim 7", "recover"), calls)
    }

    @Test
    fun cancellationDoesNotRunRecoveryOrPretendAnErrorIsANewBoot() = runTest {
        val failure = try {
            AndroidStartupLaunch({ 7 }, { throw CancellationException() }, { fail("Cancelled") }).handle()
            null
        } catch (e: CancellationException) {
            e
        }
        assertNotNull(failure)
    }
}
