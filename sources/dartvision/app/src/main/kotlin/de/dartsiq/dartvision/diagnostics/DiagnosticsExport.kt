package de.dartsiq.dartvision.diagnostics

import android.content.ContentValues
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Environment
import android.provider.MediaStore
import java.io.IOException
import java.time.LocalDateTime
import java.time.format.DateTimeFormatter
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

/**
 * Packt Protokoll und Geräteangaben in eine ZIP-Datei unter Download/DartMetrics-Vision, ohne Bilder.
 * Der Download-Ordner braucht weder eine Berechtigung noch einen FileProvider und ist auch per USB erreichbar.
 */
object DiagnosticsExport {
    fun create(context: Context, info: List<String>): Uri {
        val name = "DartMetrics-Vision_${LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyyyMMdd-HHmmss"))}.zip"
        val values = ContentValues().apply {
            put(MediaStore.MediaColumns.DISPLAY_NAME, name)
            put(MediaStore.MediaColumns.MIME_TYPE, MIME_TYPE)
            put(MediaStore.MediaColumns.RELATIVE_PATH, "${Environment.DIRECTORY_DOWNLOADS}/DartMetrics-Vision")
        }
        val resolver = context.contentResolver
        val uri = resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values) ?: throw IOException("$name konnte nicht angelegt werden")
        val out = resolver.openOutputStream(uri) ?: throw IOException("$name konnte nicht geöffnet werden")
        ZipOutputStream(out).use { zip ->
            zip.putNextEntry(ZipEntry("info.txt"))
            val device = listOf("Gerät: ${Build.MANUFACTURER} ${Build.MODEL}", "Android: ${Build.VERSION.RELEASE} (API ${Build.VERSION.SDK_INT})")
            zip.write((info + device).joinToString("\r\n", postfix = "\r\n").toByteArray(Charsets.UTF_8))
            zip.closeEntry()
            for (file in AppLog.files()) {
                zip.putNextEntry(ZipEntry(file.name))
                file.inputStream().use { it.copyTo(zip) }
                zip.closeEntry()
            }
        }
        return uri
    }

    /** Teilen-Menü für die erzeugte Datei. */
    fun shareIntent(uri: Uri): Intent = Intent.createChooser(
        Intent(Intent.ACTION_SEND).setType(MIME_TYPE).putExtra(Intent.EXTRA_STREAM, uri).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION),
        "Diagnose teilen",
    )

    private const val MIME_TYPE = "application/zip"
}
