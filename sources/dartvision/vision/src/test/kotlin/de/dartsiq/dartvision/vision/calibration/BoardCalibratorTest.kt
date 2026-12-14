package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.math.cos
import kotlin.math.sin

class BoardCalibratorTest {

    private val width = 1500
    private val height = 1400

    /** Seitliche Kamera, ca. 3,3 px/mm, wahlweise um [rollDeg] im Bild gedreht. */
    private fun camera(yawDeg: Double, rollDeg: Double = 0.0): Homography {
        val b = Math.toRadians(yawDeg)
        val f = 1100.0
        val d = 950.0 / 3.0
        val m = doubleArrayOf(cos(b), 0.0, 5.0, 0.0, -1.0, 8.0, -sin(b), 0.0, d)
        val k = doubleArrayOf(f, 0.0, width / 2.0, 0.0, f, height / 2.0, 0.0, 0.0, 1.0)
        val base = Homography(k) * Homography(m)
        val r = Math.toRadians(rollDeg)
        val cx = width / 2.0; val cy = height / 2.0
        val roll = Homography(doubleArrayOf(cos(r), -sin(r), cx - cos(r) * cx + sin(r) * cy, sin(r), cos(r), cy - sin(r) * cx - cos(r) * cy, 0.0, 0.0, 1.0))
        return roll * base
    }

    private fun maxError(result: BoardCalibration, truth: Homography): Double {
        var worst = 0.0
        for (r in listOf(20.0, 60.0, 100.0, 140.0, 168.0)) for (k in 0 until 36) {
            val a = Math.toRadians(k * 10.0)
            val p = Point2(r * cos(a), r * sin(a))
            worst = maxOf(worst, result.boardFromImage.map(truth.map(p)).distanceTo(p))
        }
        return worst
    }

    private fun run(truth: Homography, up: Point2, profile: BoardProfile = BoardProfile.NOMINAL): BoardCalibration {
        val bgr = SyntheticBoardRenderer.render(width, height, truth, profile)
        val image = BoardImage.fromBgr(bgr, width, height)
        return BoardCalibrator().calibrate(image, SyntheticBoardRenderer.coarseFor(truth), up)
    }

    @Test
    fun calibratesSideViewWithin02mm() {
        val truth = camera(40.0)
        val result = run(truth, Point2(0.0, -1.0))
        val err = maxError(result, truth)
        assertTrue(err < 0.2, "Fehler $err mm")
        assertEquals(20, result.colorAgreement)
        assertTrue(result.isAcceptable, "nicht abgenommen: $result")
    }

    @Test
    fun findsTwentyWhenCameraIsRolled() {
        // Kamera um 90° gedreht: 20 liegt im Bild links, Lagesensor meldet „oben = links“
        val truth = camera(40.0, rollDeg = -90.0)
        val result = run(truth, Point2(-1.0, 0.0))
        assertTrue(maxError(result, truth) < 0.2, "Fehler ${maxError(result, truth)} mm")
        assertEquals(20, result.colorAgreement)
    }

    @Test
    fun wrongUpHintIsVisibleInAlignment() {
        // Hinweis zeigt nach unten: Farben passen weiterhin (180° = 10 Sektoren), Ausrichtung meldet den Widerspruch nicht als gut
        val truth = camera(40.0)
        val result = run(truth, Point2(0.0, 1.0))
        assertTrue(result.upAlignment > 0.5)
        // die gewählte Lösung folgt dem (falschen) Hinweis → 20 liegt dann unten; daher ist der Lagesensor Pflicht
        assertTrue(maxError(result, truth) > 100.0)
    }

    @Test
    fun measuresNonStandardTriplePosition() {
        val profile = BoardProfile(tripleCenterMm = 101.6)
        val truth = camera(35.0)
        val result = run(truth, Point2(0.0, -1.0), profile)
        assertEquals(101.6, result.profile.tripleCenterMm, 0.3)
        assertTrue(maxError(result, truth) < 0.25, "Fehler ${maxError(result, truth)} mm")
    }

    @Test
    fun hsvMatchesOpenCvConvention() {
        // Reines Rot, Grün, Blau, Grau
        assertEquals((0 shl 16) or (255 shl 8) or 255, ColorSpace.hsv(255, 0, 0))
        assertEquals((60 shl 16) or (255 shl 8) or 255, ColorSpace.hsv(0, 255, 0))
        assertEquals((120 shl 16) or (255 shl 8) or 255, ColorSpace.hsv(0, 0, 255))
        assertEquals(128, ColorSpace.hsv(128, 128, 128) and 0xFF)
    }
}
