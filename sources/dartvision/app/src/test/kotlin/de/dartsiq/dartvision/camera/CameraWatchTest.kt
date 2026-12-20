package de.dartsiq.dartvision.camera

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Test

class CameraWatchTest {
    private val watch = CameraWatch()
    private var now = 0L
    private var frames = 0

    /** Lässt [seconds] Sekunden in Schritten von 0,5 s vergehen und liefert die Zeitpunkte der Verbindungsversuche. */
    private fun run(seconds: Int, delivering: Boolean, brightness: Float = 100f, foreground: Boolean = true): List<Long> {
        val attempts = ArrayList<Long>()
        repeat(seconds * 2) {
            now += 500
            if (delivering) frames += 15
            if (watch.update(now, frames, brightness, foreground)) attempts += now
        }
        return attempts
    }

    @Test
    fun `laufende Kamera ist in Ordnung`() {
        assertEquals(emptyList<Long>(), run(60, delivering = true))
        assertEquals(null, watch.failure)
    }

    @Test
    fun `Ausfall wird erkannt und mit wachsendem Abstand neu verbunden`() {
        run(10, delivering = true)
        assertEquals(listOf(15_000L, 20_000L, 30_000L, 50_000L, 80_000L), run(80, delivering = false))
        assertEquals(CameraWatch.Failure.NO_FRAMES, watch.failure)
        run(1, delivering = true)
        assertEquals(null, watch.failure)
    }

    @Test
    fun `kurze Pause ist kein Ausfall`() {
        run(5, delivering = true)
        assertEquals(emptyList<Long>(), run(4, delivering = false))
        assertEquals(null, watch.failure)
    }

    @Test
    fun `im Hintergrund steht die Kamera absichtlich`() {
        run(5, delivering = true)
        assertEquals(emptyList<Long>(), run(600, delivering = false, foreground = false))
        assertEquals(emptyList<Long>(), run(4, delivering = false))
        assertEquals(null, watch.failure)
    }

    @Test
    fun `schwarzes Bild wird gemeldet aber nicht neu verbunden`() {
        run(5, delivering = true)
        assertEquals(emptyList<Long>(), run(2, delivering = true, brightness = 2f))
        assertEquals(null, watch.failure)
        assertEquals(emptyList<Long>(), run(20, delivering = true, brightness = 2f))
        assertEquals(CameraWatch.Failure.DARK, watch.failure)
        run(1, delivering = true)
        assertEquals(null, watch.failure)
        assertFalse(watch.update(now, frames, 100f, true))
    }
}
