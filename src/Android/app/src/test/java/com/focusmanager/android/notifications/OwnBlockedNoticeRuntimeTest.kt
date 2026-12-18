package com.focusmanager.android.notifications

import com.focusmanager.android.R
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
    fun firstReadIsLoadingNotAFailureAndNeverOffersAWriteUntilObserved() = runTest {
        val h = Harness(this)
        val before = h.runtime.control
        assertEquals(BlockedNoticeControlPresentation(R.string.blocked_notice_control_loading), before.snapshot.toPresentation())
        assertNull(before.requestSave(false))
        assertNull(before.requestSave(true))
        h.runtime.loadOnce()
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.NO_SAVED_CHOICE), h.runtime.control.snapshot)

        val failed = Harness(this, read = { throw IllegalStateException("synthetic read failure") })
        failed.runtime.loadOnce()
        assertEquals(BlockedNoticeControlPresentation(R.string.blocked_notice_control_unavailable, retryRead = true), failed.runtime.control.snapshot.toPresentation())
        assertNull(failed.runtime.control.requestSave(true))
        assertEquals(0, failed.routeReads)
    }

    @Test
    fun explicitReadRetryPreservesSavedOptOutAndIgnoresStaleRequests() = runTest {
        val store = BlockedNoticePreferenceStore(privateDirectory = { folder.root.toPath() })
        assertEquals(BlockedNoticeSaveResult.SAVED, store.save(false))
        var readable = false
        var reads = 0
        val h = Harness(this, read = {
            reads++
            if (readable) store.read() else BlockedNoticeSetting.UNAVAILABLE
        })
        h.runtime.loadOnce()
        val failed = h.runtime.control
        readable = true
        h.current()
        assertEquals(1, reads)
        assertEquals(0, h.routeReads)

        h.runtime.retryRead(failed)
        assertEquals(BlockedNoticeControlSnapshot.Loading, h.runtime.control.snapshot)
        h.runtime.retryRead(failed)
        assertNull(h.runtime.control.requestSave(true))
        h.current()
        assertEquals(0, h.routeReads)

        runCurrent()
        h.runtime.retryRead(failed)
        assertEquals(2, reads)
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.DISABLED), h.runtime.control.snapshot)
        h.current()
        assertEquals(0, h.routeReads)
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)
        assertEquals(BlockedNoticeSetting.DISABLED, store.read())
    }

    @Test
    fun anotherReadFailureRequiresANewExplicitRetryAndDoesNotReplayPendingEvidence() = runTest {
        var reads = 0
        val h = Harness(this, read = {
            if (++reads < 3) BlockedNoticeSetting.UNAVAILABLE else BlockedNoticeSetting.NO_SAVED_CHOICE
        })
        h.runtime.loadOnce()
        val firstFailure = h.runtime.control
        h.runtime.retryRead(firstFailure)
        runCurrent()
        assertEquals(BlockedNoticeControlSnapshot.Observed(BlockedNoticeSetting.UNAVAILABLE), h.runtime.control.snapshot)
        h.runtime.retryRead(firstFailure)
        assertEquals(2, reads)

        h.runtime.retryRead(h.runtime.control)
        h.current()
        assertEquals(0, h.routeReads)
        runCurrent()
        assertEquals(emptyList<BlockedNoticeText>(), h.offers)
        h.current()
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), h.offers)
    }

    @Test
    fun preferenceChangingDuringConfirmationCannotReadmitAnEarlierDisplay() = runTest {
        val h = Harness(this, save = { BlockedNoticeSaveResult.SAVED })
        h.runtime.onApplicationDisplayed("org.fixture.one", DenialReason.BLOCKLIST) {
            val state = h.runtime.control
            h.runtime.save(checkNotNull(state.requestSave(false)))
            runCurrent()
            h.runtime.save(checkNotNull(state.requestSave(true)))
            runCurrent()
            true
        }
        assertEquals(0, h.routeReads)
        h.current()
        assertEquals(listOf(BlockedNoticeText.APP_ON_BLOCKLIST), h.offers)
    }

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
        assertEquals(ticket, display.acknowledge(ticket.token) { true })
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
        assertNull(display.acknowledge(ticket.token) { true }) // It is not retried on focus regain.
    }

    @Test
    fun oneConfirmationPerTicketAndSameTargetDedupsAcrossNewTicketsAndReasons() = runTest {
        val h = Harness(this)
        var serial = 0
        val display = DenialDelivery({ h.now }) { "fixture-${++serial}" }
        suspend fun confirm(token: String) {
            val ticket = display.acknowledge(token) { true } ?: return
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
        val unconfirmed = failedSave.runtime.control
        failedSave.runtime.retryRead(unconfirmed)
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
