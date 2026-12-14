package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.sin

/** Art einer gemessenen Ringkante. */
enum class RingKind { TRIPLE, DOUBLE, OUTER_BULL }

/** Gemessene Bandmitte (bzw. Bull-Außenkante) im Bild. */
data class RingSample(val kind: RingKind, val image: Point2, val radiusMm: Double, val widthMm: Double)

/** Gemessener Drahtpunkt (Hell/Dunkel-Übergang) im Bild. */
data class WireSample(val wireIndex: Int, val image: Point2)

/**
 * Sucht Kanten entlang von Linien, die in Scheibenkoordinaten vorgegeben und mit der aktuellen
 * Schätzung ins Bild abgebildet werden. Entspricht ring_observations / wire_observations der
 * Python-Referenz (tools/calibrate_reference.py).
 */
class EdgeSampler(private val image: BoardImage) {

    fun ringSamples(
        boardFromImage: Homography,
        nominalTripleCenter: Double,
        nominalDoubleCenter: Double,
        angles: Int = 360,
        searchMm: Double = 6.0,
    ): List<RingSample> {
        val imageFromBoard = boardFromImage.inverse()
        val band = image.band
        val out = ArrayList<RingSample>()
        val bands = listOf(
            Triple(RingKind.TRIPLE, BoardDimensions.TRIPLE_INNER_RADIUS, BoardDimensions.TRIPLE_OUTER_RADIUS),
            Triple(RingKind.DOUBLE, BoardDimensions.DOUBLE_INNER_RADIUS, BoardDimensions.DOUBLE_OUTER_RADIUS),
        )
        for (k in 0 until angles) {
            val a = 2 * PI * k / angles
            val dx = cos(a)
            val dy = sin(a)
            for ((kind, rIn, rOut) in bands) {
                val e1 = edge(imageFromBoard, band, dx, dy, rIn, +1, searchMm) ?: continue
                val e2 = edge(imageFromBoard, band, dx, dy, rOut, -1, searchMm) ?: continue
                val width = e2 - e1
                if (width <= 4.0 || width >= 14.0) continue
                val r = 0.5 * (e1 + e2)
                val target = if (kind == RingKind.TRIPLE) nominalTripleCenter else nominalDoubleCenter
                out += RingSample(kind, imageFromBoard.map(Point2(r * dx, r * dy)), target, width)
            }
            val e = edge(imageFromBoard, band, dx, dy, BoardDimensions.OUTER_BULL_RADIUS, -1, minOf(searchMm, 4.0))
            if (e != null) {
                out += RingSample(RingKind.OUTER_BULL, imageFromBoard.map(Point2(e * dx, e * dy)), BoardDimensions.OUTER_BULL_RADIUS, 0.0)
            }
        }
        return out
    }

    fun wireSamples(boardFromImage: Homography, searchDeg: Double): List<WireSample> {
        val imageFromBoard = boardFromImage.inverse()
        val out = ArrayList<WireSample>()
        val radii = ArrayList<Double>()
        run { var r = 35.0; while (r < 95.0) { radii += r; r += 6.0 } }
        run { var r = 115.0; while (r < 158.0) { radii += r; r += 6.0 } }
        val stepRad = Math.toRadians(0.05)
        val count = arange(-searchDeg, searchDeg, 0.05)
        val values = DoubleArray(count)
        for (w in 0 until 20) {
            val a0 = BoardDimensions.wireAngle(w)
            for (r in radii) {
                for (i in 0 until count) {
                    val ang = a0 + Math.toRadians(-searchDeg + i * 0.05)
                    val p = imageFromBoard.map(Point2(r * cos(ang), r * sin(ang)))
                    values[i] = image.sample(image.gray, p.x, p.y)
                }
                val g = absGradient(Signal.gaussian(values, Signal.KERNEL_7))
                val i = argmax(g)
                if (g[i] < 0.01 || i == 0 || i == g.size - 1) continue
                val aa = a0 + Math.toRadians(-searchDeg + i * 0.05) + parabola(g, i) * stepRad
                out += WireSample(w, imageFromBoard.map(Point2(r * cos(aa), r * sin(aa))))
            }
        }
        return out
    }

    /**
     * Drehversatz (Radiant, -9°..+9°) der Drähte gegenüber der aktuellen Schätzung: Hell/Dunkel-Übergänge
     * auf zwei Kreisen in den Single-Feldern, auf einen Sektor (18°) zusammengefaltet.
     */
    fun wireRotationOffset(boardFromImage: Homography): Double {
        val imageFromBoard = boardFromImage.inverse()
        val bins = 180
        val hist = DoubleArray(bins)
        val steps = 3600
        val v = DoubleArray(steps)
        for (r in doubleArrayOf(70.0, 135.0)) {
            for (k in 0 until steps) {
                val a = 2 * PI * k / steps
                val p = imageFromBoard.map(Point2(r * cos(a), r * sin(a)))
                v[k] = image.sample(image.gray, p.x, p.y)
            }
            for (k in 0 until steps) {
                val g = abs(v[(k + 1) % steps] - v[(k - 1 + steps) % steps])
                val a = 2 * PI * k / steps - BoardDimensions.wireAngle(0)
                val folded = ((a % BoardDimensions.SECTOR_ANGLE) + BoardDimensions.SECTOR_ANGLE) % BoardDimensions.SECTOR_ANGLE
                hist[(folded / BoardDimensions.SECTOR_ANGLE * bins).toInt().coerceIn(0, bins - 1)] += g
            }
        }
        val best = argmax(hist)
        var offset = (best + 0.5) / bins * BoardDimensions.SECTOR_ANGLE
        if (offset >= BoardDimensions.SECTOR_ANGLE / 2) offset -= BoardDimensions.SECTOR_ANGLE
        return offset
    }

    /** Kante des Farbbands um [r0] ±[search]; [sign] +1 = Farbe beginnt nach außen, -1 = endet. */
    private fun edge(h: Homography, plane: ByteArray, dx: Double, dy: Double, r0: Double, sign: Int, search: Double): Double? {
        val n = arange(r0 - search, r0 + search, 0.1)
        val v = DoubleArray(n)
        for (i in 0 until n) {
            val r = r0 - search + i * 0.1
            val p = h.map(Point2(r * dx, r * dy))
            v[i] = image.sample(plane, p.x, p.y)
        }
        val g = gradient(Signal.gaussian(v, Signal.KERNEL_5))
        if (sign < 0) for (i in g.indices) g[i] = -g[i]
        val i = argmax(g)
        if (g[i] < 0.15 || i == 0 || i == g.size - 1) return null
        return r0 - search + i * 0.1 + parabola(g, i) * 0.1
    }

    private companion object {
        /** Anzahl Werte wie numpy.arange(start, stop, step). */
        fun arange(start: Double, stop: Double, step: Double): Int = kotlin.math.ceil((stop - start) / step - 1e-9).toInt()

        fun gradient(v: DoubleArray): DoubleArray {
            val n = v.size
            val g = DoubleArray(n)
            if (n < 2) return g
            g[0] = v[1] - v[0]
            g[n - 1] = v[n - 1] - v[n - 2]
            for (i in 1 until n - 1) g[i] = (v[i + 1] - v[i - 1]) / 2
            return g
        }

        fun absGradient(v: DoubleArray): DoubleArray = gradient(v).also { for (i in it.indices) it[i] = abs(it[i]) }

        fun argmax(g: DoubleArray): Int {
            var best = 0
            for (i in 1 until g.size) if (g[i] > g[best]) best = i
            return best
        }

        /** Subpixel-Versatz des Maximums über eine Parabel durch drei Punkte. */
        fun parabola(g: DoubleArray, i: Int): Double {
            val den = g[i - 1] - 2 * g[i] + g[i + 1]
            return if (den != 0.0) 0.5 * (g[i - 1] - g[i + 1]) / den else 0.0
        }
    }
}

/** 1D-Glättung wie OpenCV GaussianBlur (Kern aus getGaussianKernel, Rand BORDER_REFLECT_101). */
internal object Signal {
    val KERNEL_5 = doubleArrayOf(0.0625, 0.25, 0.375, 0.25, 0.0625)
    val KERNEL_7 = doubleArrayOf(0.03125, 0.109375, 0.21875, 0.28125, 0.21875, 0.109375, 0.03125)

    fun gaussian(v: DoubleArray, k: DoubleArray): DoubleArray {
        val n = v.size
        val half = k.size / 2
        val out = DoubleArray(n)
        for (i in 0 until n) {
            var s = 0.0
            for (j in k.indices) {
                var idx = i + j - half
                if (n > 1) {
                    while (idx < 0 || idx >= n) {
                        if (idx < 0) idx = -idx
                        if (idx >= n) idx = 2 * n - 2 - idx
                    }
                } else idx = 0
                s += k[j] * v[idx]
            }
            out[i] = s
        }
        return out
    }
}
