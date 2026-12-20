package de.dartsiq.dartvision.vision.detection

import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class ExposureMatchTest {
    private val size = 300

    /** Schachbrett mit leichtem Verlauf, wahlweise mit dunklem Dart und heller belichtet. */
    private fun board(gain: Double = 1.0, dart: Boolean = false) = RgbFrame(size, size, IntArray(size * size) {
        val x = it % size
        val y = it / size
        val base = if ((x / 30 + y / 30) % 2 == 0) 60 + x / 10 else 130 + y / 10
        val v = if (dart && x in 100..160 && y in 100..120) 10 else (base * gain).toInt()
        (v shl 16) or (v shl 8) or v
    })

    @Test
    fun `andere Belichtung verschwindet, der Dart bleibt`() {
        val bright = board(gain = 1.3)
        assertTrue(BoardChange.largest(board(), bright) >= BoardChange.MIN_DART_PIXELS)
        assertTrue(BoardChange.largest(ExposureMatch.match(board(), bright), bright) < 20)

        val withDart = board(gain = 1.3, dart = true)
        assertTrue(BoardChange.largest(ExposureMatch.match(board(), withDart), withDart) >= 200)
    }
}
