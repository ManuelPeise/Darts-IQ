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
    /** Vorschau zum Zeitpunkt der Auslösung (nur Auto-Fotos). */
    val preview: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null,
    /** Richtung „oben“ im Rohbild laut Lagesensor (nur Auto-Fotos). */
    val upInImage: Pair<Double, Double>? = null,
    /** Bei der Auslösung wurde gerade gezogen. */
    val duringPull: Boolean = false,
    /** Seit einer Weile ruhig, obwohl noch „Ziehen“ gilt: entscheiden, wie es weitergeht. */
    val resolvePull: Boolean = false,
    /** Wechselt mit jeder neuen Belichtung; Fotos mit verschiedenem Wert sind verschieden hell. */
    val exposure: Int = 0,
    /** Erstes Foto nach einer neuen Belichtung auf leerer Scheibe. */
    val exposureRenewed: Boolean = false,
    /** Vom Spieler bzw. der App angefordertes Leerbild. */
    val emptyRequested: Boolean = false,
) {
    val name: String get() = "$baseName.jpg"
}
