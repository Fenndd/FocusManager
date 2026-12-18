package com.focusmanager.android.triggers.data.schedule

import com.focusmanager.android.triggers.core.ProtectedClock
import com.focusmanager.android.triggers.core.combination.ActivationReport
import com.focusmanager.android.triggers.core.schedule.ScheduleActivationSource
import com.focusmanager.android.triggers.core.schedule.ScheduleWindow
import java.time.ZoneId
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

internal sealed interface ProfileScheduleObservation {
    data class Candidate(
        val profileId: String,
        val profileRevision: Long,
        val definitionRevision: Long,
        val report: ActivationReport,
    ) : ProfileScheduleObservation
    data object NotConfigured : ProfileScheduleObservation
    data object Unavailable : ProfileScheduleObservation
}

/**
 * Evaluates one authoritative profile definition with the existing T093 engine. A candidate is
 * not authorization to create a live session. It retains in-process occurrence state only;
 * durable ownership and early-end suppression belong to the separate lifecycle authority.
 */
internal class ProfileScheduleObservationSource(
    private val profileId: String,
    private val read: suspend (profileId: String) -> NormalProfileScheduleRead,
    private val clock: ProtectedClock,
    private val zone: () -> ZoneId,
) {
    init { require(profileId.isNotEmpty()) }

    private val gate = Mutex()
    private var current: Configured? = null
    private var highestProfileRevision = 0L

    suspend fun observe(): ProfileScheduleObservation = gate.withLock {
        val definition = when (val input = read(profileId)) {
            NormalProfileScheduleRead.NotConfigured -> return@withLock if (current == null) {
                ProfileScheduleObservation.NotConfigured
            } else {
                // Successful editing never removes the header. Unexpected loss must not reset its epoch.
                ProfileScheduleObservation.Unavailable
            }
            NormalProfileScheduleRead.Unavailable -> return@withLock ProfileScheduleObservation.Unavailable
            is NormalProfileScheduleRead.Defined -> input.definition
        }
        if (definition.profileId != profileId || definition.profileRevision < highestProfileRevision ||
            definition.definitionRevision !in 1L..definition.profileRevision
        ) {
            return@withLock ProfileScheduleObservation.Unavailable
        }
        val previous = current
        val engine = when {
            previous == null || definition.definitionRevision > previous.revision -> {
                ScheduleActivationSource(SOURCE_ID, profileId, definition.windows, clock, zone).also {
                    current = Configured(definition.definitionRevision, definition.windows, it)
                }
            }
            definition.definitionRevision == previous.revision && definition.windows == previous.windows -> previous.engine
            else -> return@withLock ProfileScheduleObservation.Unavailable
        }
        highestProfileRevision = definition.profileRevision
        ProfileScheduleObservation.Candidate(
            profileId, definition.profileRevision, definition.definitionRevision, engine.evaluate(),
        )
    }

    private data class Configured(val revision: Long, val windows: List<ScheduleWindow>, val engine: ScheduleActivationSource)

    companion object {
        const val SOURCE_ID = "schedule"
    }
}
