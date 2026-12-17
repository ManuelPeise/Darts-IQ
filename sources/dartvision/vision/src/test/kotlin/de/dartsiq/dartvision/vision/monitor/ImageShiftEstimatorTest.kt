package de.dartsiq.dartvision.vision.monitor

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import java.util.Random
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.sin

class ImageShiftEstimatorTest {

    /** Strukturiertes Testbild (Kreise, Kanten, Rauschen) mit Verschiebung um (dx, dy) und Helligkeitsfaktor. */
    private fun scene(dx: Double, dy: Double, gain: Double = 1.0, seed: Long = 1): LumaThumbnail {
        val w = LumaThumbnail.WIDTH
        val h = LumaThumbnail.HEIGHT
        val rnd = Random(seed)
        val noise = DoubleArray(w * h) { rnd.nextGaussian() * 1.5 }
        fun f(x: Double, y: Double): Double {
            val r = kotlin.math.hypot(x - 170, y - 120)
            var v = 60.0 + 40 * sin(r / 6.0) + 50 * cos(x / 23.0) * sin(y / 17.0)
            if (x > 40 && x < 90 && y > 30 && y < 200) v += 60
            if (floor(x / 31) % 2 == 0.0 && y > 190) v += 50
            return v
        }
        val data = ByteArray(w * h)
        for (y in 0 until h) for (x in 0 until w) {
            val v = (f(x - dx, y - dy) * gain + noise[y * w + x]).coerceIn(0.0, 255.0)
            data[y * w + x] = v.toInt().toByte()
        }
        return LumaThumbnail(w, h, data)
    }

    @Test
    fun noShift() {
        val s = ImageShiftEstimator.estimate(scene(0.0, 0.0), scene(0.0, 0.0, seed = 2))
        assertTrue(s.length < 0.2, "Verschiebung $s")
    }

    @Test
    fun integerShift() {
        val s = ImageShiftEstimator.estimate(scene(0.0, 0.0), scene(3.0, -2.0, seed = 2))
        assertEquals(3.0, s.dx, 0.25)
        assertEquals(-2.0, s.dy, 0.25)
    }

    @Test
    fun subpixelShift() {
        val s = ImageShiftEstimator.estimate(scene(0.0, 0.0), scene(1.5, 0.5, seed = 2))
        assertEquals(1.5, s.dx, 0.35)
        assertEquals(0.5, s.dy, 0.35)
    }

    @Test
    fun brightnessChangeIsNotAShift() {
        val s = ImageShiftEstimator.estimate(scene(0.0, 0.0), scene(0.0, 0.0, gain = 0.75, seed = 2))
        assertTrue(s.length < 0.3, "Verschiebung $s")
        assertTrue(s.correlation > 0.5)
    }

    @Test
    fun thumbnailFromLumaAverages() {
        val w = 640
        val h = 480
        val stride = 704
        val luma = ByteArray(stride * h) { 100 }
        val t = LumaThumbnail.fromLuma(luma, w, h, stride)
        assertEquals(LumaThumbnail.WIDTH * LumaThumbnail.HEIGHT, t.data.size)
        assertEquals(100, t.data[1234].toInt() and 0xFF)
    }
}

class EmptyBoardCheckTest {
    private fun thumb(fill: (Int, Int) -> Int): LumaThumbnail {
        val w = LumaThumbnail.WIDTH
        val h = LumaThumbnail.HEIGHT
        return LumaThumbnail(w, h, ByteArray(w * h) { fill(it % w, it / w).coerceIn(0, 255).toByte() })
    }

    private val board = thumb { x, y -> 80 + ((x / 7 + y / 5) % 2) * 100 }

    @org.junit.jupiter.api.Test
    fun sameImageIsEmpty() {
        val noisy = thumb { x, y -> 80 + ((x / 7 + y / 5) % 2) * 100 + ((x * 31 + y * 17) % 9 - 4) }
        org.junit.jupiter.api.Assertions.assertTrue(EmptyBoardCheck.isEmpty(board, noisy))
    }

    @org.junit.jupiter.api.Test
    fun brighterLightIsStillEmpty() {
        // Tageslicht bei gesperrter Belichtung: ganzes Bild 15 % heller
        val brighter = thumb { x, y -> ((80 + ((x / 7 + y / 5) % 2) * 100) * 1.15).toInt() }
        org.junit.jupiter.api.Assertions.assertTrue(EmptyBoardCheck.isEmpty(board, brighter))
    }

    @org.junit.jupiter.api.Test
    fun dartIsNotEmpty() {
        // Dart: schmaler Streifen 4×60 px mit deutlich anderer Helligkeit
        val withDart = thumb { x, y ->
            if (x in 150..153 && y in 60..119) 20 else 80 + ((x / 7 + y / 5) % 2) * 100
        }
        org.junit.jupiter.api.Assertions.assertTrue(EmptyBoardCheck.changedPixels(board, withDart) > EmptyBoardCheck.MAX_CHANGED_PIXELS)
        org.junit.jupiter.api.Assertions.assertTrue(!EmptyBoardCheck.isEmpty(board, withDart))
    }
}
