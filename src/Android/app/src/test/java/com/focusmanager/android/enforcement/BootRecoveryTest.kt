package com.focusmanager.android.enforcement

import android.content.Intent
import androidx.test.core.app.ApplicationProvider
import com.focusmanager.android.FocusManagerApplication
import com.focusmanager.android.service.FocusSessionService
import com.focusmanager.android.service.SessionRecoveryReceiver
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], application = FocusManagerApplication::class)
class BootRecoveryTest {
    @Test
    fun onlyExistingActiveRoomSessionMayStartForegroundService() = runTest {
        val app = ApplicationProvider.getApplicationContext<FocusManagerApplication>()
        val receiver = SessionRecoveryReceiver()
        val state = app.sessionStateRepository
        val system = shadowOf(app)
        system.clearStartedServices()
        try {
            receiver.recover(app)
            assertNull(system.nextStartedService)

            val active = state.setSessionActive(true)
            receiver.onReceive(app, Intent(Intent.ACTION_TIME_CHANGED))
            assertNull(system.nextStartedService)
            receiver.recover(app)
            val intent = checkNotNull(system.nextStartedService)
            assertEquals(FocusSessionService::class.java.name, intent.component?.className)
            assertEquals(FocusSessionService.ACTION_START, intent.action)
            assertEquals(active, state.getState())

            state.setSessionActive(false)
            receiver.recover(app)
            assertNull(system.nextStartedService)
        } finally {
            app.database.close()
        }
    }
}
