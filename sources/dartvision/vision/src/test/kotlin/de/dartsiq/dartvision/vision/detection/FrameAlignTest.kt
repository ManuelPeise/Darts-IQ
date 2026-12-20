package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import kotlin.math.cos
import kotlin.math.sin

class FrameAlignTest {
    private val size = 600

    /** 1,5 px/mm, Mitte der Scheibe im Bild bei (300, 300). */
    private val before = Homography(doubleArrayOf(1 / 1.5, 0.0, -200.0, 0.0, -1 / 1.5, 200.0, 0.0, 0.0, 1.0))

    /** Kamera verschoben und leicht gedreht. */
    private val after = Math.toRadians(1.0).let { a ->
        before * Homography(doubleArrayOf(cos(a), -sin(a), -24.0, sin(a), cos(a), 19.0, 0.0, 0.0, 1.0))
    }

    /** Scheibe mit Ringen und Feldern, wahlweise mit einem dunklen Dart bei x = 60…110 mm. */
    private fun photo(calibration: Homography, dart: Boolean = false, edge: Int = 0): RgbFrame {
        val w = size - 2 * edge
        return RgbFrame(w, w, IntArray(w * w) { pixel(calibration.map(Point2((it % w + edge).toDouble(), (it / w + edge).toDouble())), dart) }, edge, edge)
    }

    private fun pixel(p: Point2, dart: Boolean): Int {
        val ring = (p.length / 30).toInt()
        val sector = if (p.x * p.y > 0) 1 else 0
        val v = if (dart && p.x in 60.0..110.0 && p.y in 20.0..32.0) 0 else 90 + 80 * ((ring + sector) % 2)
        return (v shl 16) or (v shl 8) or v
    }

    @Test
    fun `nach einer Kamerabewegung bleibt nur der neue Dart uebrig`() {
        // Am Bildrand fehlen dem alten Foto Pixel, daher nur der Bereich der Scheibe
        val edge = 50
        val aligned = FrameAlign.align(photo(before), before, after, edge, edge, size - 2 * edge, size - 2 * edge)

        assertTrue(BoardChange.largest(photo(before), photo(after)) > 300, "ohne Umrechnen wirkt die Scheibe verändert")
        assertTrue(BoardChange.largest(aligned, photo(after, edge = edge)) < 20)
        assertTrue(BoardChange.largest(aligned, photo(after, dart = true, edge = edge)) > 200)
    }

    @Test
    fun `Versatz am Rand der Scheibe`() {
        assertEquals(0.0, FrameAlign.shiftPx(before, before), 1e-6)
        assertTrue(FrameAlign.shiftPx(before, after) > 20)
    }

    @Test
    fun `Grenzen schrumpfen nur bei kleiner Scheibe`() {
        val params = DetectionParams()
        assertEquals(params, params.forResolution(5.0))
        assertEquals(params.minArea / 4, params.forResolution(BoardScale.CHECKED_PX_PER_MM / 2).minArea)
        assertEquals(300, BoardChange.minDartPixels(5.0))
        assertEquals(75, BoardChange.minDartPixels(BoardScale.CHECKED_PX_PER_MM / 2))
        assertEquals(1.5, before.pxPerMm(), 1e-6)
    }
}
