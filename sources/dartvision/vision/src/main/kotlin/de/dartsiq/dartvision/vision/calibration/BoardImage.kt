package de.dartsiq.dartvision.vision.calibration

/**
 * Für die Kalibrierung aufbereitetes Kamerabild in Sensor-Ausrichtung (ohne EXIF-Drehung):
 * Farbmasken Rot/Grün (0 oder 255) und Graustufen, je ein Byte pro Pixel.
 * Speicherbedarf bei 12 MP ca. 48 MB.
 */
class BoardImage(
    val width: Int,
    val height: Int,
    val red: ByteArray,
    val green: ByteArray,
    val gray: ByteArray,
) {
    /** Rot oder Grün (Triple-/Double-Bänder, Bull). */
    val band: ByteArray by lazy { ByteArray(red.size) { if (red[it].toInt() != 0 || green[it].toInt() != 0) -1 else 0 } }

    /**
     * Bilineare Abtastung, Ergebnis 0..1. Außerhalb des Bildes zählt der Wert 0
     * (entspricht OpenCV remap mit konstantem Rand 0).
     */
    fun sample(plane: ByteArray, x: Double, y: Double): Double {
        val x0 = kotlin.math.floor(x).toInt()
        val y0 = kotlin.math.floor(y).toInt()
        val fx = x - x0
        val fy = y - y0
        val v00 = value(plane, x0, y0)
        val v10 = value(plane, x0 + 1, y0)
        val v01 = value(plane, x0, y0 + 1)
        val v11 = value(plane, x0 + 1, y0 + 1)
        return ((v00 * (1 - fx) + v10 * fx) * (1 - fy) + (v01 * (1 - fx) + v11 * fx) * fy) / 255.0
    }

    private fun value(plane: ByteArray, x: Int, y: Int): Double =
        if (x < 0 || y < 0 || x >= width || y >= height) 0.0 else (plane[y * width + x].toInt() and 0xFF).toDouble()

    companion object {
        /**
         * Aus einem Bild mit verschachtelten Kanälen (B, G, R je Pixel) – Schwellen wie in der
         * Python-Referenz (OpenCV-HSV: H 0..180, S/V 0..255).
         */
        fun fromBgr(bgr: ByteArray, width: Int, height: Int): BoardImage {
            require(bgr.size >= width * height * 3) { "Bilddaten zu klein" }
            return build(width, height) { i ->
                ((bgr[i * 3 + 2].toInt() and 0xFF) shl 16) or ((bgr[i * 3 + 1].toInt() and 0xFF) shl 8) or (bgr[i * 3].toInt() and 0xFF)
            }
        }

        /** Aus ARGB-Pixeln (z. B. Android-Bitmap.getPixels), ohne Zwischenpuffer. */
        fun fromArgb(argb: IntArray, width: Int, height: Int): BoardImage {
            require(argb.size >= width * height) { "Bilddaten zu klein" }
            return build(width, height) { i -> argb[i] and 0xFFFFFF }
        }

        private inline fun build(width: Int, height: Int, rgbAt: (Int) -> Int): BoardImage {
            val n = width * height
            val red = ByteArray(n)
            val green = ByteArray(n)
            val gray = ByteArray(n)
            for (i in 0 until n) {
                val rgb = rgbAt(i)
                val r = (rgb shr 16) and 0xFF
                val g = (rgb shr 8) and 0xFF
                val b = rgb and 0xFF
                gray[i] = ((r * 4899 + g * 9617 + b * 1868 + 8192) shr 14).toByte()
                val hsv = ColorSpace.hsv(r, g, b)
                val h = hsv shr 16
                val s = (hsv shr 8) and 0xFF
                val v = hsv and 0xFF
                if ((h <= 10 || h >= 170) && s >= 100 && v >= 60) red[i] = -1
                else if (h in 40..90 && s >= 80 && v >= 40) green[i] = -1
            }
            return BoardImage(width, height, red, green, gray)
        }
    }
}

/** Farbraum-Umrechnung wie OpenCV (COLOR_BGR2HSV, 8 Bit). */
internal object ColorSpace {
    /** Liefert H (0..180) << 16 | S << 8 | V. */
    fun hsv(r: Int, g: Int, b: Int): Int {
        val v = maxOf(r, g, b)
        val mn = minOf(r, g, b)
        val diff = v - mn
        val s = if (v == 0) 0 else (255.0 * diff / v + 0.5).toInt()
        var h = 0.0
        if (diff != 0) {
            h = when (v) {
                r -> 60.0 * (g - b) / diff
                g -> 120.0 + 60.0 * (b - r) / diff
                else -> 240.0 + 60.0 * (r - g) / diff
            }
            if (h < 0) h += 360.0
        }
        val hh = (h / 2.0 + 0.5).toInt().let { if (it >= 180) it - 180 else it }
        return (hh shl 16) or (s shl 8) or v
    }
}
