package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.acos
import kotlin.math.ceil
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.min
import kotlin.math.sin
import kotlin.math.sqrt

/** Ergebnis der Dart-Suche im Bild (Pixel des ganzen Bildes, Sensor-Ausrichtung). */
data class DartDetection(
    /** Ende des Dartkörpers zur Scheibe hin (aus dem Differenzbild). */
    val barrel: Point2,
    /** Geschätzter Eintrittspunkt (klassisch oder vom Modell, siehe [classicTip]). */
    val tip: Point2,
    /** Einheitsvektor: Richtung, in die der Dart im Bild von der Scheibe absteht. */
    val axis: Point2,
    /** Länge der klassischen Spitzenverfolgung ab Barrel-Ende (px), null wenn die Spitze vom Modell stammt. */
    val extensionPx: Int?,
    /** Höchstlänge der Verfolgung (px), null wenn die Spitze vom Modell stammt. */
    val maxExtensionPx: Int?,
    /** Stärke der Linie im Differenzbild am Barrel-Ende, null wenn die Spitze vom Modell stammt. */
    val endRidge: Double?,
    /** Anzahl veränderter Pixel des Darts. */
    val areaPx: Int,
    /** Px pro mm senkrecht zur Scheibe an dieser Stelle. */
    val pxPerMm: Double,
    /** Spitze der klassischen Verfolgung (gleich [tip], wenn kein Modell verwendet wurde). */
    val classicTip: Point2 = tip,
    val modelConfidence: Double? = null,
    /** Widersprüche zwischen Modell und klassischer Geometrie (leer = passt). */
    val modelProblems: List<String> = emptyList(),
)

/**
 * Findet den neu hinzugekommenen Dart (Umsetzung von detect_dart in tools/detect_reference.py):
 * Differenzbild, Achse aus der Kameralage und dem schlanken Ende des Bereichs, Verfolgung der Stahlspitze.
 *
 * Zwei Verfahren: „größte Veränderung“ (vorher → nachher) und – mit Leerbild der Runde – „nur Neues“: alles,
 * was schon im Bild vorher gegenüber dem Leerbild anders war, gehört zu bereits steckenden Darts.
 */
class DartDetector(
    private val boardFromImage: Homography,
    private val pose: CameraPose,
    /** mm: Radius der Suchmaske (Python: äußerer Doppelring + 30 mm). */
    private val boardRadiusMm: Double,
    private val params: DetectionParams = DetectionParams(),
) {
    private class Roi(val x0: Int, val y0: Int, val w: Int, val h: Int)

    /** Zeitmessung der Schritte (nur Messung, null = aus). */
    var timer: StageTimer? = null

    private inline fun <T> timed(stage: String, block: () -> T): T {
        val t = timer ?: return block()
        return t.time(stage, block)
    }

    /** Geglättete Farbkanäle eines Bildes im ROI (je 8 Bit). */
    private class Blurred(val r: ByteArray, val g: ByteArray, val b: ByteArray)

    /** Ergebnis beider Verfahren: [plain] = größte Veränderung, [fresh] = nur Neues (null ohne Leerbild). */
    data class Pair2(val plain: DartDetection?, val fresh: DartDetection?)

    /** Zwischenergebnisse für die nächsten Würfe: Maske je ROI, geglättete Bilder (das Bild „nachher“ ist beim nächsten Wurf „vorher“). */
    private var maskKey: String? = null
    private var maskCache: BooleanArray? = null
    private val blurCache = java.util.IdentityHashMap<RgbFrame, Pair<String, Blurred>>()

    fun detect(before: RgbFrame, after: RgbFrame, empty: RgbFrame? = null): Pair2 {
        val roi = boardRoi(after)
        val key = "${roi.x0},${roi.y0},${roi.w},${roi.h}"
        // Nur die Bilder dieses Wurfs behalten
        blurCache.keys.retainAll(setOfNotNull(before, after, empty).let { s -> java.util.Collections.newSetFromMap(java.util.IdentityHashMap<RgbFrame, Boolean>()).apply { addAll(s) } })
        fun blurred(f: RgbFrame): Blurred {
            blurCache[f]?.takeIf { it.first == key }?.let { return it.second }
            return timed(StageTimer.BLUR) { blur(f, roi) }.also { blurCache[f] = key to it }
        }
        val bb = blurred(before)
        val ba = blurred(after)
        val diff = timed(StageTimer.DIFF) { maxDiff(bb, ba, roi) }
        val mask = timed(StageTimer.MASK) { maskCache?.takeIf { maskKey == key } ?: boardMask(roi).also { maskCache = it; maskKey = key } }
        val n = roi.w * roi.h
        val base = timed(StageTimer.DIFF) { ByteArray(n) { if ((diff[it].toInt() and 0xFF) > params.diffThreshold && mask[it]) 1 else 0 } }
        val plain = locate(timed(StageTimer.COMPONENTS) { open(base.copyOf(), roi) }, diff, roi)
        if (empty == null) return Pair2(plain, null)

        val be = blurred(empty)
        val dOld = timed(StageTimer.DIFF) { maxDiff(bb, be, roi) }
        val dNew = timed(StageTimer.DIFF) { maxDiff(ba, be, roi) }
        var old = ByteArray(n) { if ((dOld[it].toInt() and 0xFF) > params.diffThreshold) 1 else 0 }
        old = timed(StageTimer.MASK) { dilateSquare(old, roi.w, roi.h, params.oldDartMarginPx) }
        val m = ByteArray(n) {
            if (base[it].toInt() != 0 && (dNew[it].toInt() and 0xFF) > params.diffThreshold && old[it].toInt() == 0) 1 else 0
        }
        val fresh = locate(timed(StageTimer.COMPONENTS) { open(m, roi) }, diff, roi)
        return Pair2(plain, fresh)
    }

    private fun open(bin: ByteArray, roi: Roi) = dilate(erode(bin, roi.w, roi.h), roi.w, roi.h)

    private fun locate(bin: ByteArray, diff: ByteArray, roi: Roi): DartDetection? {
        val n = roi.w * roi.h
        val labels = IntArray(n)
        val comps = timed(StageTimer.COMPONENTS) { components(bin, roi.w, roi.h, labels) }
        val keep = comps.filter { it.area > params.minArea }
        if (keep.isEmpty()) return null
        val axisStart = System.nanoTime()
        val big = keep.maxBy { it.area }
        val anchor0 = Point2(big.sumX / big.area + roi.x0, big.sumY / big.area + roi.y0)
        var anchor = anchor0
        var u = pose.dartDirection(anchor)

        // Alle Pixel der behaltenen Teile (Bildkoordinaten)
        val keepIds = BooleanArray(comps.size + 1)
        for (c in keep) keepIds[c.id] = true
        var nAll = 0
        for (i in 0 until n) if (labels[i] != 0 && keepIds[labels[i]]) nAll++
        val ax = DoubleArray(nAll)
        val ay = DoubleArray(nAll)
        run {
            var k = 0
            for (y in 0 until roi.h) for (x in 0 until roi.w) {
                val l = labels[y * roi.w + x]
                if (l == 0 || !keepIds[l]) continue
                ax[k] = (x + roi.x0).toDouble(); ay[k] = (y + roi.y0).toDouble(); k++
            }
        }

        // Korridor am Schaft ausrichten: Gerade durch die Hälfte der Punkte zur Spitze hin, schrittweise
        val u0 = u
        for (iter in 0 until params.shaftFitIterations) {
            val pp = Point2(-u.y, u.x)
            val sel = (0 until nAll).filter { abs((ax[it] - anchor.x) * pp.x + (ay[it] - anchor.y) * pp.y) < params.axisCorridorPx }
            if (sel.size < 200) break
            val t = sel.map { (ax[it] - anchor.x) * u.x + (ay[it] - anchor.y) * u.y }
            val med = median(t)
            val half = sel.indices.filter { t[it] < med }.map { sel[it] }
            if (half.size < 100) break
            val fit = principalAxis(half.map { ax[it] }, half.map { ay[it] }, u0) ?: break
            if (fit.l1 < 4.0 * fit.l2 || Math.toDegrees(acos(min(1.0, fit.dir.x * u0.x + fit.dir.y * u0.y))) > params.maxAxisDeviationDeg) break
            anchor = fit.center
            u = fit.dir
        }
        var perp = Point2(-u.y, u.x)

        // Pixel im Korridor um die Achse, relativ zum Anker
        var px = ArrayList<Double>()
        var py = ArrayList<Double>()
        for (k in 0 until nAll) {
            val dx = ax[k] - anchor.x
            val dy = ay[k] - anchor.y
            if (abs(dx * perp.x + dy * perp.y) < params.axisCorridorPx) {
                px += dx
                py += dy
            }
        }
        if (px.isEmpty()) return null
        var tt = px.indices.map { px[it] * u.x + py[it] * u.y }
        // Kleine, abgetrennte Gruppen am vorderen Ende (Schatten, Spiegelung) verwerfen
        if (params.gapTrimPx > 0) {
            for (rep in 0 until 3) {
                val ts = tt.sorted()
                val small = max(params.gapTrimMinPx, (params.gapTrimFraction * ts.size).toInt())
                var last = -1
                for (i in 0 until min(small, ts.size - 1)) if (ts[i + 1] - ts[i] > params.gapTrimPx) last = i
                if (last < 0) break
                val cut = ts[last + 1]
                val keepIdx = tt.indices.filter { tt[it] >= cut }
                px = ArrayList(keepIdx.map { px[it] })
                py = ArrayList(keepIdx.map { py[it] })
                tt = keepIdx.map { tt[it] }
            }
        }
        var lo = percentile(tt, 0.3)

        // Tatsächliche Dartrichtung aus dem schlanken Ende (Darts stecken schräg); die Kameralage bestimmt nur das Ende
        val near = tt.indices.filter { tt[it] < lo + params.localAxisLengthPx }
        if (near.size > 50) {
            var mx = 0.0; var my = 0.0
            for (i in near) { mx += px[i]; my += py[i] }
            mx /= near.size; my /= near.size
            var sxx = 0.0; var sxy = 0.0; var syy = 0.0
            for (i in near) {
                val a = px[i] - mx; val b = py[i] - my
                sxx += a * a; sxy += a * b; syy += b * b
            }
            // Eigenwerte/-vektor der 2×2-Kovarianz (entspricht SVD der zentrierten Punkte)
            val tr = sxx + syy
            val det = sxx * syy - sxy * sxy
            val disc = sqrt(max(0.0, tr * tr / 4 - det))
            val l1 = tr / 2 + disc
            val l2 = tr / 2 - disc
            var ex: Double; var ey: Double
            if (abs(sxy) > 1e-12) { ex = l1 - syy; ey = sxy } else if (sxx >= syy) { ex = 1.0; ey = 0.0 } else { ex = 0.0; ey = 1.0 }
            val len = hypot(ex, ey)
            ex /= len; ey /= len
            if (ex * u.x + ey * u.y < 0) { ex = -ex; ey = -ey }
            val dot = min(1.0, ex * u.x + ey * u.y)
            val ratioOk = l1 > 2.5 * 2.5 * max(l2, 0.0) && l1 > 0
            if (ratioOk && Math.toDegrees(acos(dot)) < params.maxAxisDeviationDeg) {
                u = Point2(ex, ey)
                perp = Point2(-u.y, u.x)
                tt = px.indices.map { px[it] * u.x + py[it] * u.y }
                lo = percentile(tt, 0.3)
            }
        }
        val lowPerp = tt.indices.filter { tt[it] < lo + 60 }.map { px[it] * perp.x + py[it] * perp.y }
        val barrel = anchor + u * lo + perp * median(lowPerp)

        // Höchstlänge: Bildlänge einer maxTipMm langen, senkrecht stehenden Spitze an dieser Stelle
        timer?.add(StageTimer.AXIS, System.nanoTime() - axisStart)
        val maxExt = ceil(pose.perpendicularLengthPx(barrel, params.maxTipMm)).toInt()
        val pxPerMm = maxExt / params.maxTipMm
        val track = timed(StageTimer.TRACK) { trackTip(diff, roi, barrel, u, perp, maxExt) }
        return DartDetection(
            barrel = barrel, tip = track.tip, axis = u, extensionPx = track.extension, maxExtensionPx = maxExt,
            endRidge = track.endRidge, areaPx = keep.sumOf { it.area }, pxPerMm = pxPerMm,
        )
    }

    private class Track(val tip: Point2, val extension: Int, val endRidge: Double)

    private class AxisFit(val center: Point2, val dir: Point2, val l1: Double, val l2: Double)

    /** Hauptachse einer Punktmenge (wie SVD der zentrierten Punkte), Richtung zu [orient] hin ausgerichtet. */
    private fun principalAxis(xs: List<Double>, ys: List<Double>, orient: Point2): AxisFit? {
        if (xs.isEmpty()) return null
        val mx = xs.average()
        val my = ys.average()
        var sxx = 0.0; var sxy = 0.0; var syy = 0.0
        for (i in xs.indices) {
            val a = xs[i] - mx; val b = ys[i] - my
            sxx += a * a; sxy += a * b; syy += b * b
        }
        val tr = sxx + syy
        val det = sxx * syy - sxy * sxy
        val disc = sqrt(max(0.0, tr * tr / 4 - det))
        val l1 = tr / 2 + disc
        val l2 = max(0.0, tr / 2 - disc)
        var ex: Double; var ey: Double
        if (abs(sxy) > 1e-12) { ex = l1 - syy; ey = sxy } else if (sxx >= syy) { ex = 1.0; ey = 0.0 } else { ex = 0.0; ey = 1.0 }
        val len = hypot(ex, ey)
        ex /= len; ey /= len
        if (ex * orient.x + ey * orient.y < 0) { ex = -ex; ey = -ey }
        return AxisFit(Point2(mx, my), Point2(ex, ey), l1, l2)
    }

    /** Schmale Linie (Stahlspitze) im Differenzbild Schritt für Schritt verfolgen, seitliche Lage folgt der Spitze. */
    private fun trackTip(diff: ByteArray, roi: Roi, barrel: Point2, u: Point2, perp: Point2, maxExt: Int): Track {
        fun at(p: Point2, k: Int): Double {
            val x = pyRound(p.x + perp.x * k) - roi.x0
            val y = pyRound(p.y + perp.y * k) - roi.y0
            return (diff[y.coerceIn(0, roi.h - 1) * roi.w + x.coerceIn(0, roi.w - 1)].toInt() and 0xFF).toDouble()
        }

        fun ridgeAt(p: Point2, k0: Int): Double {
            val cen = (at(p, k0 - 1) + at(p, k0) + at(p, k0 + 1)) / 3
            val l = (at(p, k0 - 5) + at(p, k0 - 4)) / 2
            val r = (at(p, k0 + 4) + at(p, k0 + 5)) / 2
            return if ((cen - l) * (cen - r) > 0) min(abs(cen - l), abs(cen - r)) else 0.0
        }

        fun ridge(p: Point2): Pair<Double, Int> {
            var best = 0.0 to 0
            for (k in -1..1) {
                val v = ridgeAt(p, k)
                if (v > best.first) best = v to k
            }
            return best
        }

        val ref = median((2 until 12).map { ridge(barrel + u * it.toDouble()).first })
        var center = barrel
        var lastPt = barrel
        var last = 0
        var miss = 0
        for (s in 1..maxExt) {
            val p = center - u
            var maxV = 0.0
            for (k in -4..4) maxV = max(maxV, at(p, k))
            val ring = listOf(at(p, -12), at(p, -10), at(p, 10), at(p, 12))
            val changed = maxV > 10 && maxV > 2.0 * max(median(ring), 3.0)
            val (rv, kNew) = ridge(p)
            if (changed && rv > max(params.ridgeMin, params.ridgeRel * ref)) {
                center = p + perp * kNew.toDouble()
                last = s
                lastPt = center
                miss = 0
            } else {
                center = p
                miss++
                if (miss > params.ridgeGapPx) break
            }
        }
        return Track(lastPt, last, ref)
    }

    /** Rechteck um die Suchmaske, auf den vorhandenen Bildausschnitt begrenzt. */
    private fun boardRoi(f: RgbFrame): Roi {
        val imageFromBoard = boardFromImage.inverse()
        var minX = Double.MAX_VALUE; var minY = Double.MAX_VALUE
        var maxX = -Double.MAX_VALUE; var maxY = -Double.MAX_VALUE
        for (k in 0 until 72) {
            val a = 2 * PI * k / 72
            val p = imageFromBoard.map(Point2(boardRadiusMm * cos(a), boardRadiusMm * sin(a)))
            minX = min(minX, p.x); minY = min(minY, p.y); maxX = max(maxX, p.x); maxY = max(maxY, p.y)
        }
        val m = 20
        val x0 = (floor(minX).toInt() - m).coerceIn(f.x0, f.x0 + f.width - 1)
        val y0 = (floor(minY).toInt() - m).coerceIn(f.y0, f.y0 + f.height - 1)
        val x1 = (maxX.toInt() + m).coerceIn(x0 + 1, f.x0 + f.width)
        val y1 = (maxY.toInt() + m).coerceIn(y0 + 1, f.y0 + f.height)
        return Roi(x0, y0, x1 - x0, y1 - y0)
    }

    private fun boardMask(roi: Roi): BooleanArray {
        val out = BooleanArray(roi.w * roi.h)
        val m = boardFromImage.m
        val r2 = boardRadiusMm * boardRadiusMm
        for (y in 0 until roi.h) {
            val iy = (y + roi.y0).toDouble()
            for (x in 0 until roi.w) {
                val ix = (x + roi.x0).toDouble()
                val w = m[6] * ix + m[7] * iy + m[8]
                if (w == 0.0) continue
                val bx = (m[0] * ix + m[1] * iy + m[2]) / w
                val by = (m[3] * ix + m[4] * iy + m[5]) / w
                out[y * roi.w + x] = bx * bx + by * by < r2
            }
        }
        return out
    }

    /** Drei Farbkanäle parallel glätten. */
    private fun blur(f: RgbFrame, roi: Roi): Blurred {
        val n = roi.w * roi.h
        val out = Array(3) { ByteArray(n) }
        val shifts = intArrayOf(16, 8, 0)
        java.util.stream.IntStream.range(0, 3).parallel().forEach { c -> channel(f, roi, shifts[c], out[c], IntArray(n)) }
        return Blurred(out[0], out[1], out[2])
    }

    /** max über die Farbkanäle von |a − b|, 8 Bit. */
    private fun maxDiff(a: Blurred, b: Blurred, roi: Roi): ByteArray {
        val n = roi.w * roi.h
        return ByteArray(n) {
            val dr = abs((a.r[it].toInt() and 0xFF) - (b.r[it].toInt() and 0xFF))
            val dg = abs((a.g[it].toInt() and 0xFF) - (b.g[it].toInt() and 0xFF))
            val db = abs((a.b[it].toInt() and 0xFF) - (b.b[it].toInt() and 0xFF))
            max(dr, max(dg, db)).toByte()
        }
    }

    /** Ein Farbkanal, 5×5-Gauß ([1,4,6,4,1]/16, Rand gespiegelt wie BORDER_REFLECT_101), gerundet auf 8 Bit. */
    private fun channel(f: RgbFrame, roi: Roi, shift: Int, out: ByteArray, tmp: IntArray) {
        val w = roi.w
        val h = roi.h
        val k = intArrayOf(1, 4, 6, 4, 1)
        fun px(x: Int, y: Int): Int {
            val xx = reflect(x + roi.x0 - f.x0, f.width)
            val yy = reflect(y + roi.y0 - f.y0, f.height)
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
                    var t = 0
                    for (i in 0..4) t += k[i] * px(x + i - 2, yy)
                    t
                }
            }
            out[y * w + x] = ((s + 128) shr 8).toByte()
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

    /** Dilatation mit Quadrat (2r+1)², getrennt in Zeilen und Spalten. */
    private fun dilateSquare(src: ByteArray, w: Int, h: Int, r: Int): ByteArray {
        val tmp = ByteArray(w * h)
        for (y in 0 until h) {
            var lastOn = -1_000_000
            // Abstand zum nächsten gesetzten Pixel links/rechts über zwei Durchläufe
            for (x in 0 until w) {
                if (src[y * w + x].toInt() != 0) lastOn = x
                if (x - lastOn <= r) tmp[y * w + x] = 1
            }
            lastOn = 1_000_000
            for (x in w - 1 downTo 0) {
                if (src[y * w + x].toInt() != 0) lastOn = x
                if (lastOn - x <= r) tmp[y * w + x] = 1
            }
        }
        val out = ByteArray(w * h)
        for (x in 0 until w) {
            var lastOn = -1_000_000
            for (y in 0 until h) {
                if (tmp[y * w + x].toInt() != 0) lastOn = y
                if (y - lastOn <= r) out[y * w + x] = 1
            }
            lastOn = 1_000_000
            for (y in h - 1 downTo 0) {
                if (tmp[y * w + x].toInt() != 0) lastOn = y
                if (lastOn - y <= r) out[y * w + x] = 1
            }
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
