package de.dartsiq.dartvision.camera

import android.content.ContentValues
import android.content.Context
import android.net.Uri
import android.os.Environment
import android.provider.MediaStore
import java.io.IOException
import java.io.OutputStream
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/** Anzahl und Größe gespeicherter Fotos. */
data class StoredPhotos(val count: Int, val bytes: Long)

/**
 * Speichert Aufnahmen einer Sitzung unter Documents/DartVision/<Sitzung>/ (per USB sichtbar).
 * Bild und Metadaten (JSON) liegen nebeneinander mit gleichem Namen.
 * Mit [enabled] = false (Release) wird nichts geschrieben.
 */
class CaptureStore(private val context: Context, val enabled: Boolean) {

    val sessionName: String = SimpleDateFormat("yyyyMMdd-HHmmss", Locale.ROOT).format(Date())

    private val relativePath = "${Environment.DIRECTORY_DOCUMENTS}/DartVision/$sessionName/"

    /** Freier Platz dort, wo die Sitzungen liegen. */
    val freeBytes: Long get() = context.getExternalFilesDir(null)?.usableSpace ?: Long.MAX_VALUE

    private val collection get() = MediaStore.Files.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY)

    /** Fotos der App aus allen anderen Sitzungen. */
    private val olderPhotosWhere = "${MediaStore.MediaColumns.RELATIVE_PATH} LIKE ? AND " +
        "${MediaStore.MediaColumns.RELATIVE_PATH} <> ? AND ${MediaStore.MediaColumns.MIME_TYPE} = ?"
    private val olderPhotosArgs = arrayOf("${Environment.DIRECTORY_DOCUMENTS}/DartVision/%", relativePath, "image/jpeg")

    fun olderPhotos(): StoredPhotos {
        val columns = arrayOf(MediaStore.MediaColumns.SIZE)
        context.contentResolver.query(collection, columns, olderPhotosWhere, olderPhotosArgs, null)?.use { rows ->
            var bytes = 0L
            while (rows.moveToNext()) bytes += rows.getLong(0)
            return StoredPhotos(rows.count, bytes)
        }
        return StoredPhotos(0, 0)
    }

    fun deleteOlderPhotos(): Int = context.contentResolver.delete(collection, olderPhotosWhere, olderPhotosArgs)

    fun saveImage(displayName: String, jpeg: ByteArray) {
        if (!enabled) return
        openOutput(create(displayName, "image/jpeg")).use { it.write(jpeg) }
    }

    private fun create(displayName: String, mimeType: String): Uri {
        val values = ContentValues().apply {
            put(MediaStore.MediaColumns.DISPLAY_NAME, displayName)
            put(MediaStore.MediaColumns.MIME_TYPE, mimeType)
            put(MediaStore.MediaColumns.RELATIVE_PATH, relativePath)
        }
        return context.contentResolver.insert(collection, values)
            ?: throw IOException("Datei konnte nicht angelegt werden: $displayName")
    }

    private fun openOutput(uri: Uri): OutputStream =
        context.contentResolver.openOutputStream(uri)
            ?: throw IOException("Datei konnte nicht geöffnet werden: $uri")

    private val replaceable = HashMap<String, Uri>()

    /** Wie [writeText], ersetzt aber bei weiteren Aufrufen den Inhalt derselben Datei. */
    @Synchronized
    fun replaceText(displayName: String, mimeType: String, text: String) {
        if (!enabled) return
        val uri = replaceable.getOrPut(displayName) { create(displayName, mimeType) }
        (context.contentResolver.openOutputStream(uri, "wt") ?: throw IOException("Datei konnte nicht geöffnet werden: $uri"))
            .use { it.write(text.toByteArray(Charsets.UTF_8)) }
    }

    fun writeText(displayName: String, mimeType: String, text: String) {
        if (!enabled) return
        val uri = create(displayName, mimeType)
        openOutput(uri).use { it.write(text.toByteArray(Charsets.UTF_8)) }
    }
}
