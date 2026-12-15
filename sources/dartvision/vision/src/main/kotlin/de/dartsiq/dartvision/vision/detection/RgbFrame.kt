package de.dartsiq.dartvision.vision.detection

/** Farbbild in Sensor-Ausrichtung, ein Int pro Pixel (0xRRGGBB, Alpha wird ignoriert). */
class RgbFrame(val width: Int, val height: Int, val pixels: IntArray) {
    init {
        require(pixels.size >= width * height) { "Bilddaten zu klein" }
    }

    /** Graustufen wie OpenCV COLOR_BGR2GRAY. */
    fun gray(): ByteArray = ByteArray(width * height) {
        val p = pixels[it]
        val r = (p shr 16) and 0xFF
        val g = (p shr 8) and 0xFF
        val b = p and 0xFF
        ((r * 4899 + g * 9617 + b * 1868 + 8192) shr 14).toByte()
    }
}
