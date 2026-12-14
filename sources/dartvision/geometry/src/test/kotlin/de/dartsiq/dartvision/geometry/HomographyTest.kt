package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import java.util.Random

class HomographyTest {

    private val truth = SyntheticCamera.imageFromBoard()
    private val board = listOf(
        Point2(0.0, 170.0), Point2(170.0, 0.0), Point2(0.0, -170.0), Point2(-170.0, 0.0),
        Point2(100.0, 100.0), Point2(-80.0, 40.0), Point2(30.0, -120.0), Point2(0.0, 0.0),
    )

    private fun assertClose(a: Point2, b: Point2, tol: Double) {
        assertTrue(a.distanceTo(b) < tol, "Abstand ${a.distanceTo(b)} zu groß: $a vs $b")
    }

    @Test
    fun exactFromFourPoints() {
        val four = board.take(4)
        val h = Homography.fromPoints(four, four.map { truth.map(it) })
        for (p in board) assertClose(h.map(p), truth.map(p), 1e-6)
    }

    @Test
    fun inverseRoundTrip() {
        val inv = truth.inverse()
        for (p in board) assertClose(inv.map(truth.map(p)), p, 1e-9)
        val id = (inv * truth).normalized().m
        val ref = Homography.IDENTITY.normalized().m
        for (i in 0..8) assertEquals(ref[i], id[i], 1e-12)
    }

    @Test
    fun leastSquaresWithNoise() {
        val rnd = Random(7)
        val pts = (0 until 60).map { Point2(rnd.nextDouble() * 340 - 170, rnd.nextDouble() * 340 - 170) }
        val img = pts.map { truth.map(it) + Point2(rnd.nextGaussian() * 0.5, rnd.nextGaussian() * 0.5) }
        val h = Homography.fromPoints(pts, img)
        for (p in board) assertClose(h.map(p), truth.map(p), 1.5)
    }

    @Test
    fun similarityMapsAsExpected() {
        val s = Homography.similarity(2.0, 3.0, -1.0)
        assertClose(s.map(Point2(1.0, 1.0)), Point2(5.0, 1.0), 1e-12)
    }
}
