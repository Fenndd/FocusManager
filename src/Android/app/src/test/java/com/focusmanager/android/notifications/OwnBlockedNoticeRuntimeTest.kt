package com.focusmanager.android.notifications

import com.focusmanager.android.enforcement.DenialDelivery
import com.focusmanager.android.enforcement.DenialReason
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.StandardTestDispatcher
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.runCurrent
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder

@OptIn(ExperimentalCoroutinesApi::class)
class OwnBlockedNoticeRuntimeTest {
    @get:Rule val folder = TemporaryFolder()

    @Test
    fun staleAcknowledgementAfterChoiceReadDoesNotAdmitOrProbe() = runTest {
        var current = true
        val h = Harness(this, read = {
            current = false
            BlockedNoticeSetting.NO_SAVED_CHOICE
        })
        h.runtime.onApplicationDisplayed("org.fixture.one", DenialReason.BLOCKLIST) { current }
        assertEquals(0, h.routeReads)
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)

        current = true
        h.runtime.onApplicationDisplayed("org.fixture.one", DenialReason.BLOCKLIST) { current }
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), h.offers)
    }

    @Test
    fun focusLossWhilePreferenceReadIsPendingRevokesThatDisplayEvenIfFocusReturns() = runTest {
        val visibility = DenialDisplayVisibility()
        val display = DenialDelivery({ 0L }) { "unchanged-token" }
        display.observe("org.fixture.one")
        val ticket = checkNotNull(display.launch(DenialReason.BLOCKLIST))
        assertEquals(ticket, display.acknowledge(ticket.token))
        var focusedAndResumed = true
        val live = { focusedAndResumed && display.confirmed && display.request?.token == ticket.token }
        val originalWindow = visibility.capture(live)
        val h = Harness(this, read = {
            focusedAndResumed = false
            visibility.invalidate()
            focusedAndResumed = true
            BlockedNoticeSetting.NO_SAVED_CHOICE
        })

        h.runtime.onApplicationDisplayed(ticket.packageName, ticket.reason) { originalWindow() }
        assertEquals(ticket.token, display.request?.token)
        assertEquals(0, h.routeReads)
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)
        assertNull(display.acknowledge(ticket.token)) // It is not retried on focus regain.
    }

    @Test
    fun oneConfirmationPerTicketAndSameTargetDedupsAcrossNewTicketsAndReasons() = runTest {
        val h = Harness(this)
        var serial = 0
        val display = DenialDelivery({ h.now }) { "fixture-${++serial}" }
        suspend fun confirm(token: String) {
            val ticket = display.acknowledge(token) ?: return
            h.runtime.onApplicationDisplayed(ticket.packageName, ticket.reason) {
                display.confirmed && display.request?.token == token
            }
        }
        suspend fun show(name: String, reason: DenialReason) {
            display.observe(null)
            display.observe(name)
            val token = checkNotNull(display.launch(reason)).token
            confirm("old-token")
            confirm(token)
            confirm(token)
        }

        show("org.fixture.one", DenialReason.BLOCKLIST)
        h.now = 700
        show("org.fixture.one", DenialReason.OUTSIDE_ALLOWLIST)
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), h.offers)
        h.now = 1_300
        show("org.fixture.two", DenialReason.OUTSIDE_ALLOWLIST)
        h.now = 2_000
        show("org.fixture.one", DenialReason.OUTSIDE_ALLOWLIST)
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST, BlockedNoticeText.APP_OUTSIDE_ALLOWLIST,
            BlockedNoticeText.APP_OUTSIDE_ALLOWLIST), h.offers)
    }

    @Test
    fun sharedOwnerBlocksImmediatelyWhileSavingAndRestoresPersistedOptOutInFreshRuntime() = runTest {
        val store = BlockedNoticePreferenceStore(privateDirectory = { folder.root.toPath() })
        val h = Harness(this, read = store::read, save = store::save)
        h.runtime.loadOnce()
        val control = h.runtime.control
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.NO_SAVED_CHOICE), control.snapshot)
        val off = checkNotNull(control.requestSave(false))
        h.runtime.save(off)
        h.current()
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)
        runCurrent()
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.DISABLED), control.snapshot)
        assertNull(control.requestSave(false))
        assertNotNull(control.requestSave(true))
        val fresh = Harness(this, read = store::read, save = store::save)
        fresh.current()
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.DISABLED), fresh.runtime.control.snapshot)
        assertEquals(emptyList<BlockedNoticeText>(), fresh.offers)
        assertEquals(0, fresh.routeReads)
    }

    @Test
    fun deniedIndeterminateAndMalformedInputsNeverSubmitAndUnavailableRouteDoesNotDedup() = runTest {
        val failedRead = Harness(this, read = { throw IllegalStateException("synthetic unreadable owner") })
        failedRead.current()
        assertEquals(0, failedRead.routeReads)
        val failedSave = Harness(this)
        failedSave.runtime.loadOnce()
        failedSave.runtime.save(checkNotNull(failedSave.runtime.control.requestSave(false)))
        runCurrent()
        assertEquals(BlockedNoticeControlSnapshot.SaveUnconfirmed(false), failedSave.runtime.control.snapshot)
        failedSave.current()
        assertEquals(0, failedSave.routeReads)

        val h = Harness(this)
        h.runtime.onApplicationDisplayed("org.fixture bad", DenialReason.BLOCKLIST) { true }
        assertEquals(0, h.routeReads)
        h.route = OwnNoticeRouteObservation.UNAVAILABLE
        h.current()
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)
        h.route = OwnNoticeRouteObservation.READY
        h.current()
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), h.offers)
    }

    private class Harness(
        scope: TestScope,
        read: () -> BlockedNoticeSetting = { BlockedNoticeSetting.NO_SAVED_CHOICE },
        save: (Boolean) -> BlockedNoticeSaveResult = { BlockedNoticeSaveResult.UNAVAILABLE },
    ) {
        var now = 0L
        var route = OwnNoticeRouteObservation.READY
        var routeReads = 0
        val offers = mutableListOf<BlockedNoticeText>()
        val runtime = OwnBlockedNoticeRuntime(
            read, save,
            OwnBlockedNoticeHandoff(port = OwnBlockedNoticePort { text ->
                offers += text
                OwnNoticePortReceipt.ACCEPTED_FOR_SUBMISSION
            }),
            { routeReads++; route },
            { now }, scope, StandardTestDispatcher(scope.testScheduler),
        )

        suspend fun current() {
            runtime.onApplicationDisplayed("org.fixture.one", DenialReason.BLOCKLIST) { true }
        }
    }
}
