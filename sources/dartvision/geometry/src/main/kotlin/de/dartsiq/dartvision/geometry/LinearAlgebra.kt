package de.dartsiq.dartvision.geometry

import kotlin.math.abs
import kotlin.math.sqrt

/** Kleine dichte Lineare Algebra für die Kalibrierung (Matrizen bis ca. 9×9). */
internal object LinearAlgebra {

    /**
     * Eigenwerte und -vektoren einer symmetrischen Matrix (Jacobi-Verfahren).
     * Liefert den normierten Eigenvektor zum kleinsten Eigenwert.
     */
    fun smallestEigenvector(symmetric: Array<DoubleArray>): DoubleArray {
        val n = symmetric.size
        val a = Array(n) { symmetric[it].copyOf() }
        val v = Array(n) { i -> DoubleArray(n) { j -> if (i == j) 1.0 else 0.0 } }

        for (sweep in 0 until 100) {
            var off = 0.0
            for (p in 0 until n) for (q in p + 1 until n) off += a[p][q] * a[p][q]
            if (off < 1e-30) break
            for (p in 0 until n) for (q in p + 1 until n) {
                if (abs(a[p][q]) < 1e-300) continue
                val theta = (a[q][q] - a[p][p]) / (2.0 * a[p][q])
                val t = (if (theta >= 0) 1.0 else -1.0) / (abs(theta) + sqrt(theta * theta + 1.0))
                val c = 1.0 / sqrt(t * t + 1.0)
                val s = t * c
                for (k in 0 until n) {
                    val akp = a[k][p]
                    val akq = a[k][q]
                    a[k][p] = c * akp - s * akq
                    a[k][q] = s * akp + c * akq
                }
                for (k in 0 until n) {
                    val apk = a[p][k]
                    val aqk = a[q][k]
                    a[p][k] = c * apk - s * aqk
                    a[q][k] = s * apk + c * aqk
                }
                for (k in 0 until n) {
                    val vkp = v[k][p]
                    val vkq = v[k][q]
                    v[k][p] = c * vkp - s * vkq
                    v[k][q] = s * vkp + c * vkq
                }
            }
        }

        var best = 0
        for (i in 1 until n) if (a[i][i] < a[best][best]) best = i
        val result = DoubleArray(n) { v[it][best] }
        val norm = sqrt(result.sumOf { it * it })
        return DoubleArray(n) { result[it] / norm }
    }

    /** Löst A x = b (Gauß mit Spaltenpivotsuche). null bei singulärer Matrix. */
    fun solve(a: Array<DoubleArray>, b: DoubleArray): DoubleArray? {
        val n = b.size
        val m = Array(n) { a[it].copyOf() }
        val x = b.copyOf()
        for (col in 0 until n) {
            var pivot = col
            for (r in col + 1 until n) if (abs(m[r][col]) > abs(m[pivot][col])) pivot = r
            if (abs(m[pivot][col]) < 1e-14) return null
            if (pivot != col) {
                val tmp = m[pivot]; m[pivot] = m[col]; m[col] = tmp
                val tb = x[pivot]; x[pivot] = x[col]; x[col] = tb
            }
            for (r in col + 1 until n) {
                val f = m[r][col] / m[col][col]
                if (f == 0.0) continue
                for (c in col until n) m[r][c] -= f * m[col][c]
                x[r] -= f * x[col]
            }
        }
        for (r in n - 1 downTo 0) {
            var s = x[r]
            for (c in r + 1 until n) s -= m[r][c] * x[c]
            x[r] = s / m[r][r]
        }
        return x
    }
}
