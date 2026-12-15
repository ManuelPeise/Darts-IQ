package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt
import kotlin.math.sin

/** Ergebnis der Dart-Suche im Bild (Pixel, Sensor-Ausrichtung). */
data class DartDetection(
    /** Ende des Dartkörpers zur Scheibe hin (aus dem Differenzbild). */
    val barrel: Point2,
    /** Ende der Stahlspitze = geschätzter Eintrittspunkt. */
    val tip: Point2,
    /** Einheitsvektor: Richtung, in die der Dart im Bild von der Scheibe absteht. */
    val axis: Point2,
    /** Länge der Feinsuche ab Barrel-Ende (px). */
    val extensionPx: Int,
    /** Anzahl veränderter Pixel des Darts. */
    val areaPx: Int,
)

/**
 * Findet den neu hinzugekommenen Dart zwischen zwei Bildern (Umsetzung von detect_dart in
 * tools/detect_reference.py): Differenzbild, Achse aus der Kameralage, Feinsuche der Stahlspitze.
 */
class DartDetector(
    private val boardFromImage: Homography,
    private val pose: CameraPose,
    private val boardRadiusMm: Double,
    private val params: DetectionParams = DetectionParams(),
) {
    private class Roi(val x0: Int, val y0: Int, val w: Int, val h: Int)

    fun detect(before: RgbFrame, after: RgbFrame): DartDetection? {
        require(before.width == after.width && before.height == after.height) { "Bildgrößen verschieden" }
        val roi = boardRoi(before.width, before.height)
        val diff = blurredDiff(before, after, roi)
        val mask = boardMask(roi)

        // Schwelle, auf die Scheibe begrenzt, dann Öffnen 3×3
        val n = roi.w * roi.h
        var bin = ByteArray(n) { if ((diff[it].toInt() and 0xFF) > params.diffThreshold && mask[it]) 1 else 0 }
        bin = dilate(erode(bin, roi.w, roi.h), roi.w, roi.h)

        val labels = IntArray(n)
        val comps = components(bin, roi.w, roi.h, labels)
        val keep = comps.filter { it.area > params.minArea }
        if (keep.isEmpty()) return null
        val big = keep.maxBy { it.area }
        val anchor = Point2(big.sumX / big.area + roi.x0, big.sumY / big.area + roi.y0)
        val u = pose.dartDirection(anchor)
        val perp = Point2(-u.y, u.x)

        // Alle Pixel der behaltenen Teile im Korridor um die Achse
        val keepIds = keep.map { it.id }.toHashSet()
        val tt = ArrayList<Double>()
        val pp = ArrayList<Double>()
        for (y in 0 until roi.h) for (x in 0 until roi.w) {
            val l = labels[y * roi.w + x]
            if (l == 0 || l !in keepIds) continue
            val dx = x + roi.x0 - anchor.x
            val dy = y + roi.y0 - anchor.y
            val q = dx * perp.x + dy * perp.y
            if (abs(q) < params.axisCorridorPx) {
                tt += dx * u.x + dy * u.y
                pp += q
            }
        }
        if (tt.isEmpty()) return null
        val lo = percentile(tt, 0.3)
        val lowPerp = tt.indices.filter { tt[it] < lo + 60 }.map { pp[it] }
        val barrel = anchor + u * lo + perp * median(lowPerp)

        val tip = refineTip(diff, roi, barrel, u, perp)
        return DartDetection(barrel, tip.first, u, tip.second, keep.sumOf { it.area })
    }

    /** Feinsuche: schmale Linie im Differenzbild entlang der Achse, quer nachgeführt; Schatten werden nicht verfolgt. */
    private fun refineTip(diff: ByteArray, roi: Roi, barrel: Point2, u: Point2, perp: Point2): Pair<Point2, Int> {
        fun at(p: Point2, k: Int): Double {
            val x = pyRound(p.x + perp.x * k) - roi.x0
            val y = pyRound(p.y + perp.y * k) - roi.y0
            val cx = x.coerceIn(0, roi.w - 1)
            val cy = y.coerceIn(0, roi.h - 1)
            return (diff[cy * roi.w + cx].toInt() and 0xFF).toDouble()
        }

        fun ridgeAt(p: Point2, k0: Int): Double {
            val cen = (at(p, k0 - 1) + at(p, k0) + at(p, k0 + 1)) / 3
            val l = (at(p, k0 - 5) + at(p, k0 - 4)) / 2
            val r = (at(p, k0 + 4) + at(p, k0 + 5)) / 2
            return if ((cen - l) * (cen - r) > 0) min(abs(cen - l), abs(cen - r)) else 0.0
        }

        fun ridge(p: Point2, kPrev: Int): Pair<Double, Int> {
            var best = 0.0 to kPrev
            for (k in kPrev - 2..kPrev + 2) {
                if (abs(k) > 4) continue
                val v = ridgeAt(p, k)
                if (v > best.first) best = v to k
            }
            return best
        }

        val ref = median((2 until 12).map { ridge(barrel + u * it.toDouble(), 0).first })
        var last = 0
        var kCur = 0
        var lateral = 0
        for (s in 1..params.maxTipExtensionPx) {
            val p = barrel - u * s.toDouble()
            var maxV = 0.0
            for (k in -4..4) maxV = max(maxV, at(p, k))
            val ring = listOf(at(p, -12), at(p, -10), at(p, 10), at(p, 12))
            val changed = maxV > 10 && maxV > 2.0 * max(median(ring), 3.0)
            val (rv, kNew) = ridge(p, kCur)
            if (changed && rv > max(params.ridgeMin, params.ridgeRel * ref)) {
                last = s
                kCur = kNew
                lateral = kNew
            } else if (s - last > params.ridgeGapPx) {
                break
            }
        }
        return (barrel + perp * lateral.toDouble() - u * last.toDouble()) to last
    }

    private fun boardRoi(width: Int, height: Int): Roi {
        val imageFromBoard = boardFromImage.inverse()
        var minX = Double.MAX_VALUE; var minY = Double.MAX_VALUE
        var maxX = -Double.MAX_VALUE; var maxY = -Double.MAX_VALUE
        for (k in 0 until 72) {
            val a = 2 * PI * k / 72
            val p = imageFromBoard.map(Point2(boardRadiusMm * cos(a), boardRadiusMm * sin(a)))
            minX = min(minX, p.x); minY = min(minY, p.y); maxX = max(maxX, p.x); maxY = max(maxY, p.y)
        }
        val m = 20
        val x0 = (floor(minX).toInt() - m).coerceIn(0, width - 1)
        val y0 = (floor(minY).toInt() - m).coerceIn(0, height - 1)
        val x1 = (maxX.toInt() + m).coerceIn(x0 + 1, width)
        val y1 = (maxY.toInt() + m).coerceIn(y0 + 1, height)
        return Roi(x0, y0, x1 - x0, y1 - y0)
    }

    private fun boardMask(roi: Roi): BooleanArray {
        val out = BooleanArray(roi.w * roi.h)
        for (y in 0 until roi.h) for (x in 0 until roi.w) {
            val b = boardFromImage.map(Point2((x + roi.x0).toDouble(), (y + roi.y0).toDouble()))
            out[y * roi.w + x] = hypot(b.x, b.y) < boardRadiusMm
        }
        return out
    }

    /** max über die Farbkanäle von |Gauß5×5(vorher) − Gauß5×5(nachher)| im ROI, 8 Bit. */
    private fun blurredDiff(a: RgbFrame, b: RgbFrame, roi: Roi): ByteArray {
        val n = roi.w * roi.h
        val out = ByteArray(n)
        val ca = IntArray(n)
        val cb = IntArray(n)
        val tmp = IntArray(n)
        for (shift in intArrayOf(16, 8, 0)) {
            channel(a, roi, shift, ca, tmp)
            channel(b, roi, shift, cb, tmp)
            for (i in 0 until n) {
                val d = abs(ca[i] - cb[i])
                if (d > (out[i].toInt() and 0xFF)) out[i] = d.toByte()
            }
        }
        return out
    }

    /** Ein Farbkanal, 5×5-Gauß ([1,4,6,4,1]/16, Rand gespiegelt wie BORDER_REFLECT_101), gerundet auf 8 Bit. */
    private fun channel(f: RgbFrame, roi: Roi, shift: Int, out: IntArray, tmp: IntArray) {
        val w = roi.w
        val h = roi.h
        val k = intArrayOf(1, 4, 6, 4, 1)
        fun px(x: Int, y: Int): Int {
            val xx = reflect(x + roi.x0, f.width)
            val yy = reflect(y + roi.y0, f.height)
            return (f.pixels[yy * f.width + xx] shr shift) and 0xFF
        }
        for (y in 0 until h) for (x in 0 until w) {
            var s = 0
            for (j in 0..4) s += k[j] * px(x + j - 2, y)
            tmp[y * w + x] = s // ×16
        }
        for (y in 0 until h) for (x in 0 until w) {
            var s = 0
            for (j in 0..4) {
                val yy = y + j - 2
                s += k[j] * if (yy in 0 until h) tmp[yy * w + x] else {
                    // Zeile außerhalb des ROI direkt aus dem Bild (horizontal geglättet)
                    var t = 0
                    for (i in 0..4) t += k[i] * px(x + i - 2, yy)
                    t
                }
            }
            out[y * w + x] = (s + 128) shr 8
        }
    }

    private fun reflect(i: Int, n: Int): Int {
        var x = i
        while (x < 0 || x >= n) {
            if (x < 0) x = -x
            if (x >= n) x = 2 * n - 2 - x
        }
        return x
    }

    private fun erode(src: ByteArray, w: Int, h: Int): ByteArray = morph(src, w, h, erode = true)
    private fun dilate(src: ByteArray, w: Int, h: Int): ByteArray = morph(src, w, h, erode = false)

    /** 3×3-Erosion/-Dilatation; Pixel außerhalb zählen nicht (wie OpenCV-Standardrand). */
    private fun morph(src: ByteArray, w: Int, h: Int, erode: Boolean): ByteArray {
        val out = ByteArray(w * h)
        for (y in 0 until h) for (x in 0 until w) {
            var v = if (erode) 1 else 0
            loop@ for (dy in -1..1) for (dx in -1..1) {
                val xx = x + dx
                val yy = y + dy
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue
                val s = src[yy * w + xx].toInt()
                if (erode && s == 0) { v = 0; break@loop }
                if (!erode && s != 0) { v = 1; break@loop }
            }
            out[y * w + x] = v.toByte()
        }
        return out
    }

    private class Component(val id: Int) {
        var area = 0
        var sumX = 0.0
        var sumY = 0.0
    }

    /** Zusammenhängende Bereiche (8er-Nachbarschaft). */
    private fun components(bin: ByteArray, w: Int, h: Int, labels: IntArray): List<Component> {
        val comps = ArrayList<Component>()
        val stack = IntArray(w * h)
        var next = 1
        for (start in 0 until w * h) {
            if (bin[start].toInt() == 0 || labels[start] != 0) continue
            val c = Component(next)
            var sp = 0
            stack[sp++] = start
            labels[start] = next
            while (sp > 0) {
                val i = stack[--sp]
                val x = i % w
                val y = i / w
                c.area++
                c.sumX += x
                c.sumY += y
                for (dy in -1..1) for (dx in -1..1) {
                    val xx = x + dx
                    val yy = y + dy
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue
                    val j = yy * w + xx
                    if (bin[j].toInt() != 0 && labels[j] == 0) {
                        labels[j] = next
                        stack[sp++] = j
                    }
                }
            }
            comps += c
            next++
        }
        return comps
    }

    internal companion object {
        /** Wie numpy.percentile (lineare Interpolation), q in Prozent. */
        fun percentile(values: List<Double>, q: Double): Double {
            val s = values.sorted()
            val pos = q / 100.0 * (s.size - 1)
            val i = floor(pos).toInt()
            val f = pos - i
            return if (i + 1 < s.size) s[i] * (1 - f) + s[i + 1] * f else s[i]
        }

        fun median(values: List<Double>): Double = if (values.isEmpty()) 0.0 else percentile(values, 50.0)

        /** Rundung wie Python round() (zur geraden Zahl bei .5). */
        fun pyRound(v: Double): Int = Math.rint(v).toInt()
    }
}
