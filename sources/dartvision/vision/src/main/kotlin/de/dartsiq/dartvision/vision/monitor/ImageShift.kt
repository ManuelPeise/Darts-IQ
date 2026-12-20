package de.dartsiq.dartvision.vision.monitor

import kotlin.math.abs
import kotlin.math.sqrt

/**
 * Kleines Graustufen-Vorschaubild (Sensor-Ausrichtung) für die Prüfung, ob sich die Kamera
 * seit der Kalibrierung bewegt hat.
 */
class LumaThumbnail(val width: Int, val height: Int, val data: ByteArray) {
    init {
        require(data.size == width * height) { "Größe passt nicht" }
    }

    /** Relativer Kontrast für [EmptyBoardCheck]; einmal berechnet, weil jede Vorschau mehrfach verglichen wird. */
    internal val contrast: IntArray by lazy(LazyThreadSafetyMode.PUBLICATION) { EmptyBoardCheck.relativeContrast(this) }

    companion object {
        const val WIDTH = 320
        const val HEIGHT = 240

        /** Verkleinert eine Y-Ebene (mit Zeilenabstand) durch Blockmittelung auf [WIDTH]×[HEIGHT]. */
        fun fromLuma(luma: ByteArray, width: Int, height: Int, rowStride: Int, target: ByteArray? = null): LumaThumbnail {
            require(width >= WIDTH && height >= HEIGHT) { "Bild kleiner als Vorschau" }
            val out = target ?: ByteArray(WIDTH * HEIGHT)
            for (ty in 0 until HEIGHT) {
                val y0 = ty * height / HEIGHT
                val y1 = (ty + 1) * height / HEIGHT
                for (tx in 0 until WIDTH) {
                    val x0 = tx * width / WIDTH
                    val x1 = (tx + 1) * width / WIDTH
                    var sum = 0
                    var n = 0
                    for (y in y0 until y1) {
                        val row = y * rowStride
                        for (x in x0 until x1) {
                            sum += luma[row + x].toInt() and 0xFF
                            n++
                        }
                    }
                    out[ty * WIDTH + tx] = (sum / n).toByte()
                }
            }
            return LumaThumbnail(WIDTH, HEIGHT, out)
        }
    }
}

/**
 * Prüft, ob die Scheibe leer ist: Vergleich mit einer Vorschau der leeren Scheibe (z. B. von der Kalibrierung).
 * Ein steckender Dart verändert in der 320×240-Vorschau typischerweise einige hundert Pixel deutlich.
 */
object EmptyBoardCheck {
    /** Graustufen-Abstand, ab dem ein Pixel als verändert gilt. */
    const val PIXEL_THRESHOLD = 30

    /**
     * Höchstens so viele veränderte Pixel gelten noch als leer. Gemessen mit dem relativen Kontrast (Sitzung
     * 20261216-163908, Vergleich mit dem letzten Leerbild): leer 0–3, auch bei ±15 % Helligkeit 0–8; ein Dart 98–229.
     */
    const val MAX_CHANGED_PIXELS = 20

    /** Fenster (Pixel der Vorschau) für den örtlichen Mittelwert des relativen Kontrasts. */
    private const val WINDOW = 9

    /**
     * Zählt Pixel, die von ALLEN Referenzpixeln der 3×3-Nachbarschaft um mehr als [threshold] abweichen.
     * Dadurch zählen leicht gewanderte Kanten (minimale Kamerabewegung) nicht als Veränderung.
     */
    fun changedPixels(reference: LumaThumbnail, current: LumaThumbnail, threshold: Int = PIXEL_THRESHOLD): Int {
        require(reference.width == current.width && reference.height == current.height) { "Vorschaugrößen verschieden" }
        val w = reference.width
        val h = reference.height
        // Relativer Kontrast statt Helligkeit: Tageslicht bei gesperrter Belichtung ändert das ganze Bild, nicht den Kontrast
        val ref = reference.contrast
        val cur = current.contrast
        var n = 0
        for (y in 1 until h - 1) for (x in 1 until w - 1) {
            val c = cur[y * w + x]
            // Fast immer passt schon der Pixel an derselben Stelle, dann entfällt die Nachbarschaft
            if (abs(c - ref[y * w + x]) <= threshold) continue
            var minDiff = Int.MAX_VALUE
            for (dy in -1..1) for (dx in -1..1) {
                val r = ref[(y + dy) * w + x + dx]
                val d = if (c > r) c - r else r - c
                if (d < minDiff) minDiff = d
            }
            if (minDiff > threshold) n++
        }
        return n
    }

    fun isEmpty(reference: LumaThumbnail, current: LumaThumbnail): Boolean =
        changedPixels(reference, current) <= MAX_CHANGED_PIXELS

    /** 128 · Wert / (örtlicher Mittelwert + 8): unabhängig von gleichmäßigen Helligkeitsänderungen. */
    internal fun relativeContrast(t: LumaThumbnail): IntArray {
        val w = t.width
        val h = t.height
        val r = WINDOW / 2
        fun reflect(i: Int, n: Int): Int = if (i < 0) -i else if (i >= n) 2 * n - 2 - i else i
        // Box-Summe, getrennt nach Zeilen und Spalten (Rand gespiegelt wie OpenCV), als gleitende Summe
        val rows = IntArray(w * h)
        for (y in 0 until h) {
            val row = y * w
            fun v(x: Int) = t.data[row + reflect(x, w)].toInt() and 0xFF
            var s = 0
            for (k in -r..r) s += v(k)
            for (x in 0 until w) {
                rows[row + x] = s
                if (x < w - 1) s += v(x + r + 1) - v(x - r)
            }
        }
        val out = IntArray(w * h)
        val area = (WINDOW * WINDOW).toDouble()
        val sums = IntArray(w)
        for (k in -r..r) {
            val row = reflect(k, h) * w
            for (x in 0 until w) sums[x] += rows[row + x]
        }
        for (y in 0 until h) {
            for (x in 0 until w) {
                val v = t.data[y * w + x].toInt() and 0xFF
                out[y * w + x] = Math.round(128.0 * v / (sums[x] / area + 8.0)).toInt()
            }
            if (y < h - 1) {
                val add = reflect(y + r + 1, h) * w
                val sub = reflect(y - r, h) * w
                for (x in 0 until w) sums[x] += rows[add + x] - rows[sub + x]
            }
        }
        return out
    }
}

/** Verschiebung des aktuellen Bildes gegenüber der Referenz in Vorschau-Pixeln. */
data class ImageShift(val dx: Double, val dy: Double, val correlation: Double) {
    val length: Double get() = sqrt(dx * dx + dy * dy)
}

/**
 * Schätzt die Verschiebung zwischen zwei Vorschaubildern über die normierte Korrelation der
 * Kantenstärke (unempfindlich gegen Helligkeitsänderungen, z. B. Leuchte an/aus).
 * Darts in der Scheibe verändern nur einen kleinen Teil des Bildes und stören kaum.
 */
object ImageShiftEstimator {

    fun estimate(reference: LumaThumbnail, current: LumaThumbnail, maxShift: Int = 8): ImageShift {
        require(reference.width == current.width && reference.height == current.height) { "Vorschaugrößen verschieden" }
        val w = reference.width
        val h = reference.height
        val a = edges(reference)
        val b = edges(current)

        val size = 2 * maxShift + 1
        val scores = Array(size) { DoubleArray(size) }
        var bestX = 0
        var bestY = 0
        var best = Double.NEGATIVE_INFINITY
        for (sy in -maxShift..maxShift) for (sx in -maxShift..maxShift) {
            var s = 0.0
            var n = 0
            // Rand von maxShift + 1 auslassen (Gradient am Rand und Überlappung)
            for (y in maxShift + 1 until h - maxShift - 1) {
                val ra = y * w
                val rb = (y + sy) * w + sx
                for (x in maxShift + 1 until w - maxShift - 1) {
                    s += a[ra + x] * b[rb + x]
                    n++
                }
            }
            val v = s / n
            scores[sy + maxShift][sx + maxShift] = v
            if (v > best) {
                best = v
                bestX = sx
                bestY = sy
            }
        }
        val cx = bestX + maxShift
        val cy = bestY + maxShift
        val fx = if (cx in 1 until size - 1) parabola(scores[cy][cx - 1], scores[cy][cx], scores[cy][cx + 1]) else 0.0
        val fy = if (cy in 1 until size - 1) parabola(scores[cy - 1][cx], scores[cy][cx], scores[cy + 1][cx]) else 0.0
        return ImageShift(bestX + fx, bestY + fy, best)
    }

    /** Kantenstärke, auf Mittelwert 0 und Standardabweichung 1 normiert. */
    private fun edges(t: LumaThumbnail): DoubleArray {
        val w = t.width
        val h = t.height
        val g = DoubleArray(w * h)
        fun v(x: Int, y: Int) = (t.data[y * w + x].toInt() and 0xFF).toDouble()
        for (y in 1 until h - 1) for (x in 1 until w - 1) {
            val gx = v(x + 1, y) - v(x - 1, y)
            val gy = v(x, y + 1) - v(x, y - 1)
            g[y * w + x] = sqrt(gx * gx + gy * gy)
        }
        val mean = g.average()
        var sq = 0.0
        for (i in g.indices) {
            g[i] -= mean
            sq += g[i] * g[i]
        }
        val std = sqrt(sq / g.size)
        if (std > 1e-9) for (i in g.indices) g[i] /= std
        return g
    }

    private fun parabola(l: Double, c: Double, r: Double): Double {
        val den = l - 2 * c + r
        return if (abs(den) < 1e-12) 0.0 else (0.5 * (l - r) / den).coerceIn(-0.5, 0.5)
    }
}
