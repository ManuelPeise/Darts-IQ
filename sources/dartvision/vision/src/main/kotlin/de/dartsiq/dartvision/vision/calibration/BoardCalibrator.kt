package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardCalibrationFit
import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.BoardObservation
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.geometry.ResidualStats
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin
import kotlin.math.sqrt

/** Ergebnis einer automatischen Kalibrierung. */
data class BoardCalibration(
    /** Bild (Pixel, Sensor-Ausrichtung) → Scheibe (mm, Bull = 0, 20 oben). */
    val boardFromImage: Homography,
    val profile: BoardProfile,
    val rings: ResidualStats,
    val wires: ResidualStats,
    /** Wie viele der 20 Double-Felder die erwartete Farbe haben (20 = rot, dann abwechselnd). */
    val colorAgreement: Int,
    /** Übereinstimmung der 20-Richtung mit „oben“ laut Lagesensor (1 = genau, 0 = senkrecht dazu). */
    val upAlignment: Double,
    val bullImage: Point2,
    val imageWidth: Int,
    val imageHeight: Int,
) {
    /** Vorläufige Abnahmegrenzen, werden mit weiteren Testbildern festgelegt. */
    val isAcceptable: Boolean
        get() = colorAgreement >= 18 && upAlignment > 0.5 && rings.count >= 300 && rings.rmsMm <= 0.6 &&
            wires.count >= 200 && wires.rmsMm <= 0.8

    /** Grund, warum [isAcceptable] nicht erfüllt ist (für die Anzeige), sonst null. */
    val rejectionReason: String?
        get() = when {
            isAcceptable -> null
            colorAgreement < 18 || upAlignment <= 0.5 -> "Lage der Felder nicht eindeutig"
            rings.count < 300 -> "zu wenige Punkte an den Ringen gefunden"
            rings.rmsMm > 0.6 -> "Ringe passen nicht genau"
            wires.count < 200 -> "zu wenige Punkte an den Drähten gefunden"
            else -> "Drähte passen nicht genau"
        }
}

class CalibrationException(message: String) : Exception(message)

/**
 * Automatische Board-Kalibrierung (Umsetzung von tools/calibrate_reference.py):
 * Bandmitten von Triple und Double, Outer Bull und Drähte messen, robust anpassen,
 * Triple-Lage der Scheibe mitmessen und die Drehung über Farben und „oben“ festlegen.
 */
class BoardCalibrator(
    private val fit: BoardCalibrationFit = BoardCalibrationFit(huberDeltaMm = 1.0),
) {

    /**
     * Die Grobsuche kennt keine Perspektive, ihr Startwert kann am Double-Ring über 15 mm danebenliegen. Reicht der
     * erste Suchbereich nicht, bleibt die Anpassung in einer falschen Lösung hängen; dann wird mit größerem Bereich
     * wiederholt. Der kleine Bereich bleibt die erste Wahl, damit gelungene Kalibrierungen unverändert bleiben
     * (Vergleich 19.12.2026 an 77 Kalibrierfotos).
     */
    fun calibrate(image: BoardImage, coarse: CoarseBoardEstimate, upInImage: Point2): BoardCalibration {
        var first: BoardCalibration? = null
        var error: CalibrationException? = null
        for (searchMm in FIRST_SEARCH_MM) {
            try {
                val c = calibrate(image, coarse, upInImage, searchMm)
                if (c.isAcceptable) return c
                if (first == null) first = c
            } catch (e: CalibrationException) {
                if (error == null) error = e
            }
        }
        return first ?: throw error!!
    }

    private fun calibrate(
        image: BoardImage,
        coarse: CoarseBoardEstimate,
        upInImage: Point2,
        firstSearchMm: Double,
    ): BoardCalibration {
        val sampler = EdgeSampler(image)
        val nominal = BoardProfile.NOMINAL
        var g = coarse.initialBoardFromImage()
        var bull = coarse.bull
        var tripleCenter = nominal.tripleCenterMm
        val doubleCenter = nominal.doubleCenterMm
        var rings: List<RingSample> = emptyList()
        var wires: List<WireSample> = emptyList()
        var residuals = DoubleArray(0)

        for (it in 0 until 5) {
            rings = sampler.ringSamples(g, tripleCenter, doubleCenter, searchMm = if (it == 0) firstSearchMm else 3.0)
            wires = if (it > 0) sampler.wireSamples(g, if (it == 1) 4.0 else 1.5) else emptyList()
            if (rings.size < 50) throw CalibrationException("Zu wenige Ringkanten gefunden (${rings.size})")

            val obs = ArrayList<BoardObservation>(rings.size + wires.size + 1)
            rings.forEach {
                obs += BoardObservation.OnRing(it.image, it.radiusMm, if (it.kind == RingKind.OUTER_BULL) 0.3 else 1.0)
            }
            wires.forEach { obs += BoardObservation.OnWire(it.image, it.wireIndex) }
            obs += BoardObservation.AtPoint(bull, Point2.ORIGIN, weight = 5.0)

            val result = fit.fit(obs, g)
            g = result.boardFromImage
            residuals = result.residualsMm
            bull = result.imageFromBoard.map(Point2.ORIGIN)

            if (it == 0) {
                // Drehung bis auf einen Sektor festlegen, damit die Drahtsuche (±4°) greift
                val delta = sampler.wireRotationOffset(g)
                g = (rotation(-delta) * g).normalized()
            }
            if (it >= 1) {
                val tri = rings.filter { r -> r.kind == RingKind.TRIPLE }.map { r -> g.map(r.image).length }
                val dbl = rings.filter { r -> r.kind == RingKind.DOUBLE }.map { r -> g.map(r.image).length }
                if (tri.isNotEmpty() && dbl.isNotEmpty()) {
                    tripleCenter = median(tri) * doubleCenter / median(dbl)
                }
            }
        }

        val (oriented, agree, align) = orient(image, g, upInImage)
        val ringRes = rings.indices.filter { rings[it].kind != RingKind.OUTER_BULL }.map { residuals[it] }
        val wireRes = wires.indices.map { residuals[rings.size + it] }
        val profile = BoardProfile(
            tripleCenterMm = tripleCenter,
            tripleWidthMm = median(rings.filter { it.kind == RingKind.TRIPLE }.map { it.widthMm }),
            doubleCenterMm = doubleCenter,
            doubleWidthMm = median(rings.filter { it.kind == RingKind.DOUBLE }.map { it.widthMm }),
        )
        return BoardCalibration(
            boardFromImage = oriented,
            profile = profile,
            rings = ResidualStats.of(ringRes),
            wires = ResidualStats.of(wireRes),
            colorAgreement = agree,
            upAlignment = align,
            bullImage = oriented.inverse().map(Point2.ORIGIN),
            imageWidth = image.width,
            imageHeight = image.height,
        )
    }

    /** Drehung um Vielfache von 18°: Farben der Doubles (20 = rot) und Richtung „oben“. */
    private fun orient(image: BoardImage, g: Homography, up: Point2): Triple<Homography, Int, Double> {
        val upLen = up.length
        val upN = if (upLen > 0) up * (1.0 / upLen) else Point2(0.0, -1.0)
        var best: Triple<Homography, Int, Double>? = null
        for (m in 0 until 20) {
            val gm = (rotation(m * BoardDimensions.SECTOR_ANGLE) * g).normalized()
            val hm = gm.inverse()
            var agree = 0
            for (i in 0 until 20) {
                val a = PI / 2 - i * BoardDimensions.SECTOR_ANGLE
                val p = hm.map(Point2(166 * cos(a), 166 * sin(a)))
                val isRed = image.sample(image.red, p.x, p.y) > image.sample(image.green, p.x, p.y)
                if (isRed == (i % 2 == 0)) agree++
            }
            val c0 = hm.map(Point2.ORIGIN)
            val c1 = hm.map(Point2(0.0, 50.0))
            val v = c1 - c0
            val align = (v.x * upN.x + v.y * upN.y) / v.length
            val cur = best
            if (cur == null || agree > cur.second || (agree == cur.second && align > cur.third)) best = Triple(gm, agree, align)
        }
        return best!!
    }

    private fun rotation(phi: Double) =
        Homography(doubleArrayOf(cos(phi), -sin(phi), 0.0, sin(phi), cos(phi), 0.0, 0.0, 0.0, 1.0))

    private fun median(values: List<Double>): Double {
        if (values.isEmpty()) return 0.0
        val s = values.sorted()
        val n = s.size
        return if (n % 2 == 1) s[n / 2] else 0.5 * (s[n / 2 - 1] + s[n / 2])
    }

    private companion object {
        /** mm: Suchbereich der Ringe im ersten Durchlauf, nacheinander bis zur gültigen Kalibrierung. */
        val FIRST_SEARCH_MM = doubleArrayOf(6.0, 10.0, 14.0)
    }
}
