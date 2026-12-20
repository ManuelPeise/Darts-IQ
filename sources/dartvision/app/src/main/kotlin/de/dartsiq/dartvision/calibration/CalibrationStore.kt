package de.dartsiq.dartvision.calibration

import android.content.Context
import android.graphics.Bitmap
import de.dartsiq.dartvision.diagnostics.AppLog
import org.json.JSONObject
import java.io.File

/**
 * Speichert die aktive Kalibrierung im App-Speicher (calibration/calibration.json, mit [storePreview] auch preview.jpg).
 * Es gibt genau eine aktive Kalibrierung; Room folgt mit Spielern und Wurfhistorie (Phase 5).
 */
class CalibrationStore(context: Context, private val storePreview: Boolean) {
    private val dir = File(context.filesDir, "calibration").apply { mkdirs() }
    private val jsonFile = File(dir, "calibration.json")
    private val previewFile = File(dir, "preview.jpg")

    fun load(): StoredCalibration? = try {
        if (jsonFile.exists()) StoredCalibration.fromJson(JSONObject(jsonFile.readText())) else null
    } catch (e: Exception) {
        AppLog.w("Kalibrierung konnte nicht geladen werden", e)
        null
    }

    fun save(calibration: StoredCalibration, preview: Bitmap) {
        // Erst in temporäre Datei schreiben, dann umbenennen: keine halb geschriebene Kalibrierung
        val tmp = File(dir, "calibration.json.tmp")
        tmp.writeText(calibration.toJson().toString(2))
        if (!tmp.renameTo(jsonFile)) {
            jsonFile.delete()
            tmp.renameTo(jsonFile)
        }
        if (!storePreview) {
            previewFile.delete() // Rest einer früheren Version
            return
        }
        previewFile.outputStream().use { preview.compress(Bitmap.CompressFormat.JPEG, 85, it) }
    }

    fun clear() {
        jsonFile.delete()
        previewFile.delete()
    }
}
