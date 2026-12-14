package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.sin
import kotlin.math.sqrt

/** Zeichnet eine Dartscheibe (BGR) unter einer bekannten Abbildung, mit 2×2-Überabtastung. */
object SyntheticBoardRenderer {
    private val RED = intArrayOf(40, 40, 210)
    private val GREEN = intArrayOf(80, 160, 30)
    private val BLACK = intArrayOf(30, 30, 30)
    private val WHITE = intArrayOf(200, 215, 225)
    private val SURROUND = intArrayOf(20, 20, 20)

    fun render(width: Int, height: Int, imageFromBoard: Homography, profile: BoardProfile = BoardProfile.NOMINAL): ByteArray {
        val boardFromImage = imageFromBoard.inverse()
        val out = ByteArray(width * height * 3)
        val offsets = doubleArrayOf(0.25, 0.75)
        for (y in 0 until height) for (x in 0 until width) {
            var b = 0; var g = 0; var r = 0
            for (oy in offsets) for (ox in offsets) {
                val c = color(boardFromImage.map(Point2(x + ox - 0.5, y + oy - 0.5)), profile)
                b += c[0]; g += c[1]; r += c[2]
            }
            val i = (y * width + x) * 3
            out[i] = (b / 4).toByte(); out[i + 1] = (g / 4).toByte(); out[i + 2] = (r / 4).toByte()
        }
        return out
    }

    private fun color(p: Point2, profile: BoardProfile): IntArray {
        val r = sqrt(p.x * p.x + p.y * p.y)
        if (r <= BoardDimensions.DOUBLE_BULL_RADIUS) return RED
        if (r <= BoardDimensions.OUTER_BULL_RADIUS) return GREEN
        if (r > profile.doubleOuterMm) return SURROUND
        val sector = BoardDimensions.sectorIndexAt(atan2(p.y, p.x))
        val even = sector % 2 == 0
        val inBand = (r >= profile.tripleInnerMm && r <= profile.tripleOuterMm) ||
            (r >= profile.doubleInnerMm && r <= profile.doubleOuterMm)
        return if (inBand) (if (even) RED else GREEN) else (if (even) BLACK else WHITE)
    }

    /** Grobsuche-Ersatz: Ellipse der Double-Innenkante aus Momenten der abgebildeten Kreispunkte. */
    fun coarseFor(imageFromBoard: Homography): CoarseBoardEstimate {
        val pts = (0 until 360).map {
            val a = Math.toRadians(it.toDouble())
            imageFromBoard.map(Point2(BoardDimensions.DOUBLE_INNER_RADIUS * cos(a), BoardDimensions.DOUBLE_INNER_RADIUS * sin(a)))
        }
        val cx = pts.sumOf { it.x } / pts.size
        val cy = pts.sumOf { it.y } / pts.size
        var sxx = 0.0; var syy = 0.0; var sxy = 0.0
        for (p in pts) { sxx += (p.x - cx) * (p.x - cx); syy += (p.y - cy) * (p.y - cy); sxy += (p.x - cx) * (p.y - cy) }
        sxx /= pts.size; syy /= pts.size; sxy /= pts.size
        val tr = sxx + syy
        val det = sxx * syy - sxy * sxy
        val l1 = tr / 2 + sqrt(tr * tr / 4 - det)
        val l2 = tr / 2 - sqrt(tr * tr / 4 - det)
        val ang = 0.5 * atan2(2 * sxy, sxx - syy)
        return CoarseBoardEstimate(
            doubleCenter = Point2(cx, cy),
            axisA = 2 * sqrt(2 * l1),
            axisB = 2 * sqrt(2 * l2),
            angleDeg = Math.toDegrees(ang),
            bull = imageFromBoard.map(Point2.ORIGIN) + Point2(4.0, -3.0),
        )
    }
}
