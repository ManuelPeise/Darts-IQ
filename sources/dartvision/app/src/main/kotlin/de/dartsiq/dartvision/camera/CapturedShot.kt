package de.dartsiq.dartvision.camera

/** Gespeichertes Foto mit JPEG-Daten im Speicher, für die Wurferkennung. */
class CapturedShot(
    /** Dateiname ohne Endung, z. B. „img_0012“. */
    val baseName: String,
    val jpeg: ByteArray,
    /** Auto-Foto: Scheibe als leer erkannt (null, wenn kein Leerbild zum Vergleich vorlag). */
    val boardEmpty: Boolean?,
    val isCalibration: Boolean,
    /** Zeitmessung (nur Auto-Fotos), wird in der Wurferkennung fortgeschrieben. */
    val timing: de.dartsiq.dartvision.detection.ThrowTiming? = null,
) {
    val name: String get() = "$baseName.jpg"
}
