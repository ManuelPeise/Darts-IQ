package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.geometry.ResidualStats
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.math.cos
import kotlin.math.sin

class BoardVisibilityTest {

    /** Seitliche Kamera auf ein 4080×3060-Bild, Bull bei (cx, cy). */
    private fun calibration(
        yawDeg: Double = 40.0,
        distanceMm: Double = 700.0,
        cx: Double = 2040.0,
        cy: Double = 1530.0,
        rings: Int = 650,
        wires: Int = 360,
    ): BoardCalibration {
        val b = Math.toRadians(yawDeg)
        val f = 3300.0
        val m = Homography(doubleArrayOf(cos(b), 0.0, 0.0, 0.0, -1.0, 0.0, -sin(b), 0.0, distanceMm))
        val k = Homography(doubleArrayOf(f, 0.0, cx, 0.0, f, cy, 0.0, 0.0, 1.0))
        val imageFromBoard = k * m
        return BoardCalibration(
            boardFromImage = imageFromBoard.inverse(),
            profile = BoardProfile.NOMINAL,
            rings = ResidualStats(rings, 0.3, 1.0),
            wires = ResidualStats(wires, 0.4, 1.5),
            colorAgreement = 20,
            upAlignment = 1.0,
            bullImage = imageFromBoard.map(Point2.ORIGIN),
            imageWidth = 4080,
            imageHeight = 3060,
        )
    }

    @Test
    fun currentSetupHasNoWarnings() {
        val r = BoardVisibility.assess(calibration())
        assertTrue(r.isGood, "Warnungen: ${r.warnings}")
        assertTrue(r.minPxPerMm in 2.5..4.0, "px/mm ${r.minPxPerMm}")
        assertEquals(0.77, r.aspect, 0.05)
    }

    @Test
    fun farAwayBoardWarns() {
        val r = BoardVisibility.assess(calibration(distanceMm = 1600.0))
        assertTrue(r.minPxPerMm < BoardVisibility.MIN_PX_PER_MM)
        assertTrue(r.warnings.any { it.contains("zu weit") }, "Warnungen: ${r.warnings}")
    }

    @Test
    fun boardPartlyOutsideWarns() {
        val r = BoardVisibility.assess(calibration(cx = 300.0))
        assertFalse(r.fullyInImage)
        assertTrue(r.warnings.any { it.contains("nicht vollständig") })
    }

    @Test
    fun steepAngleWarns() {
        val r = BoardVisibility.assess(calibration(yawDeg = 62.0))
        assertTrue(r.aspect < BoardVisibility.MIN_ASPECT)
        assertTrue(r.warnings.any { it.contains("Blickwinkel") })
    }

    @Test
    fun occludedBoardWarns() {
        val r = BoardVisibility.assess(calibration(rings = 300, wires = 150))
        assertTrue(r.warnings.any { it.contains("nur teilweise erkannt") })
    }
}
