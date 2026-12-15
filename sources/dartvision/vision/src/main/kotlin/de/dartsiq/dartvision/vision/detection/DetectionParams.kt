package de.dartsiq.dartvision.vision.detection

/** Grenzwerte der Erkennung – vorläufig, an Sitzung 20261214-140322 eingestellt (wie tools/detect_reference.py). */
data class DetectionParams(
    val diffThreshold: Int = 25,
    val minArea: Int = 400,
    val axisCorridorPx: Double = 60.0,
    val maxTipExtensionPx: Int = 45,
    val ridgeMin: Double = 4.0,
    val ridgeRel: Double = 0.2,
    val ridgeGapPx: Int = 6,
    val wireContrast: Double = 15.0,
    /** mm: Unsicherheit, wenn der Draht im Bild gemessen wurde. */
    val uncertaintyMeasuredMm: Double = 0.7,
    /** mm: Unsicherheit, wenn der Draht nur aus der Kalibrierung bekannt ist. */
    val uncertaintyCalibrationMm: Double = 2.0,
)
