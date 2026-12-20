package de.dartsiq.dartvision.vision.monitor

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class BoardWatchTest {
    /** Muster mit weichen Kanten, um [shift] Vorschau-Pixel verschoben. */
    private fun board(shift: Double = 0.0) = LumaThumbnail(320, 240, ByteArray(320 * 240) {
        val x = it % 320 - shift
        val y = it / 320
        (120 + 50 * kotlin.math.sin(x / 5.0) + 30 * kotlin.math.sin(y / 7.0)).toInt().toByte()
    })

    @Test
    fun `Ziehen bleibt nicht haengen, wenn noch Wuerfe fehlen`() {
        // Hand im Bild, aber nichts gezogen
        assertEquals(PullStep.NOTHING_PULLED, PullCheck.next(PhotoContent.UNCHANGED, resolve = false, dartsInRound = 2))
        // Ein Dart ist herausgefallen oder ein neuer steckt: erst entscheiden, wenn niemand mehr an der Scheibe ist
        assertEquals(PullStep.KEEP_PULLING, PullCheck.next(PhotoContent.DARTS, resolve = false, dartsInRound = 2))
        assertEquals(PullStep.COUNT, PullCheck.next(PhotoContent.DARTS, resolve = true, dartsInRound = 2))
        assertEquals(PullStep.KEEP_PULLING, PullCheck.next(PhotoContent.HAND, resolve = true, dartsInRound = 2))
    }

    @Test
    fun `nach drei Darts zaehlt erst nach dem Ziehen wieder einer`() {
        assertEquals(PullStep.KEEP_PULLING, PullCheck.next(PhotoContent.DARTS, resolve = true, dartsInRound = 3))
    }

    @Test
    fun `gezogene Darts sind leer, auch wenn sich viel aendert`() {
        assertEquals(PhotoContent.EMPTY, PhotoCheck.classify(1053, 0))
        assertEquals(PhotoContent.EMPTY, PhotoCheck.classify(3146, 2))
    }

    @Test
    fun `Hand und Darts werden unterschieden`() {
        assertEquals(PhotoContent.HAND, PhotoCheck.classify(873, 900))
        assertEquals(PhotoContent.DARTS, PhotoCheck.classify(635, 911))
        assertEquals(PhotoContent.DARTS, PhotoCheck.classify(11, 11))
        assertEquals(PhotoContent.UNCHANGED, PhotoCheck.classify(3, 120))
        assertEquals(PhotoContent.DARTS, PhotoCheck.classify(null, null))
    }

    private fun ticks(d: SettleDetector, n: Int, motion: Float, shift: (Int) -> Double = { 0.0 }) =
        (0 until n).indexOfFirst { d.update(motion, board(shift(it)), 250) }

    @Test
    fun `ruhiges Bild ist nach zwei Sekunden bereit`() {
        val d = SettleDetector()
        assertEquals(7, ticks(d, 20, 0.17f))
        assertFalse(d.timedOut)
    }

    @Test
    fun `leichte Unruhe und Wandern verzoegern bis zum Zeitablauf`() {
        val noisy = SettleDetector()
        assertTrue(ticks(noisy, 200, 0.3f) in 79..90)
        assertTrue(noisy.timedOut)
        val drifting = SettleDetector()
        assertTrue(ticks(drifting, 200, 0.16f) { it * 0.03 } in 79..90)
    }
}
