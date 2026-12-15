package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.atan2
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.sin

/** Vorhersage des Spitzen-Modells im Ausschnitt (Pixel des Ausschnitts) mit Sicherheit 0…1. */
data class TipPrediction(val x: Double, val y: Double, val confidence: Double)

/**
 * Spitzen-Modell (tools/ml/train_tip.py): Eingabe RGB 0…1, Form [1, 3, CROP_H, CROP_W], der Dart zeigt im Ausschnitt
 * nach oben, das Barrel-Ende liegt bei (ANCHOR_X, ANCHOR_Y). Die Ausführung (ONNX Runtime) liegt in der App.
 */
interface TipModel {
    fun predict(input: FloatArray): TipPrediction

    companion object {
        const val CROP_W = 96
        const val CROP_H = 192
        const val ANCHOR_X = 48.0
        const val ANCHOR_Y = 48.0
    }
}

/**
 * Ausschnitt für das Modell wie model_tip in tools/detect_reference.py (cv2.getRotationMatrix2D + warpAffine,
 * bilinear, Rand BORDER_REFLECT_101). [forward] bildet Bild → Ausschnitt ab, [toImage] zurück.
 */
class TipCrop(anchor: Point2, up: Point2) {
    /** Zeilen der 2×3-Matrix Bild → Ausschnitt. */
    private val m: DoubleArray
    private val inv: DoubleArray

    init {
        val rot = Math.toRadians(Math.toDegrees(atan2(up.y, up.x)) + 90.0)
        val a = cos(rot)
        val b = sin(rot)
        val cx = anchor.x
        val cy = anchor.y
        m = doubleArrayOf(
            a, b, (1 - a) * cx - b * cy + TipModel.ANCHOR_X - cx,
            -b, a, b * cx + (1 - a) * cy + TipModel.ANCHOR_Y - cy,
        )
        // Umkehrung der affinen Abbildung (Drehung: Determinante 1)
        val det = m[0] * m[4] - m[1] * m[3]
        val i00 = m[4] / det; val i01 = -m[1] / det
        val i10 = -m[3] / det; val i11 = m[0] / det
        inv = doubleArrayOf(i00, i01, -(i00 * m[2] + i01 * m[5]), i10, i11, -(i10 * m[2] + i11 * m[5]))
    }

    fun toImage(x: Double, y: Double) = Point2(inv[0] * x + inv[1] * y + inv[2], inv[3] * x + inv[4] * y + inv[5])

    /** Eingabetensor [1, 3, H, W], RGB / 255. */
    fun input(frame: RgbFrame): FloatArray {
        val w = TipModel.CROP_W
        val h = TipModel.CROP_H
        val out = FloatArray(3 * w * h)
        val plane = w * h
        for (y in 0 until h) for (x in 0 until w) {
            val sx = inv[0] * x + inv[1] * y + inv[2] - frame.x0
            val sy = inv[3] * x + inv[4] * y + inv[5] - frame.y0
            // wie OpenCV: Koordinaten auf 1/32 Pixel gerastert
            val fx0 = Math.rint(sx * 32) / 32
            val fy0 = Math.rint(sy * 32) / 32
            val x0 = floor(fx0).toInt()
            val y0 = floor(fy0).toInt()
            val fx = fx0 - x0
            val fy = fy0 - y0
            val p00 = pixel(frame, x0, y0); val p10 = pixel(frame, x0 + 1, y0)
            val p01 = pixel(frame, x0, y0 + 1); val p11 = pixel(frame, x0 + 1, y0 + 1)
            for ((c, shift) in intArrayOf(16, 8, 0).withIndex()) {
                fun ch(p: Int) = ((p shr shift) and 0xFF).toDouble()
                val v = (ch(p00) * (1 - fx) + ch(p10) * fx) * (1 - fy) + (ch(p01) * (1 - fx) + ch(p11) * fx) * fy
                out[c * plane + y * w + x] = (Math.rint(v).coerceIn(0.0, 255.0) / 255.0).toFloat()
            }
        }
        return out
    }

    private fun pixel(f: RgbFrame, x: Int, y: Int): Int = f.pixels[reflect(y, f.height) * f.width + reflect(x, f.width)]

    private fun reflect(i: Int, n: Int): Int {
        if (n == 1) return 0
        var x = i
        while (x < 0 || x >= n) {
            if (x < 0) x = -x
            if (x >= n) x = 2 * n - 2 - x
        }
        return x
    }
}
