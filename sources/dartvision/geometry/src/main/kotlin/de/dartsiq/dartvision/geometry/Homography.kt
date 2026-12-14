package de.dartsiq.dartvision.geometry

import kotlin.math.abs
import kotlin.math.sqrt

/**
 * Projektive Abbildung der Ebene als 3×3-Matrix (zeilenweise, 9 Werte).
 * Abbildung: (x, y) → ((h0 x + h1 y + h2) / w, (h3 x + h4 y + h5) / w) mit w = h6 x + h7 y + h8.
 */
class Homography(values: DoubleArray) {
    val m: DoubleArray = values.copyOf()

    init {
        require(m.size == 9) { "Homographie braucht 9 Werte" }
    }

    /** Bildet [p] ab; null, wenn der Punkt auf der Fluchtgeraden liegt. */
    fun mapOrNull(p: Point2): Point2? {
        val w = m[6] * p.x + m[7] * p.y + m[8]
        if (abs(w) < 1e-12) return null
        return Point2((m[0] * p.x + m[1] * p.y + m[2]) / w, (m[3] * p.x + m[4] * p.y + m[5]) / w)
    }

    fun map(p: Point2): Point2 = mapOrNull(p) ?: throw IllegalArgumentException("Punkt liegt auf der Fluchtgeraden")

    operator fun times(o: Homography): Homography {
        val r = DoubleArray(9)
        for (i in 0..2) for (j in 0..2) {
            var s = 0.0
            for (k in 0..2) s += m[i * 3 + k] * o.m[k * 3 + j]
            r[i * 3 + j] = s
        }
        return Homography(r)
    }

    fun inverse(): Homography {
        val a = m
        val c00 = a[4] * a[8] - a[5] * a[7]
        val c01 = a[5] * a[6] - a[3] * a[8]
        val c02 = a[3] * a[7] - a[4] * a[6]
        val det = a[0] * c00 + a[1] * c01 + a[2] * c02
        require(abs(det) > 1e-15) { "Homographie ist nicht invertierbar" }
        val inv = doubleArrayOf(
            c00, a[2] * a[7] - a[1] * a[8], a[1] * a[5] - a[2] * a[4],
            c01, a[0] * a[8] - a[2] * a[6], a[2] * a[3] - a[0] * a[5],
            c02, a[1] * a[6] - a[0] * a[7], a[0] * a[4] - a[1] * a[3],
        )
        return Homography(DoubleArray(9) { inv[it] / det }).normalized()
    }

    /** Skaliert so, dass die Frobenius-Norm 1 ist und h8 ≥ 0 (eindeutige Darstellung). */
    fun normalized(): Homography {
        var n = 0.0
        for (v in m) n += v * v
        n = sqrt(n)
        val sign = if (m[8] < 0) -1.0 else 1.0
        return Homography(DoubleArray(9) { m[it] * sign / n })
    }

    companion object {
        val IDENTITY = Homography(doubleArrayOf(1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0))

        fun similarity(scale: Double, tx: Double, ty: Double) =
            Homography(doubleArrayOf(scale, 0.0, tx, 0.0, scale, ty, 0.0, 0.0, 1.0))

        /**
         * Direkte lineare Schätzung (DLT) mit Normalisierung nach Hartley aus mindestens 4
         * Punktpaaren [from] → [to]. Kleinste Quadrate bei mehr als 4 Paaren.
         */
        fun fromPoints(from: List<Point2>, to: List<Point2>): Homography {
            require(from.size == to.size && from.size >= 4) { "Mindestens 4 Punktpaare nötig" }
            val tFrom = normalizing(from)
            val tTo = normalizing(to)
            val a = from.map { tFrom.map(it) }
            val b = to.map { tTo.map(it) }

            // Gleichungssystem A h = 0, gelöst als Eigenvektor zum kleinsten Eigenwert von AᵀA
            val ata = Array(9) { DoubleArray(9) }
            val row = DoubleArray(9)
            for (i in a.indices) {
                val (x, y) = a[i]
                val (u, v) = b[i]
                fill(row, x, y, 1.0, 0.0, 0.0, 0.0, -u * x, -u * y, -u)
                accumulate(ata, row)
                fill(row, 0.0, 0.0, 0.0, x, y, 1.0, -v * x, -v * y, -v)
                accumulate(ata, row)
            }
            val h = LinearAlgebra.smallestEigenvector(ata)
            val hn = Homography(h)
            return (tTo.inverse() * hn * tFrom).normalized()
        }

        private fun fill(r: DoubleArray, vararg v: Double) = v.copyInto(r)

        private fun accumulate(ata: Array<DoubleArray>, r: DoubleArray) {
            for (i in 0..8) for (j in 0..8) ata[i][j] += r[i] * r[j]
        }

        /** Verschiebt auf den Schwerpunkt und skaliert auf mittleren Abstand √2. */
        private fun normalizing(points: List<Point2>): Homography {
            val cx = points.sumOf { it.x } / points.size
            val cy = points.sumOf { it.y } / points.size
            val mean = points.sumOf { it.distanceTo(Point2(cx, cy)) } / points.size
            val s = if (mean < 1e-12) 1.0 else sqrt(2.0) / mean
            return similarity(s, -s * cx, -s * cy)
        }
    }
}
