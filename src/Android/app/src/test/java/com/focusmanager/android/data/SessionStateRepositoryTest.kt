package com.focusmanager.android.data

import android.content.Context
import androidx.test.core.app.ApplicationProvider
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class SessionStateRepositoryTest {

    private lateinit var database: FocusManagerDatabase
    private lateinit var repository: SessionStateRepository

    @Before
    fun setUp() {
        val context = ApplicationProvider.getApplicationContext<Context>()
        database = FocusManagerDatabase.createInMemory(context)
        repository = SessionStateRepository(database.sessionStateDao())
    }

    @After
    fun tearDown() {
        database.close()
    }

    @Test
    fun emptyDatabase_returnsInactiveDefaultState() = runTest {
        val state = repository.getState()
        assertFalse(state.isSessionActive)
        assertEquals(0L, state.updatedAtEpochMs)

        val observed = repository.observeState().first()
        assertFalse(observed.isSessionActive)
        assertEquals(0L, observed.updatedAtEpochMs)
    }

    @Test
    fun setSessionActive_persistsAndUpdatesSingletonRow() = runTest {
        val activated = repository.setSessionActive(active = true, updatedAtEpochMs = 1_700_000_000_000L)
        assertTrue(activated.isSessionActive)
        assertEquals(1_700_000_000_000L, activated.updatedAtEpochMs)

        val reloaded = repository.getState()
        assertTrue(reloaded.isSessionActive)
        assertEquals(1_700_000_000_000L, reloaded.updatedAtEpochMs)

        val observedActive = repository.observeState().first()
        assertTrue(observedActive.isSessionActive)

        repository.setSessionActive(active = false, updatedAtEpochMs = 1_700_000_060_000L)
        val reloadedOff = repository.getState()
        assertFalse(reloadedOff.isSessionActive)
        assertEquals(1_700_000_060_000L, reloadedOff.updatedAtEpochMs)
    }
}
