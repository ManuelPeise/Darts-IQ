package de.dartsiq.dartvision.vision.detection

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.math.abs
import kotlin.math.hypot

class BoardChangeTest {
    /** Ringe und Streifen als Ersatz für die Scheibe, um [dx] verschoben; mit [dart] ein heller Balken von 12 × 120 px. */
    private fun board(dx: Int = 0, dart: Boolean = false): RgbFrame {
        val size = 600
        return RgbFrame(size, size, IntArray(size * size) {
            val x = it % size - dx
            val y = it / size
            val ring = (hypot(x - 300.0, y - 300.0) / 40).toInt() % 2 == 0
            val v = if (dart && abs(x - 380) < 6 && y in 200 until 320) 250 else if (ring) 150 else 60
            (v shl 16) or (v shl 8) or v
        })
    }

    @Test
    fun `gleiches Bild und gewandertes Bild enthalten nichts Neues`() {
        assertEquals(0, BoardChange.largest(board(), board()))
        assertEquals(0, BoardChange.largest(board(), board(dx = 2)))
        assertEquals(0, BoardChange.largest(board(), board(dx = -6)))
    }

    @Test
    fun `ein Dart bleibt auch im gewanderten Bild uebrig`() {
        assertTrue(BoardChange.largest(board(), board(dart = true)) >= BoardChange.MIN_DART_PIXELS)
        assertTrue(BoardChange.largest(board(), board(dx = 4, dart = true)) >= BoardChange.MIN_DART_PIXELS)
    }
}
