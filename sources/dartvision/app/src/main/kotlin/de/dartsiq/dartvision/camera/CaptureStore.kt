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

/**
 * Speichert Aufnahmen einer Sitzung unter Documents/DartVision/<Sitzung>/ (per USB sichtbar).
 * Bild und Metadaten (JSON) liegen nebeneinander mit gleichem Namen.
 */
class CaptureStore(private val context: Context) {

    val sessionName: String = SimpleDateFormat("yyyyMMdd-HHmmss", Locale.ROOT).format(Date())

    private val relativePath = "${Environment.DIRECTORY_DOCUMENTS}/DartVision/$sessionName/"

    fun create(displayName: String, mimeType: String): Uri {
        val values = ContentValues().apply {
            put(MediaStore.MediaColumns.DISPLAY_NAME, displayName)
            put(MediaStore.MediaColumns.MIME_TYPE, mimeType)
            put(MediaStore.MediaColumns.RELATIVE_PATH, relativePath)
        }
        val collection = MediaStore.Files.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY)
        return context.contentResolver.insert(collection, values)
            ?: throw IOException("Datei konnte nicht angelegt werden: $displayName")
    }

    fun openOutput(uri: Uri): OutputStream =
        context.contentResolver.openOutputStream(uri)
            ?: throw IOException("Datei konnte nicht geöffnet werden: $uri")

    fun delete(uri: Uri) {
        context.contentResolver.delete(uri, null, null)
    }

    private val replaceable = HashMap<String, Uri>()

    /** Wie [writeText], ersetzt aber bei weiteren Aufrufen den Inhalt derselben Datei. */
    @Synchronized
    fun replaceText(displayName: String, mimeType: String, text: String) {
        val uri = replaceable.getOrPut(displayName) { create(displayName, mimeType) }
        (context.contentResolver.openOutputStream(uri, "wt") ?: throw IOException("Datei konnte nicht geöffnet werden: $uri"))
            .use { it.write(text.toByteArray(Charsets.UTF_8)) }
    }

    fun writeText(displayName: String, mimeType: String, text: String) {
        val uri = create(displayName, mimeType)
        openOutput(uri).use { it.write(text.toByteArray(Charsets.UTF_8)) }
    }
}
