package com.focusmanager.android.enforcement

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
        assertNull(delivery.acknowledge(first.token))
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
        assertNull(delivery.acknowledge(first.token))
        assertFalse(delivery.confirmed)
        assertEquals(second, delivery.acknowledge(second.token))
        assertNull(delivery.acknowledge(second.token)) // only one attempt is recorded
        assertTrue(delivery.confirmed)
        now += DenialDelivery.ACK_TIMEOUT_MS
        assertFalse(delivery.expire())
    }

    @Test
    fun revocationOrNewActivationClearsPriorTokenWithoutLockingOutTheSameApp() {
        delivery.observe("org.game")
        val first = checkNotNull(delivery.launch(reason))
        delivery.reset()
        assertNull(delivery.acknowledge(first.token))
        assertTrue(delivery.observe("org.game"))
        now += DenialDelivery.COOLDOWN_MS
        val second = checkNotNull(delivery.launch(reason))
        assertNull(delivery.acknowledge(first.token))
        assertEquals(second, delivery.acknowledge(second.token))
    }
}
