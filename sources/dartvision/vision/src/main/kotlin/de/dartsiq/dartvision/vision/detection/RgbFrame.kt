package de.dartsiq.dartvision.vision.detection

/**
 * Farbbild in Sensor-Ausrichtung, ein Int pro Pixel (0xRRGGBB, Alpha wird ignoriert).
 *
 * Kann ein Ausschnitt eines größeren Bildes sein (z. B. nur der Bereich der Scheibe, um Speicher zu sparen):
 * [x0]/[y0] ist die Lage des Ausschnitts im ganzen Bild, alle Koordinaten der Erkennung beziehen sich auf das ganze Bild.
 */
class RgbFrame(
    val width: Int,
    val height: Int,
    val pixels: IntArray,
    val x0: Int = 0,
    val y0: Int = 0,
) {
    init {
        require(pixels.size >= width * height) { "Bilddaten zu klein" }
    }

    /** Graustufen wie OpenCV COLOR_BGR2GRAY (gleicher Ausschnitt). */
    fun gray(): GrayFrame = GrayFrame(width, height, ByteArray(width * height) {
        val p = pixels[it]
        val r = (p shr 16) and 0xFF
        val g = (p shr 8) and 0xFF
        val b = p and 0xFF
        ((r * 4899 + g * 9617 + b * 1868 + 8192) shr 14).toByte()
    }, x0, y0)
}

/** Graustufenbild bzw. -ausschnitt (Koordinaten wie [RgbFrame]). */
class GrayFrame(val width: Int, val height: Int, val data: ByteArray, val x0: Int = 0, val y0: Int = 0) {
    /** Wert an ganzzahliger Bildposition, außerhalb 0 (wie cv2.remap mit konstantem Rand). */
    fun at(x: Int, y: Int): Double {
        val xx = x - x0
        val yy = y - y0
        return if (xx < 0 || yy < 0 || xx >= width || yy >= height) 0.0 else (data[yy * width + xx].toInt() and 0xFF).toDouble()
    }
}
