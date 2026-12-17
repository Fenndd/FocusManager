package com.focusmanager.android.notifications

import androidx.annotation.WorkerThread
import java.io.IOException
import java.nio.ByteBuffer
import java.nio.channels.FileChannel
import java.nio.file.DirectoryIteratorException
import java.nio.file.Files
import java.nio.file.LinkOption.NOFOLLOW_LINKS
import java.nio.file.NoSuchFileException
import java.nio.file.Path
import java.nio.file.StandardCopyOption.ATOMIC_MOVE
import java.nio.file.StandardCopyOption.REPLACE_EXISTING
import java.nio.file.StandardOpenOption.READ
import java.nio.file.StandardOpenOption.WRITE
import java.nio.file.attribute.BasicFileAttributes

internal enum class BlockedNoticeSaveResult { SAVED, UNAVAILABLE }

/**
 * E8 choice only, disconnected from notifications and consent. The single process owner must
 * supply the existing app-private noBackupFilesDir with trusted ancestors, or null if its
 * location is unavailable. Tests supply an isolated directory. Entry checks do not protect
 * against a caller providing or replacing a hostile ancestor. No directories or fallbacks.
 */
internal class BlockedNoticePreferenceStore(
    private val privateDirectory: () -> Path?,
    private val atomicReplace: (Path, Path) -> Unit = ::replaceAtomically,
) {
    private var unconfirmedWrite = false

    @WorkerThread
    @Synchronized
    fun read(): BlockedNoticeSetting {
        if (unconfirmedWrite) return BlockedNoticeSetting.UNAVAILABLE
        return storageOr(BlockedNoticeSetting.UNAVAILABLE) {
            val directory = requireDirectory(privateDirectory())
            val destination = directory.resolve(FILE_NAME)
            val snapshot = attributesIfPresent(destination)
            if (snapshot != null) {
                readRecord(destination, snapshot)
            } else {
                // A failed/interrupted first write with residual scratch is not a known default.
                Files.newDirectoryStream(directory, "$TEMP_PREFIX*$TEMP_SUFFIX").use { entries ->
                    if (entries.iterator().hasNext()) BlockedNoticeSetting.UNAVAILABLE
                    else BlockedNoticeSetting.NO_SAVED_CHOICE
                }
            }
        }
    }

    @WorkerThread
    @Synchronized
    fun save(enabled: Boolean): BlockedNoticeSaveResult {
        // Do not expose a previously readable on/default when a requested opt-out failed,
        // or a possibly applied on after an indeterminate failure. Only explicit retry clears this.
        unconfirmedWrite = true
        val expected = if (enabled) BlockedNoticeSetting.ENABLED else BlockedNoticeSetting.DISABLED
        val confirmed = storageOr(false) {
            val directory = requireDirectory(privateDirectory())
            val destination = directory.resolve(FILE_NAME)
            val previous = attributesIfPresent(destination)
            // Repair an invalid flag only when version and exact length establish this schema.
            // Unknown versions, formats and lengths may belong to another version of the app.
            if (previous != null && readV1Flag(destination, previous) == null) return@storageOr false

            val scratch = Files.createTempFile(directory, TEMP_PREFIX, TEMP_SUFFIX)
            try {
                FileChannel.open(scratch, WRITE, NOFOLLOW_LINKS).use { channel ->
                    val record = ByteBuffer.wrap(byteArrayOf(FORMAT_VERSION.toByte(), if (enabled) 1 else 0))
                    while (record.hasRemaining()) {
                        if (channel.write(record) <= 0) throw IOException("Incomplete preference write")
                    }
                    channel.force(true)
                }
                atomicReplace(scratch, destination)
                attributesIfPresent(scratch) == null && readRecord(destination, attributes(destination)) == expected
            } finally {
                // Only this attempt's newly created sibling is ours to clean up.
                storageOr(Unit) {
                    Files.deleteIfExists(scratch)
                    Unit
                }
            }
        }
        if (!confirmed) return BlockedNoticeSaveResult.UNAVAILABLE
        unconfirmedWrite = false
        return BlockedNoticeSaveResult.SAVED
    }

    private fun readRecord(path: Path, entry: BasicFileAttributes): BlockedNoticeSetting =
        when (readV1Flag(path, entry)) {
            0 -> BlockedNoticeSetting.DISABLED
            1 -> BlockedNoticeSetting.ENABLED
            else -> BlockedNoticeSetting.UNAVAILABLE
        }

    private fun readV1Flag(path: Path, entry: BasicFileAttributes): Int? {
        if (!entry.isRegularFile || entry.size() != RECORD_BYTES) return null
        return Files.newInputStream(path, READ, NOFOLLOW_LINKS).use { input ->
            if (input.read() != FORMAT_VERSION) return@use null
            val flag = input.read()
            if (flag < 0 || input.read() != -1) null else flag
        }
    }

    private fun requireDirectory(path: Path?): Path {
        if (path == null || !path.isAbsolute || !attributes(path).isDirectory) throw IOException("Preference directory unavailable")
        return path
    }

    private fun attributes(path: Path): BasicFileAttributes =
        Files.readAttributes(path, BasicFileAttributes::class.java, NOFOLLOW_LINKS)

    private fun attributesIfPresent(path: Path): BasicFileAttributes? = try {
        attributes(path)
    } catch (_: NoSuchFileException) {
        null
    }

    private inline fun <T> storageOr(unavailable: T, action: () -> T): T = try {
        action()
    } catch (_: IOException) {
        unavailable
    } catch (_: DirectoryIteratorException) {
        unavailable
    } catch (_: SecurityException) {
        unavailable
    } catch (_: UnsupportedOperationException) {
        unavailable
    }

    private companion object {
        const val FILE_NAME = "blocked-notice-choice"
        const val TEMP_PREFIX = "blocked-notice-choice-"
        const val TEMP_SUFFIX = ".pending"
        const val FORMAT_VERSION = 1
        const val RECORD_BYTES = 2L

        fun replaceAtomically(source: Path, destination: Path) {
            Files.move(source, destination, ATOMIC_MOVE, REPLACE_EXISTING)
        }
    }
}
