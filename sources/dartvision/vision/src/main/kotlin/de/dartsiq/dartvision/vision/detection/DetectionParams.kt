package de.dartsiq.dartvision.vision.detection

import kotlin.math.roundToInt

/** Grenzwerte der Erkennung – wie tools/detect_reference.py (an den Sitzungen vom 14.12.2026 eingestellt). */
data class DetectionParams(
    val diffThreshold: Int = 25,
    val minArea: Int = 400,
    val axisCorridorPx: Double = 60.0,
    /** px: Sicherheitsrand um bereits steckende Darts (Verfahren „nur Neues gegenüber dem Leerbild“). */
    val oldDartMarginPx: Int = 6,
    /** px: Länge des Endstücks, aus dem die tatsächliche Dartrichtung bestimmt wird. */
    val localAxisLengthPx: Double = 120.0,
    /** Grad: größte erlaubte Abweichung der gemessenen von der senkrechten Dartrichtung. */
    val maxAxisDeviationDeg: Double = 35.0,
    /** Schritte, in denen der Korridor am Schaft ausgerichtet wird (0 = aus); der Anker liegt sonst oft im Flight. */
    val shaftFitIterations: Int = 4,
    /** px Lücke entlang der Achse, vor der eine kleine Gruppe am vorderen Ende verworfen wird (Schatten, Spiegelung) … */
    val gapTrimPx: Double = 20.0,
    /** … wenn sie höchstens so viele Pixel … */
    val gapTrimMinPx: Int = 300,
    /** … bzw. diesen Anteil des Bereichs umfasst. */
    val gapTrimFraction: Double = 0.02,
    /** mm: Höchstlänge der Spitze (senkrecht zur Scheibe), über die Kameralage in Pixel umgerechnet. */
    val maxTipMm: Double = 40.0,
    /** px: kürzer gefundene Spitze gilt als nicht sichtbar … */
    val minTipPx: Int = 4,
    /** … außer das Ende des Bereichs ist selbst schon eine schmale Linie. */
    val tipRidgeEnd: Double = 8.0,
    val ridgeMin: Double = 4.0,
    val ridgeRel: Double = 0.2,
    val ridgeGapPx: Int = 6,
    val wireContrast: Double = 15.0,
    /** mm: Unsicherheit, wenn der Draht im Bild gemessen wurde. */
    val uncertaintyMeasuredMm: Double = 0.7,
    /** mm: Unsicherheit, wenn der Draht nur aus der Kalibrierung bekannt ist. */
    val uncertaintyCalibrationMm: Double = 2.0,
    /** px: beide Verfahren gelten als einig, wenn ihre Spitzen höchstens so weit auseinanderliegen. */
    val agreePx: Double = 15.0,
    /** Spitzen-Modell: darunter ist die Wärmekarte nicht eindeutig genug. */
    val modelConfidenceMin: Double = 0.12,
    /** px: Modell-Spitze höchstens so weit seitlich der Dartachse … */
    val modelMaxLateralPx: Double = 12.0,
    /** … und höchstens so weit (mm senkrecht zur Scheibe) vor dem Barrel-Ende. */
    val modelMaxAlongMm: Double = 45.0,
    /**
     * Entnahme (Darts gezogen statt geworfen): „nur Neues“ findet nichts und der veränderte Bereich ist nachher dem
     * Leerbild viel ähnlicher als vorher (Verhältnis der mittleren Abweichung zum Leerbild nachher/vorher unter
     * diesem Wert). 18.12.2026, alle Sitzungen: Entnahmen 0,04–0,33, echte Würfe ohne „nur Neues“ ≥ 0,99.
     */
    val removalRatioMax: Double = 0.6,
) {
    /** Grenzen für eine Scheibe, die mit [pxPerMm] im Bild ist ([BoardScale]). */
    fun forResolution(pxPerMm: Double): DetectionParams {
        val f = BoardScale.factor(pxPerMm)
        if (f == 1.0) return this
        return copy(
            minArea = (minArea * f * f).roundToInt(),
            axisCorridorPx = axisCorridorPx * f,
            localAxisLengthPx = localAxisLengthPx * f,
            gapTrimPx = gapTrimPx * f,
            gapTrimMinPx = (gapTrimMinPx * f * f).roundToInt(),
            agreePx = agreePx * f,
        )
    }
}
