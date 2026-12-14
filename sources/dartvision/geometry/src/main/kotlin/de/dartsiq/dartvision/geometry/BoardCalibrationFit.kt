package de.dartsiq.dartvision.geometry

import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.max
import kotlin.math.sin
import kotlin.math.sqrt

/** Fehlerkennzahlen einer Messart in Millimetern auf der Scheibe. */
data class ResidualStats(val count: Int, val rmsMm: Double, val maxMm: Double) {
    companion object {
        val EMPTY = ResidualStats(0, 0.0, 0.0)

        fun of(values: List<Double>): ResidualStats {
            if (values.isEmpty()) return EMPTY
            return ResidualStats(values.size, sqrt(values.sumOf { it * it } / values.size), values.maxOf { abs(it) })
        }
    }
}

data class CalibrationFitResult(
    /** Bild (Pixel) → Scheibe (mm). */
    val boardFromImage: Homography,
    /** Scheibe (mm) → Bild (Pixel). */
    val imageFromBoard: Homography,
    val converged: Boolean,
    val iterations: Int,
    val rings: ResidualStats,
    val wires: ResidualStats,
    val points: ResidualStats,
    /** Anteil der Messungen, die von der robusten Gewichtung als Ausreißer abgewertet wurden. */
    val outlierFraction: Double,
    /** Fehler je Messung in mm, gleiche Reihenfolge wie die Messungen (bei Punkten: Abstand). */
    val residualsMm: DoubleArray,
)

/**
 * Passt die Homographie Bild → Scheibe an alle Messungen gleichzeitig an (Levenberg-Marquardt
 * mit robuster Huber-Gewichtung). Die Fehler werden in Millimetern auf der Scheibe gemessen.
 *
 * Gilt nur für Punkte in der Scheibenebene – Teile des Darts oberhalb der Scheibe dürfen damit
 * nicht umgerechnet werden.
 */
class BoardCalibrationFit(
    private val huberDeltaMm: Double = 1.0,
    private val maxIterations: Int = 100,
) {

    fun fit(observations: List<BoardObservation>, initialBoardFromImage: Homography): CalibrationFitResult {
        require(observations.size >= 8) { "Zu wenige Messungen für die Kalibrierung" }

        // Bildkoordinaten normalisieren, damit die Parameter ähnliche Größenordnungen haben
        val norm = imageNormalization(observations.map { it.image })
        val obs = observations.map { it to norm.map(it.image) }

        // Parameter: g0..g7 der Matrix (Bild_norm → Scheibe), g8 fest = 1
        val start = (initialBoardFromImage * norm.inverse()).m
        require(abs(start[8]) > 1e-12) { "Startwert ungeeignet" }
        var params = DoubleArray(8) { start[it] / start[8] }

        val residualCount = obs.sumOf { residualSize(it.first) }
        var lambda = 1e-3
        var weights = DoubleArray(residualCount) { 1.0 }
        var residuals = residuals(params, obs)
        var cost = weightedCost(residuals, weights)
        var converged = false
        var iterations = 0

        while (iterations < maxIterations) {
            iterations++
            weights = huberWeights(residuals, obs)
            cost = weightedCost(residuals, weights)

            val jac = jacobian(params, obs, residualCount)
            val jtj = Array(8) { DoubleArray(8) }
            val jtr = DoubleArray(8)
            for (r in 0 until residualCount) {
                val w = weights[r]
                for (i in 0 until 8) {
                    val ji = jac[r][i] * w
                    jtr[i] += ji * residuals[r]
                    for (j in 0 until 8) jtj[i][j] += ji * jac[r][j]
                }
            }

            var improved = false
            for (attempt in 0 until 10) {
                val a = Array(8) { i -> DoubleArray(8) { j -> jtj[i][j] + if (i == j) lambda * max(jtj[i][i], 1e-12) else 0.0 } }
                val step = LinearAlgebra.solve(a, DoubleArray(8) { -jtr[it] }) ?: break
                val candidate = DoubleArray(8) { params[it] + step[it] }
                val candResiduals = residuals(candidate, obs)
                val candCost = weightedCost(candResiduals, weights)
                if (candCost.isFinite() && candCost < cost) {
                    val stepNorm = sqrt(step.sumOf { it * it })
                    val paramNorm = sqrt(params.sumOf { it * it })
                    params = candidate
                    residuals = candResiduals
                    lambda = max(lambda / 10.0, 1e-12)
                    improved = true
                    if (stepNorm < 1e-12 * (paramNorm + 1e-12) || cost - candCost < 1e-14 * cost) converged = true
                    break
                }
                lambda *= 10.0
            }
            if (!improved) {
                converged = true
                break
            }
            if (converged) break
        }

        val boardFromNorm = Homography(DoubleArray(9) { if (it < 8) params[it] else 1.0 })
        val boardFromImage = (boardFromNorm * norm).normalized()
        return CalibrationFitResult(
            boardFromImage = boardFromImage,
            imageFromBoard = boardFromImage.inverse(),
            converged = converged,
            iterations = iterations,
            rings = stats(obs, residuals) { it is BoardObservation.OnRing },
            wires = stats(obs, residuals) { it is BoardObservation.OnWire },
            points = statsPoints(obs, residuals),
            outlierFraction = residuals.count { abs(it) > huberDeltaMm }.toDouble() / max(residuals.size, 1),
            residualsMm = perObservation(obs, residuals),
        )
    }

    private fun residualSize(o: BoardObservation) = if (o is BoardObservation.AtPoint) 2 else 1

    private fun apply(p: DoubleArray, q: Point2): Point2? {
        val w = p[6] * q.x + p[7] * q.y + 1.0
        if (abs(w) < 1e-12) return null
        return Point2((p[0] * q.x + p[1] * q.y + p[2]) / w, (p[3] * q.x + p[4] * q.y + p[5]) / w)
    }

    private fun residuals(p: DoubleArray, obs: List<Pair<BoardObservation, Point2>>): DoubleArray {
        val out = DoubleArray(obs.sumOf { residualSize(it.first) })
        var k = 0
        for ((o, img) in obs) {
            val b = apply(p, img)
            when (o) {
                is BoardObservation.OnRing -> out[k++] = if (b == null) Double.NaN else b.length - o.radiusMm
                is BoardObservation.OnWire -> {
                    val a = BoardDimensions.wireAngle(o.wireIndex)
                    out[k++] = if (b == null) Double.NaN else -b.x * sin(a) + b.y * cos(a)
                }
                is BoardObservation.AtPoint -> {
                    out[k++] = if (b == null) Double.NaN else b.x - o.board.x
                    out[k++] = if (b == null) Double.NaN else b.y - o.board.y
                }
            }
        }
        return out
    }

    private fun jacobian(p: DoubleArray, obs: List<Pair<BoardObservation, Point2>>, n: Int): Array<DoubleArray> {
        val jac = Array(n) { DoubleArray(8) }
        for (i in 0 until 8) {
            val h = 1e-7 * max(abs(p[i]), 1e-3)
            val plus = p.copyOf().also { it[i] += h }
            val minus = p.copyOf().also { it[i] -= h }
            val rp = residuals(plus, obs)
            val rm = residuals(minus, obs)
            for (r in 0 until n) jac[r][i] = (rp[r] - rm[r]) / (2 * h)
        }
        return jac
    }

    private fun huberWeights(residuals: DoubleArray, obs: List<Pair<BoardObservation, Point2>>): DoubleArray {
        val w = DoubleArray(residuals.size)
        var k = 0
        for ((o, _) in obs) {
            repeat(residualSize(o)) {
                val r = abs(residuals[k])
                val huber = if (r <= huberDeltaMm) 1.0 else huberDeltaMm / r
                w[k] = o.weight * huber
                k++
            }
        }
        return w
    }

    private fun weightedCost(r: DoubleArray, w: DoubleArray): Double {
        var s = 0.0
        for (i in r.indices) s += w[i] * r[i] * r[i]
        return s
    }

    private fun stats(
        obs: List<Pair<BoardObservation, Point2>>,
        residuals: DoubleArray,
        filter: (BoardObservation) -> Boolean,
    ): ResidualStats {
        val values = ArrayList<Double>()
        var k = 0
        for ((o, _) in obs) {
            if (o is BoardObservation.AtPoint) {
                k += 2
                continue
            }
            if (filter(o)) values.add(residuals[k])
            k++
        }
        return ResidualStats.of(values)
    }

    private fun statsPoints(obs: List<Pair<BoardObservation, Point2>>, residuals: DoubleArray): ResidualStats {
        val values = ArrayList<Double>()
        var k = 0
        for ((o, _) in obs) {
            if (o is BoardObservation.AtPoint) {
                values.add(Point2(residuals[k], residuals[k + 1]).length)
                k += 2
            } else {
                k++
            }
        }
        return ResidualStats.of(values)
    }

    private fun perObservation(obs: List<Pair<BoardObservation, Point2>>, residuals: DoubleArray): DoubleArray {
        val out = DoubleArray(obs.size)
        var k = 0
        for ((i, pair) in obs.withIndex()) {
            if (pair.first is BoardObservation.AtPoint) {
                out[i] = Point2(residuals[k], residuals[k + 1]).length
                k += 2
            } else {
                out[i] = residuals[k++]
            }
        }
        return out
    }

    private fun imageNormalization(points: List<Point2>): Homography {
        val cx = points.sumOf { it.x } / points.size
        val cy = points.sumOf { it.y } / points.size
        val mean = points.sumOf { it.distanceTo(Point2(cx, cy)) } / points.size
        val s = if (mean < 1e-12) 1.0 else 1.0 / mean
        return Homography.similarity(s, -s * cx, -s * cy)
    }
}
