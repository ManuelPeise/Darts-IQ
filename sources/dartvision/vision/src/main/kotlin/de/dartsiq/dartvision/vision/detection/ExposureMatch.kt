package de.dartsiq.dartvision.vision.detection

/**
 * Gleicht die Helligkeit zweier Fotos an, wenn sich Licht oder Belichtung geändert haben. Je Farbkanal wird die Verteilung
 * der Werte übernommen; ein neuer Dart bedeckt davon nur etwa ein Hundertstel und bleibt deshalb sichtbar.
 */
object ExposureMatch {
    /** Jedes wievielte Pixel zählt; für die Verteilung genügt das. */
    private const val STEP = 7

    /** [frame] so hell und gefärbt wie [target]. */
    fun match(frame: RgbFrame, target: RgbFrame): RgbFrame {
        val luts = intArrayOf(16, 8, 0).map { shift -> lut(shares(frame, shift), shares(target, shift)) }
        return RgbFrame(
            frame.width, frame.height,
            IntArray(frame.width * frame.height) {
                val p = frame.pixels[it]
                (luts[0][(p shr 16) and 0xFF] shl 16) or (luts[1][(p shr 8) and 0xFF] shl 8) or luts[2][p and 0xFF]
            },
            frame.x0, frame.y0,
        )
    }

    /** Anteil der Pixel bis zu jedem Wert. */
    private fun shares(frame: RgbFrame, shift: Int): DoubleArray {
        val counts = IntArray(256)
        val n = frame.width * frame.height
        for (i in 0 until n step STEP) counts[(frame.pixels[i] shr shift) and 0xFF]++
        val total = ((n + STEP - 1) / STEP).toDouble()
        var sum = 0
        return DoubleArray(256) {
            sum += counts[it]
            sum / total
        }
    }

    private fun lut(from: DoubleArray, to: DoubleArray): IntArray {
        var v = 0
        return IntArray(256) {
            while (v < 255 && to[v] < from[it]) v++
            v
        }
    }
}
