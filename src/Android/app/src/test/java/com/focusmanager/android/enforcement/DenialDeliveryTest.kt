package com.focusmanager.android.enforcement

import com.focusmanager.android.notifications.DenialDisplayVisibility
import org.junit.Assert.*
import org.junit.Test

class DenialDeliveryTest {
    private var now = 100L
    private var counter = 0
    private val delivery = DenialDelivery({ now }) { "test-${counter++}" }
    private val reason = DenialReason.BLOCKLIST

    @Test
    fun silentDropExpiresEvenIfStartActivityReturnedAndCannotLoop() {
        delivery.observe("org.game")
        val first = checkNotNull(delivery.launch(reason))
        assertFalse(delivery.confirmed)
        now += DenialDelivery.ACK_TIMEOUT_MS
        assertTrue(delivery.expire())
        assertNull(delivery.request)
        assertFalse(delivery.observe("org.game"))
        assertNull(delivery.acknowledge(first.token) { true })
        assertNull(delivery.launch(reason))
    }

    @Test
    fun aFreshForegroundCanRestoreVerifiedStatusButOnlyWithItsAcknowledgement() {
        delivery.observe("org.game")
        val first = checkNotNull(delivery.launch(reason))
        delivery.observe("org.home")
        delivery.observe("org.game")
        assertTrue(delivery.canPrepare())
        assertNull(delivery.launch(reason)) // cooldown across rapid transitions
        now += DenialDelivery.COOLDOWN_MS
        val second = checkNotNull(delivery.launch(reason))
        assertNull(delivery.acknowledge(first.token) { true })
        assertFalse(delivery.confirmed)
        assertEquals(second, delivery.acknowledge(second.token) { true })
        assertNull(delivery.acknowledge(second.token) { true }) // only one attempt is recorded
        assertTrue(delivery.confirmed)
        now += DenialDelivery.ACK_TIMEOUT_MS
        assertFalse(delivery.expire())
    }

    @Test
    fun revokedDrawAfterSessionLookupCannotConsumeTicketAheadOfFreshDraw() {
        delivery.observe("org.game")
        val ticket = checkNotNull(delivery.launch(reason))
        val window = DenialDisplayVisibility()
        val beforePause = window.capture { true }

        // The same drawn token is visible again when the suspended old callback resumes.
        window.invalidate()
        val afterResume = window.capture { true }
        assertNull(delivery.acknowledge(ticket.token, beforePause))
        assertFalse(delivery.confirmed)
        assertEquals(ticket, delivery.request)
        assertEquals(ticket, delivery.acknowledge(ticket.token, afterResume))
        assertNull(delivery.acknowledge(ticket.token, afterResume))
    }

    @Test
    fun revokedDrawCannotExtendTheDeadlineForAnyFutureAcknowledgement() {
        delivery.observe("org.game")
        val ticket = checkNotNull(delivery.launch(reason))
        now += DenialDelivery.ACK_TIMEOUT_MS - 1
        assertNull(delivery.acknowledge(ticket.token) { false })
        now++
        assertNull(delivery.acknowledge(ticket.token) { true })
        assertTrue(delivery.expire())
        assertFalse(delivery.confirmed)
    }

    @Test
    fun revocationOrNewActivationClearsPriorTokenWithoutLockingOutTheSameApp() {
        delivery.observe("org.game")
        val first = checkNotNull(delivery.launch(reason))
        delivery.reset()
        assertNull(delivery.acknowledge(first.token) { true })
        assertTrue(delivery.observe("org.game"))
        now += DenialDelivery.COOLDOWN_MS
        val second = checkNotNull(delivery.launch(reason))
        assertNull(delivery.acknowledge(first.token) { true })
        assertEquals(second, delivery.acknowledge(second.token) { true })
    }
}
