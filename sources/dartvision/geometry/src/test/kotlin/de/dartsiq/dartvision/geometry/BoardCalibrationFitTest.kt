package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import java.util.Random
import kotlin.math.cos
import kotlin.math.sin

class BoardCalibrationFitTest {

    private fun observations(
        imageFromBoard: Homography,
        noisePx: Double = 0.0,
        outlierFraction: Double = 0.0,
        seed: Long = 1,
    ): List<BoardObservation> {
        val rnd = Random(seed)
        fun img(b: Point2): Point2 {
            var p = imageFromBoard.map(b) + Point2(rnd.nextGaussian() * noisePx, rnd.nextGaussian() * noisePx)
            if (rnd.nextDouble() < outlierFraction) p += Point2(rnd.nextGaussian() * 40, rnd.nextGaussian() * 40)
            return p
        }
        val list = ArrayList<BoardObservation>()
        for (r in BoardDimensions.RING_RADII) {
            val n = if (r < 20) 24 else 90
            for (i in 0 until n) {
                val a = 2 * Math.PI * i / n
                list += BoardObservation.OnRing(img(Point2(r * cos(a), r * sin(a))), r)
            }
        }
        for (w in 0 until 20) {
            val a = BoardDimensions.wireAngle(w)
            var r = 25.0
            while (r <= 160.0) {
                list += BoardObservation.OnWire(img(Point2(r * cos(a), r * sin(a))), w)
                r += 15.0
            }
        }
        list += BoardObservation.AtPoint(img(Point2.ORIGIN), Point2.ORIGIN, weight = 5.0)
        return list
    }

    /** Grober Startwert wie aus einer ungenauen Vorerkennung: 4 Punkte um ~15 px verschoben. */
    private fun roughStart(imageFromBoard: Homography): Homography {
        val board = listOf(Point2(0.0, 170.0), Point2(170.0, 0.0), Point2(0.0, -170.0), Point2(-170.0, 0.0))
        val shifts = listOf(Point2(12.0, -9.0), Point2(-15.0, 6.0), Point2(8.0, 14.0), Point2(-6.0, -13.0))
        val image = board.indices.map { imageFromBoard.map(board[it]) + shifts[it] }
        return Homography.fromPoints(image, board)
    }

    /** Größte Abweichung (mm) über ein Raster auf der ganzen Scheibe. */
    private fun maxBoardError(result: CalibrationFitResult, truthImageFromBoard: Homography): Double {
        var worst = 0.0
        var x = -170.0
        while (x <= 170.0) {
            var y = -170.0
            while (y <= 170.0) {
                val b = Point2(x, y)
                if (b.length <= 170.0) {
                    val back = result.boardFromImage.map(truthImageFromBoard.map(b))
                    worst = maxOf(worst, back.distanceTo(b))
                }
                y += 5.0
            }
            x += 5.0
        }
        return worst
    }

    @Test
    fun recoversExactGeometryWithoutNoise() {
        val truth = SyntheticCamera.imageFromBoard(yawDegrees = 40.0)
        val result = BoardCalibrationFit().fit(observations(truth), roughStart(truth))
        assertTrue(result.converged)
        assertTrue(maxBoardError(result, truth) < 0.01, "Fehler ${maxBoardError(result, truth)} mm")
        assertTrue(result.rings.rmsMm < 0.001)
        assertTrue(result.wires.rmsMm < 0.001)
    }

    @Test
    fun steepViewAngleAlsoWorks() {
        val truth = SyntheticCamera.imageFromBoard(yawDegrees = 55.0)
        val result = BoardCalibrationFit().fit(observations(truth), roughStart(truth))
        assertTrue(maxBoardError(result, truth) < 0.01, "Fehler ${maxBoardError(result, truth)} mm")
    }

    @Test
    fun pixelNoiseStaysBelowHalfMillimetre() {
        val truth = SyntheticCamera.imageFromBoard(yawDegrees = 40.0)
        val result = BoardCalibrationFit().fit(observations(truth, noisePx = 0.7), roughStart(truth))
        val err = maxBoardError(result, truth)
        assertTrue(err < 0.5, "Fehler $err mm")
        // 0,7 px entsprechen bei ~3,3 px/mm etwa 0,2–0,3 mm
        assertTrue(result.rings.rmsMm in 0.05..0.5, "RMS Ringe ${result.rings.rmsMm}")
    }

    @Test
    fun robustAgainstOutliers() {
        val truth = SyntheticCamera.imageFromBoard(yawDegrees = 40.0)
        val result = BoardCalibrationFit().fit(observations(truth, noisePx = 0.5, outlierFraction = 0.05, seed = 3), roughStart(truth))
        val err = maxBoardError(result, truth)
        assertTrue(err < 0.6, "Fehler $err mm")
        assertTrue(result.outlierFraction > 0.03)
    }

    @Test
    fun transformGivesCorrectSector() {
        val truth = SyntheticCamera.imageFromBoard(yawDegrees = 40.0)
        val result = BoardCalibrationFit().fit(observations(truth), roughStart(truth))
        val transform = BoardTransform(result.boardFromImage)
        for (i in 0 until 20) {
            val a = BoardDimensions.sectorCenterAngle(i)
            val boardPoint = Point2(130 * cos(a), 130 * sin(a))
            assertEquals(BoardDimensions.SECTORS[i], transform.sectorNumber(truth.map(boardPoint)))
            assertEquals(130.0, transform.radiusMm(truth.map(boardPoint)), 0.01)
        }
    }
}
