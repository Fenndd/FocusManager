package com.focusmanager.android.notifications

import com.focusmanager.android.notifications.BlockedNoticeSaveResult.SAVED
import com.focusmanager.android.notifications.BlockedNoticeSaveResult.UNAVAILABLE as SAVE_UNAVAILABLE
import com.focusmanager.android.notifications.BlockedNoticeSetting.DISABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.ENABLED
import com.focusmanager.android.notifications.BlockedNoticeSetting.NO_SAVED_CHOICE
import com.focusmanager.android.notifications.BlockedNoticeSetting.UNAVAILABLE
import java.io.IOException
import java.nio.file.AtomicMoveNotSupportedException
import java.nio.file.Files
import java.nio.file.Path
import java.nio.file.StandardCopyOption.ATOMIC_MOVE
import java.nio.file.StandardCopyOption.REPLACE_EXISTING
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder

class BlockedNoticePreferenceStoreTest {
    @get:Rule
    val temp = TemporaryFolder()

    @Test
    fun knownAbsenceDoesNotWriteAndExplicitChoicesSurviveFreshReaders() {
        val root = temp.newFolder().toPath()
        val writer = open(root)

        assertEquals(NO_SAVED_CHOICE, writer.read())
        assertFalse(Files.exists(choice(root)))

        assertEquals(SAVED, writer.save(false))
        assertEquals(DISABLED, open(root).read())
        assertArrayEquals(byteArrayOf(1, 0), Files.readAllBytes(choice(root)))

        assertEquals(SAVED, writer.save(true))
        assertEquals(ENABLED, open(root).read())
        assertArrayEquals(byteArrayOf(1, 1), Files.readAllBytes(choice(root)))
        assertEquals(listOf(choice(root)), listFiles(root))
    }

    @Test
    fun badOrMissingRootAndAccessFailureAreNotKnownAbsence() {
        val root = temp.newFolder().toPath()
        val missing = root.resolve("missing")
        val notDirectory = Files.createFile(root.resolve("file"))
        for (invalid in listOf(open(missing), open(notDirectory), open(null), BlockedNoticePreferenceStore({
            throw SecurityException("synthetic unavailable directory")
        }))) {
            assertEquals(UNAVAILABLE, invalid.read())
            assertEquals(SAVE_UNAVAILABLE, invalid.save(true))
            assertEquals(UNAVAILABLE, invalid.read())
        }
        assertFalse(Files.exists(missing))
        assertEquals(listOf(notDirectory), listFiles(root))
    }

    @Test
    fun malformedUnsupportedAndOversizedRecordsAreNeverInterpretedAsDefault() {
        val root = temp.newFolder().toPath()
        val records = listOf(byteArrayOf(), byteArrayOf(1), byteArrayOf(2, 0), byteArrayOf(1, 2), byteArrayOf(1, 0, 0))
        val store = open(root)
        for (bad in records) {
            Files.write(choice(root), bad)
            assertEquals(UNAVAILABLE, store.read())
            assertArrayEquals(bad, Files.readAllBytes(choice(root)))
        }
        Files.write(choice(root), byteArrayOf(1, 2)) // Known v1 shape, only the flag is malformed.
        assertEquals(SAVED, store.save(false))
        assertEquals(DISABLED, open(root).read())
    }

    @Test
    fun unknownFutureUnversionedAndUnsupportedLengthRecordsSurviveBothSaveChoices() {
        val root = temp.newFolder().toPath()
        val unsupported = listOf(
            byteArrayOf(),
            byteArrayOf(0, 1),
            byteArrayOf(2, 0),
            byteArrayOf(2, 0, 7),
            byteArrayOf(1),
            byteArrayOf(1, 0, 7),
        )
        for (raw in unsupported) {
            Files.write(choice(root), raw)
            val store = open(root)
            for (enabled in listOf(false, true)) {
                assertEquals(UNAVAILABLE, store.read())
                assertEquals(SAVE_UNAVAILABLE, store.save(enabled))
                assertArrayEquals(raw, Files.readAllBytes(choice(root)))
                assertEquals(listOf(choice(root)), listFiles(root))
            }
        }
    }


    @Test
    fun orphanWithoutCanonicalIsUnknownAndExplicitSaveRecoversWithoutTouchingOrphan() {
        val root = temp.newFolder().toPath()
        val unrelated = Files.createFile(root.resolve("unrelated.pending"))
        val store = open(root)
        assertEquals(NO_SAVED_CHOICE, store.read())
        val orphan = Files.write(root.resolve("blocked-notice-choice-fixture.pending"), byteArrayOf(1))

        assertEquals(UNAVAILABLE, store.read())
        assertEquals(SAVED, store.save(false))
        assertEquals(DISABLED, open(root).read())
        assertArrayEquals(byteArrayOf(1), Files.readAllBytes(orphan))
        assertTrue(Files.exists(unrelated))
        assertEquals(setOf(choice(root), orphan, unrelated), listFiles(root).toSet())
    }

    @Test
    fun unsupportedAtomicReplacementDoesNotExposeOptOutOrOverwritePriorRecord() {
        val root = temp.newFolder().toPath()
        assertEquals(SAVED, open(root).save(true))
        var fail = true
        val store = BlockedNoticePreferenceStore({ root }) { scratch, target ->
            assertEquals(root, scratch.parent)
            assertEquals(choice(root), target)
            assertArrayEquals(byteArrayOf(1, 0), Files.readAllBytes(scratch))
            if (fail) throw AtomicMoveNotSupportedException(null, null, "synthetic")
            move(scratch, target)
        }

        assertEquals(SAVE_UNAVAILABLE, store.save(false))
        assertEquals(UNAVAILABLE, store.read())
        assertEquals(ENABLED, open(root).read())
        assertEquals(listOf(choice(root)), listFiles(root))

        fail = false
        assertEquals(SAVED, store.save(false))
        assertEquals(DISABLED, store.read())
        assertEquals(DISABLED, open(root).read())
        assertEquals(listOf(choice(root)), listFiles(root))
    }

    @Test
    fun uncertainFirstSaveKeepsThisOwnerUnavailableEvenAfterOwnScratchCleanup() {
        val root = temp.newFolder().toPath()
        val store = BlockedNoticePreferenceStore({ root }) { _, _ -> throw IOException("synthetic interrupted write") }
        assertEquals(NO_SAVED_CHOICE, store.read())
        assertEquals(SAVE_UNAVAILABLE, store.save(false))
        assertEquals(UNAVAILABLE, store.read())
        assertTrue(listFiles(root).isEmpty())
    }

    @Test
    fun postReplaceErrorIsNotReportedAsSuccessOrUsedByTheUncertainOwner() {
        val root = temp.newFolder().toPath()
        assertEquals(SAVED, open(root).save(false))
        val store = BlockedNoticePreferenceStore({ root }) { scratch, target ->
            move(scratch, target)
            throw IOException("synthetic lost write acknowledgement")
        }
        assertEquals(SAVE_UNAVAILABLE, store.save(true))
        assertEquals(UNAVAILABLE, store.read())
        // A fresh reader knows what is actually on disk, not whether the caller received a receipt.
        assertEquals(ENABLED, open(root).read())
        assertEquals(listOf(choice(root)), listFiles(root))
    }

    @Test
    fun nonRegularCanonicalEntryIsNeverOverwrittenOrTreatedAsAbsence() {
        val root = temp.newFolder().toPath()
        val sentinel = Files.createFile(Files.createDirectory(choice(root)).resolve("sentinel"))
        val store = open(root)
        assertEquals(UNAVAILABLE, store.read())
        assertEquals(SAVE_UNAVAILABLE, store.save(false))
        assertEquals(UNAVAILABLE, store.read())
        assertTrue(Files.exists(sentinel))
    }

    @Test
    fun replacementMustConsumeItsScratchBeforeAnExistingMatchingChoiceConfirmsSuccess() {
        val root = temp.newFolder().toPath()
        assertEquals(SAVED, open(root).save(false))
        val store = BlockedNoticePreferenceStore({ root }) { _, _ -> Unit }

        assertEquals(SAVE_UNAVAILABLE, store.save(false))
        assertEquals(UNAVAILABLE, store.read())
        assertEquals(DISABLED, open(root).read())
        assertEquals(listOf(choice(root)), listFiles(root))
    }

    private fun open(path: Path?) = BlockedNoticePreferenceStore({ path })

    private fun choice(root: Path): Path = root.resolve("blocked-notice-choice")

    private fun listFiles(root: Path): List<Path> = Files.newDirectoryStream(root).use { it.toList() }

    private fun move(source: Path, destination: Path) {
        Files.move(source, destination, ATOMIC_MOVE, REPLACE_EXISTING)
    }
}
