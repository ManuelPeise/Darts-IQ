package de.dartsiq.dartvision.calibration

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.CalibrationException
import de.dartsiq.dartvision.vision.calibration.CoarseBoardEstimate
import org.opencv.core.Core
import org.opencv.core.CvType
import org.opencv.core.Mat
import org.opencv.core.MatOfPoint
import org.opencv.core.MatOfPoint2f
import org.opencv.core.Scalar
import org.opencv.core.Size
import org.opencv.imgproc.Imgproc
import kotlin.math.abs
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min

/**
 * Grobsuche der Scheibe mit OpenCV (wie coarse() in tools/calibrate_reference.py):
 * Farbmaske Rot/Grün auf 1/4 Auflösung, Ellipsen an Konturen, Paar Double-innen/Triple-außen
 * über das Größenverhältnis, Bull als kleine Ellipse nahe der Mitte.
 */
object CoarseBoardDetector {
    private const val SCALE = 0.25

    private data class Ellipse(val cx: Double, val cy: Double, val a: Double, val b: Double, val angle: Double) {
        val major get() = max(a, b)
        val ratio get() = min(a, b) / max(a, b)
        fun distanceTo(o: Ellipse) = hypot(cx - o.cx, cy - o.cy)
    }

    /** [bgr]: volles Bild, 8 Bit, 3 Kanäle (B, G, R), Sensor-Ausrichtung. */
    fun detect(bgr: Mat): CoarseBoardEstimate {
        val small = Mat()
        val hsv = Mat()
        val red1 = Mat()
        val red2 = Mat()
        val green = Mat()
        val band = Mat()
        val kernel = Mat.ones(5, 5, CvType.CV_8U)
        try {
            Imgproc.resize(bgr, small, Size(), SCALE, SCALE, Imgproc.INTER_AREA)
            Imgproc.cvtColor(small, hsv, Imgproc.COLOR_BGR2HSV)
            Core.inRange(hsv, Scalar(0.0, 100.0, 60.0), Scalar(10.0, 255.0, 255.0), red1)
            Core.inRange(hsv, Scalar(170.0, 100.0, 60.0), Scalar(180.0, 255.0, 255.0), red2)
            Core.inRange(hsv, Scalar(40.0, 80.0, 40.0), Scalar(90.0, 255.0, 255.0), green)
            Core.bitwise_or(red1, red2, band)
            Core.bitwise_or(band, green, band)
            Imgproc.morphologyEx(band, band, Imgproc.MORPH_CLOSE, kernel)

            val contours = ArrayList<MatOfPoint>()
            val hierarchy = Mat()
            Imgproc.findContours(band, contours, hierarchy, Imgproc.RETR_LIST, Imgproc.CHAIN_APPROX_NONE)
            hierarchy.release()

            val ellipses = ArrayList<Ellipse>()
            for (c in contours) {
                if (c.rows() >= 30 && Imgproc.contourArea(c) >= 50.0) {
                    val pts = MatOfPoint2f(*c.toArray())
                    val r = Imgproc.fitEllipse(pts)
                    pts.release()
                    ellipses += Ellipse(
                        r.center.x / SCALE, r.center.y / SCALE,
                        r.size.width / SCALE, r.size.height / SCALE, r.angle,
                    )
                }
                c.release()
            }

            var best: Pair<Ellipse, Ellipse>? = null
            val expected = BoardDimensions.DOUBLE_INNER_RADIUS / BoardDimensions.TRIPLE_OUTER_RADIUS
            for (d in ellipses) for (t in ellipses) {
                if (t === d) continue
                val k = d.major / t.major
                if (abs(k - expected) < 0.08 && abs(d.ratio - t.ratio) < 0.05 && d.distanceTo(t) < 0.1 * d.major) {
                    if (best == null || d.major > best.first.major) best = d to t
                }
            }
            val double = best?.first ?: throw CalibrationException("Scheibe nicht gefunden – ist sie vollständig, nah genug und gut beleuchtet im Bild?")
            val bull = ellipses
                .filter { it.major < 0.15 * double.major && it.major > 0.05 * double.major && it.distanceTo(double) < 0.2 * double.major }
                .minByOrNull { it.distanceTo(double) }
                ?.let { Point2(it.cx, it.cy) }
                ?: Point2(double.cx, double.cy)

            return CoarseBoardEstimate(Point2(double.cx, double.cy), double.a, double.b, double.angle, bull)
        } finally {
            listOf(small, hsv, red1, red2, green, band, kernel).forEach { it.release() }
        }
    }
}
