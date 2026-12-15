package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.hypot
import kotlin.math.sign
import kotlin.math.sqrt

/**
 * Kameralage relativ zur Scheibe, aus der Kalibrierung (Homographie) und der Brennweite.
 * Liefert die Bildrichtung, in die ein Dart von der Scheibe absteht.
 *
 * Brennweite: aus EXIF „FocalLengthIn35mmFilm“ (S24-Hauptkamera: 23 mm), umgerechnet über die Bilddiagonale.
 */
class CameraPose(boardFromImage: Homography, width: Int, height: Int, focal35mm: Double = 23.0) {
    private val f = focal35mm * hypot(width.toDouble(), height.toDouble()) / 43.27
    private val cx = width / 2.0
    private val cy = height / 2.0
    private val r = Array(3) { DoubleArray(3) }
    private val t = DoubleArray(3)
    private val boardFromImage = boardFromImage

    /** Kameraposition in Scheibenkoordinaten (mm, z = Abstand vor der Scheibe). */
    val cameraPosition: DoubleArray
    private val upSign: Double

    init {
        val h = boardFromImage.inverse().m
        val s = h[8]
        // M = K⁻¹ · H
        val m = Array(3) { i -> DoubleArray(3) { j -> h[i * 3 + j] / s } }
        for (j in 0..2) {
            m[0][j] = (m[0][j] - cx * m[2][j]) / f
            m[1][j] = (m[1][j] - cy * m[2][j]) / f
        }
        val lam = 1.0 / sqrt(m[0][0] * m[0][0] + m[1][0] * m[1][0] + m[2][0] * m[2][0])
        var r1 = DoubleArray(3) { m[it][0] * lam }
        var r2 = DoubleArray(3) { m[it][1] * lam }
        var tt = DoubleArray(3) { m[it][2] * lam }
        if (tt[2] < 0) {
            r1 = DoubleArray(3) { -r1[it] }
            r2 = DoubleArray(3) { -r2[it] }
            tt = DoubleArray(3) { -tt[it] }
        }
        val r3 = doubleArrayOf(r1[1] * r2[2] - r1[2] * r2[1], r1[2] * r2[0] - r1[0] * r2[2], r1[0] * r2[1] - r1[1] * r2[0])
        for (i in 0..2) {
            r[i][0] = r1[i]; r[i][1] = r2[i]; r[i][2] = r3[i]; t[i] = tt[i]
        }
        cameraPosition = DoubleArray(3) { j -> -(r[0][j] * t[0] + r[1][j] * t[1] + r[2][j] * t[2]) }
        upSign = sign(cameraPosition[2]).let { if (it == 0.0) 1.0 else it }
    }

    /** Projektion eines Punkts (Scheibenkoordinaten in mm, z zur Kamera hin) ins Bild. */
    fun project(x: Double, y: Double, z: Double): Point2 {
        val cxx = r[0][0] * x + r[0][1] * y + r[0][2] * z + t[0]
        val cyy = r[1][0] * x + r[1][1] * y + r[1][2] * z + t[1]
        val czz = r[2][0] * x + r[2][1] * y + r[2][2] * z + t[2]
        return Point2(f * cxx / czz + cx, f * cyy / czz + cy)
    }

    /** Bildlänge (px) einer [mm] langen, senkrecht auf der Scheibe stehenden Strecke am Bildpunkt [image]. */
    fun perpendicularLengthPx(image: Point2, mm: Double): Double {
        val b = boardFromImage.map(image)
        return project(b.x, b.y, 0.0).distanceTo(project(b.x, b.y, upSign * mm))
    }

    /** Einheitsvektor im Bild: Richtung, in die ein senkrecht steckender Dart am Bildpunkt absteht. */
    fun dartDirection(image: Point2): Point2 {
        val b = boardFromImage.map(image)
        val p0 = project(b.x, b.y, 0.0)
        val p1 = project(b.x, b.y, upSign * 60.0)
        val v = p1 - p0
        return v * (1.0 / v.length)
    }
}
