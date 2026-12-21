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
    data class Pair2(
        val plain: DartDetection?,
        val fresh: DartDetection?,
        /**
         * Mittlere Abweichung zum Leerbild im veränderten Bereich, nachher geteilt durch vorher (null ohne Leerbild
         * oder ohne Veränderung). Klein = Bild ist wieder wie das Leerbild = Darts gezogen.
         */
        val removalRatio: Double? = null,
        /** Weiterer neuer Dart im selben Foto, abseits des ersten. */
        val second: DartDetection? = null,
    )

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
        val opened = timed(StageTimer.COMPONENTS) { open(base.copyOf(), roi) }
        val plain = locate(opened, diff, roi)
        if (empty == null) return Pair2(plain, null, second = plain?.let { locateSecond(opened, diff, roi, it) })

        val be = blurred(empty)
        val dOld = timed(StageTimer.DIFF) { maxDiff(bb, be, roi) }
        val dNew = timed(StageTimer.DIFF) { maxDiff(ba, be, roi) }
        var old = ByteArray(n) { if ((dOld[it].toInt() and 0xFF) > params.diffThreshold) 1 else 0 }
        old = timed(StageTimer.MASK) { dilateSquare(old, roi.w, roi.h, params.oldDartMarginPx) }
        val m = ByteArray(n) {
            if (base[it].toInt() != 0 && (dNew[it].toInt() and 0xFF) > params.diffThreshold && old[it].toInt() == 0) 1 else 0
        }
        val freshMask = timed(StageTimer.COMPONENTS) { open(m, roi) }
        val fresh = locate(freshMask, diff, roi)
        val second = fresh?.let { locateSecond(freshMask, diff, roi, it) }
        // Entnahme-Kennzahl im veränderten Bereich (wie tools/reference/removal_check.py)
        var sNew = 0L
        var sOld = 0L
        var cnt = 0
        for (i in 0 until n) {
            if (opened[i].toInt() != 0) {
                sNew += dNew[i].toInt() and 0xFF
                sOld += dOld[i].toInt() and 0xFF
                cnt++
            }
        }
        val ratio = if (cnt > 0) (sNew.toDouble() / cnt) / max(sOld.toDouble() / cnt, 1e-6) else null
        return Pair2(plain, fresh, ratio, second)
    }

    /** Sucht abseits von [first] nach einem zweiten Dart: alles um dessen Achse (Spitze bis Flight) ausblenden, dann wie sonst. */
    private fun locateSecond(bin: ByteArray, diff: ByteArray, roi: Roi, first: DartDetection): DartDetection? {
        val u = first.axis
        val behind = pose.perpendicularLengthPx(first.barrel, DART_LENGTH_MM)
        val ahead = pose.perpendicularLengthPx(first.barrel, params.maxTipMm)
        val halfWidth = DART_HALF_WIDTH_MM * boardFromImage.pxPerMmAt(first.barrel)
        val rest = ByteArray(bin.size)
        var left = 0
        for (i in bin.indices) {
            if (bin[i].toInt() == 0) continue
            val dx = i % roi.w + roi.x0 - first.barrel.x
            val dy = i / roi.w + roi.y0 - first.barrel.y
            val along = dx * u.x + dy * u.y
            if (along > -ahead && along < behind && abs(dx * u.y - dy * u.x) < halfWidth) continue
            rest[i] = 1
            left++
        }
        if (left <= params.minArea) return null
        return locate(open(rest, roi), diff, roi)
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

        val old = locateAlong(ax, ay, nAll, anchor0, pose.dartDirection(anchor0), params.shaftFitIterations, diff, roi, keep, axisStart)
        if (!params.fullShapeAxis) return old
        // Achse aus der gesamten Dartform (wie detect_dart_v2 in tools/reference/axis_fullshape.py)
        val fs = timed(StageTimer.AXIS) { fullShapeAxis(ax, ay, nAll, keep, roi) } ?: return old
        if (old != null && angleDeg(old.axis, fs.axis) <= params.fullShapeSameAxisDeg) return old
        if (!fs.ok) return old
        // Richtung aus der Gesamtform, nicht schrittweise aus der Kameralage
        return locateAlong(ax, ay, nAll, anchor0, fs.axis, 0, diff, roi, keep, System.nanoTime()) ?: old
    }

    /** Dart entlang der Startrichtung [uStart] suchen (Korridor, Barrel-Ende, Spurverfolgung). */
    private fun locateAlong(
        ax: DoubleArray, ay: DoubleArray, nAll: Int, anchor0: Point2, uStart: Point2, shaftFitIterations: Int,
        diff: ByteArray, roi: Roi, keep: List<Component>, axisStart: Long,
    ): DartDetection? {
        var anchor = anchor0
        var u = uStart

        // Korridor am Schaft ausrichten: Gerade durch die Hälfte der Punkte zur Spitze hin, schrittweise
        // (Arrays statt Listen: gleiche Rechenschritte in gleicher Reihenfolge, nur ohne verpackte Zahlen)
        val u0 = u
        val selBuf = IntArray(nAll)
        for (iter in 0 until shaftFitIterations) {
            val pp = Point2(-u.y, u.x)
            var ns = 0
            for (i in 0 until nAll) {
                if (abs((ax[i] - anchor.x) * pp.x + (ay[i] - anchor.y) * pp.y) < params.axisCorridorPx) selBuf[ns++] = i
            }
            if (ns < 200) break
            val t = DoubleArray(ns) { (ax[selBuf[it]] - anchor.x) * u.x + (ay[selBuf[it]] - anchor.y) * u.y }
            val med = median(t)
            val hx = DoubleArray(ns)
            val hy = DoubleArray(ns)
            var nh = 0
            for (j in 0 until ns) {
                if (t[j] < med) {
                    hx[nh] = ax[selBuf[j]]; hy[nh] = ay[selBuf[j]]; nh++
                }
            }
            if (nh < 100) break
            val fit = principalAxis(hx, hy, nh, u0) ?: break
            if (fit.l1 < 4.0 * fit.l2 || Math.toDegrees(acos(min(1.0, fit.dir.x * u0.x + fit.dir.y * u0.y))) > params.maxAxisDeviationDeg) break
            anchor = fit.center
            u = fit.dir
        }
        var perp = Point2(-u.y, u.x)

        // Pixel im Korridor um die Achse, relativ zum Anker
        var np = 0
        val cx = DoubleArray(nAll)
        val cy = DoubleArray(nAll)
        for (k in 0 until nAll) {
            val dx = ax[k] - anchor.x
            val dy = ay[k] - anchor.y
            if (abs(dx * perp.x + dy * perp.y) < params.axisCorridorPx) {
                cx[np] = dx; cy[np] = dy; np++
            }
        }
        if (np == 0) return null
        var px = cx.copyOf(np)
        var py = cy.copyOf(np)
        var tt = DoubleArray(np) { px[it] * u.x + py[it] * u.y }
        // Kleine, abgetrennte Gruppen am vorderen Ende (Schatten, Spiegelung) verwerfen
        if (params.gapTrimPx > 0) {
            for (rep in 0 until 3) {
                val ts = tt.copyOf().also { it.sort() }
                val small = max(params.gapTrimMinPx, (params.gapTrimFraction * ts.size).toInt())
                var last = -1
                for (i in 0 until min(small, ts.size - 1)) if (ts[i + 1] - ts[i] > params.gapTrimPx) last = i
                if (last < 0) break
                val cutAt = ts[last + 1]
                var nk = 0
                for (i in tt.indices) if (tt[i] >= cutAt) nk++
                val kx = DoubleArray(nk)
                val ky = DoubleArray(nk)
                val kt = DoubleArray(nk)
                var j = 0
                for (i in tt.indices) {
                    if (tt[i] >= cutAt) {
                        kx[j] = px[i]; ky[j] = py[i]; kt[j] = tt[i]; j++
                    }
                }
                px = kx; py = ky; tt = kt
            }
        }
        var lo = percentile(tt, 0.3)

        // Tatsächliche Dartrichtung aus dem schlanken Ende (Darts stecken schräg); die Kameralage bestimmt nur das Ende
        var nNear = 0
        val near = IntArray(tt.size)
        for (i in tt.indices) if (tt[i] < lo + params.localAxisLengthPx) near[nNear++] = i
        if (nNear > 50) {
            var mx = 0.0; var my = 0.0
            for (q in 0 until nNear) { val i = near[q]; mx += px[i]; my += py[i] }
            mx /= nNear; my /= nNear
            var sxx = 0.0; var sxy = 0.0; var syy = 0.0
            for (q in 0 until nNear) {
                val i = near[q]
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
                val uu = u
                tt = DoubleArray(px.size) { px[it] * uu.x + py[it] * uu.y }
                lo = percentile(tt, 0.3)
            }
        }
        var nLow = 0
        for (i in tt.indices) if (tt[i] < lo + 60) nLow++
        val lowPerp = DoubleArray(nLow)
        run {
            var j = 0
            for (i in tt.indices) if (tt[i] < lo + 60) lowPerp[j++] = px[i] * perp.x + py[i] * perp.y
        }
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

    private class FullShape(val axis: Point2, val ok: Boolean)

    /**
     * Gerade durch die gesamte Dartform (fullshape_axis in tools/reference/axis_fullshape.py): Kandidaten sind die
     * Hauptachse aller Pixel und Geraden durch je zwei Schwerpunkte der sechs größten Teilflächen; gewählt wird die mit
     * den meisten Pixeln im Band, dann Hauptachse der Band-Pixel. Die Kameralage bestimmt nur, welches Ende die Spitze ist.
     */
    private fun fullShapeAxis(axAll: DoubleArray, ayAll: DoubleArray, nAll: Int, keep: List<Component>, roi: Roi): FullShape? {
        if (keep.isEmpty() || nAll == 0) return null
        // Gleichmäßig ausdünnen (P[::k] in Python)
        val step = if (nAll > params.fullShapeMaxPoints) nAll / params.fullShapeMaxPoints + 1 else 1
        val n = (nAll + step - 1) / step
        val px = DoubleArray(n) { axAll[it * step] }
        val py = DoubleArray(n) { ayAll[it * step] }
        val band = params.fullShapeBandPx

        fun cen(c: Component) = Point2(c.sumX / c.area + roi.x0, c.sumY / c.area + roi.y0)
        fun countIn(c0: Point2, v: Point2): Int {
            var cnt = 0
            for (i in 0 until n) if (abs((px[i] - c0.x) * -v.y + (py[i] - c0.y) * v.x) < band) cnt++
            return cnt
        }

        val all = principalAxis(px, py, n, Point2(1.0, 0.0)) ?: return null
        val cands = ArrayList<kotlin.Pair<Point2, Point2>>()
        cands.add(all.center to all.dir)
        val top = keep.sortedByDescending { it.area }.take(6)
        for (a in top.indices) for (b in a + 1 until top.size) {
            val ca = cen(top[a])
            val cb = cen(top[b])
            val len = hypot(cb.x - ca.x, cb.y - ca.y)
            if (len > 20) cands.add(ca to Point2((cb.x - ca.x) / len, (cb.y - ca.y) / len))
        }
        var bestCnt = -1
        var c0 = cands[0].first
        var v = cands[0].second
        for ((cc, vv) in cands) {
            val cnt = countIn(cc, vv)
            if (cnt > bestCnt) { bestCnt = cnt; c0 = cc; v = vv }
        }
        // Hauptachse der Band-Pixel, Band neu legen (3×)
        var ix = DoubleArray(0)
        var iy = DoubleArray(0)
        repeat(3) {
            val bx = DoubleArray(n)
            val by = DoubleArray(n)
            var m = 0
            for (i in 0 until n) {
                if (abs((px[i] - c0.x) * -v.y + (py[i] - c0.y) * v.x) < band) { bx[m] = px[i]; by[m] = py[i]; m++ }
            }
            if (m < 2) return null
            ix = bx.copyOf(m); iy = by.copyOf(m)
            val fit = principalAxis(ix, iy, m, v) ?: return null
            c0 = fit.center
            v = fit.dir
        }
        val pp = Point2(-v.y, v.x)
        val m = ix.size
        val big = keep.maxBy { it.area }
        val cb = cen(big)
        val bigOff = abs((cb.x - c0.x) * pp.x + (cb.y - c0.y) * pp.y)
        var onArea = 0.0
        var totalArea = 0.0
        for (c in keep) {
            val ci = cen(c)
            totalArea += c.area
            if (abs((ci.x - c0.x) * pp.x + (ci.y - c0.y) * pp.y) <= params.fullShapeMaxBigOffsetPx) onArea += c.area
        }
        val areaFrac = onArea / totalArea
        val uPose = pose.dartDirection(c0)
        val cosp = v.x * uPose.x + v.y * uPose.y
        val d = if (cosp > 0) v else Point2(-v.x, -v.y)
        val t = DoubleArray(m) { (ix[it] - c0.x) * d.x + (iy[it] - c0.y) * d.y }
        val s = DoubleArray(m) { (ix[it] - c0.x) * pp.x + (iy[it] - c0.y) * pp.y }
        val lo = percentile(t, 1.0)
        val hi = percentile(t, 99.0)
        val length = hi - lo
        val width = percentile(s, 95.0) - percentile(s, 5.0)
        fun widthWhere(sel: (Double) -> Boolean): Double {
            var k = 0
            for (i in 0 until m) if (sel(t[i])) k++
            if (k <= 20) return 0.0
            val q = DoubleArray(k)
            var j = 0
            for (i in 0 until m) if (sel(t[i])) q[j++] = s[i]
            return percentile(q, 95.0) - percentile(q, 5.0)
        }
        val endLen = params.fullShapeEndFraction * (hi - lo)
        val wTip = widthWhere { it < lo + endLen }
        val wFlight = widthWhere { it > hi - endLen }
        val ok = length / max(width, 1.0) >= params.fullShapeMinElongation &&
            areaFrac >= params.fullShapeMinInlierFraction &&
            bigOff <= params.fullShapeMaxBigOffsetPx &&
            abs(cosp) >= params.fullShapeMinPoseCos &&
            wTip <= wFlight
        return FullShape(d, ok)
    }

    /** Winkel zwischen zwei Richtungen ohne Vorzeichen (0–90°). */
    private fun angleDeg(a: Point2, b: Point2): Double {
        val c = abs(a.x * b.x + a.y * b.y) / (hypot(a.x, a.y) * hypot(b.x, b.y))
        return Math.toDegrees(acos(min(1.0, c)))
    }

    private class Track(val tip: Point2, val extension: Int, val endRidge: Double)

    private class AxisFit(val center: Point2, val dir: Point2, val l1: Double, val l2: Double)

    /** Hauptachse einer Punktmenge (wie SVD der zentrierten Punkte), Richtung zu [orient] hin ausgerichtet. */
    private fun principalAxis(xs: DoubleArray, ys: DoubleArray, n: Int, orient: Point2): AxisFit? {
        if (n == 0) return null
        var sx = 0.0
        var sy = 0.0
        for (i in 0 until n) sx += xs[i]
        for (i in 0 until n) sy += ys[i]
        val mx = sx / n
        val my = sy / n
        var sxx = 0.0; var sxy = 0.0; var syy = 0.0
        for (i in 0 until n) {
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
        java.util.stream.IntStream.range(0, 3).parallel().forEach { c -> channel(f, roi, shifts[c], out[c]) }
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
    private fun channel(f: RgbFrame, roi: Roi, shift: Int, out: ByteArray) {
        val w = roi.w
        val h = roi.h
        val pix = f.pixels
        val fw = f.width
        // Gespiegelte Spalten (x − 2 … x + 2) und Zeilen (−2 … h + 1) einmal vorberechnen; ganzzahlig wie bisher
        val col = IntArray(w + 4) { reflect(it - 2 + roi.x0 - f.x0, f.width) }
        // Waagerechte Summen (×16) für die Zeilen −2 … h + 1 des ROI
        val ext = IntArray((h + 4) * w)
        for (ey in 0 until h + 4) {
            val row = reflect(ey - 2 + roi.y0 - f.y0, f.height) * fw
            val o = ey * w
            for (x in 0 until w) {
                ext[o + x] = ((pix[row + col[x]] shr shift) and 0xFF) +
                    4 * ((pix[row + col[x + 1]] shr shift) and 0xFF) +
                    6 * ((pix[row + col[x + 2]] shr shift) and 0xFF) +
                    4 * ((pix[row + col[x + 3]] shr shift) and 0xFF) +
                    ((pix[row + col[x + 4]] shr shift) and 0xFF)
            }
        }
        for (y in 0 until h) {
            val o = y * w
            for (x in 0 until w) {
                val i = o + x
                val s = ext[i] + 4 * ext[i + w] + 6 * ext[i + 2 * w] + 4 * ext[i + 3 * w] + ext[i + 4 * w]
                out[i] = ((s + 128) shr 8).toByte()
            }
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
        // Binärbild: Erosion = UND, Dilatation = ODER über die gültigen Nachbarn; zerlegbar in Zeile und Spalte
        val tmp = ByteArray(w * h)
        for (y in 0 until h) {
            val o = y * w
            for (x in 0 until w) {
                val c = src[o + x].toInt() != 0
                val l = if (x > 0) src[o + x - 1].toInt() != 0 else erode
                val r = if (x < w - 1) src[o + x + 1].toInt() != 0 else erode
                tmp[o + x] = if (if (erode) c && l && r else c || l || r) 1 else 0
            }
        }
        val out = ByteArray(w * h)
        for (y in 0 until h) {
            val o = y * w
            for (x in 0 until w) {
                val c = tmp[o + x].toInt() != 0
                val a = if (y > 0) tmp[o - w + x].toInt() != 0 else erode
                val b = if (y < h - 1) tmp[o + w + x].toInt() != 0 else erode
                out[o + x] = if (if (erode) c && a && b else c || a || b) 1 else 0
            }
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
        /** Barrel-Ende bis Flight-Ende. */
        private const val DART_LENGTH_MM = 170.0

        /** Halbe Breite um die Achse, in der alles zum selben Dart gehört (Flight und Schräglage). */
        private const val DART_HALF_WIDTH_MM = 30.0

        /** Wie numpy.percentile (lineare Interpolation), q in Prozent. */
        fun percentile(values: List<Double>, q: Double): Double {
            val s = values.sorted()
            val pos = q / 100.0 * (s.size - 1)
            val i = floor(pos).toInt()
            val f = pos - i
            return if (i + 1 < s.size) s[i] * (1 - f) + s[i + 1] * f else s[i]
        }

        fun median(values: List<Double>): Double = if (values.isEmpty()) 0.0 else percentile(values, 50.0)

        fun percentile(values: DoubleArray, q: Double): Double {
            val s = values.copyOf()
            s.sort()
            val pos = q / 100.0 * (s.size - 1)
            val i = floor(pos).toInt()
            val f = pos - i
            return if (i + 1 < s.size) s[i] * (1 - f) + s[i + 1] * f else s[i]
        }

        fun median(values: DoubleArray): Double = if (values.isEmpty()) 0.0 else percentile(values, 50.0)

        /** Rundung wie Python round() (zur geraden Zahl bei .5). */
        fun pyRound(v: Double): Int = Math.rint(v).toInt()
    }
}
