package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.cos
import kotlin.math.sin

/**
 * Ergebnis der Grobsuche: Ellipse der Double-Innenkante (OpenCV-Konvention: volle Achsenlängen,
 * Winkel der ersten Achse in Grad) und der Bull-Mittelpunkt, alles in Bildpixeln.
 */
data class CoarseBoardEstimate(
    val doubleCenter: Point2,
    val axisA: Double,
    val axisB: Double,
    val angleDeg: Double,
    val bull: Point2,
) {
    /**
     * Startwert Bild → Scheibe: affine Abbildung der Ellipse auf den Kreis, Ursprung im Bull.
     * Die Drehung um Vielfache eines Sektors wird später über Farben und Lagesensor festgelegt.
     */
    fun initialBoardFromImage(): Homography {
        val ang = Math.toRadians(angleDeg)
        val ca = cos(ang)
        val sa = sin(ang)
        val sx = 2 * BoardDimensions.DOUBLE_INNER_RADIUS / axisA
        val sy = 2 * BoardDimensions.DOUBLE_INNER_RADIUS / axisB
        // A = diag(1,-1) · Rᵀ · S · R mit R = [[ca, sa], [-sa, ca]]
        val a00 = ca * sx * ca + sa * sy * sa
        val a01 = ca * sx * sa - sa * sy * ca
        val a10 = sa * sx * ca - ca * sy * sa
        val a11 = sa * sx * sa + ca * sy * ca
        val m00 = a00
        val m01 = a01
        val m10 = -a10
        val m11 = -a11
        val tx = -(m00 * bull.x + m01 * bull.y)
        val ty = -(m10 * bull.x + m11 * bull.y)
        return Homography(doubleArrayOf(m00, m01, tx, m10, m11, ty, 0.0, 0.0, 1.0))
    }
}
