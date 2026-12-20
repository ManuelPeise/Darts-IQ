package de.dartsiq.dartvision.camera

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class ExposureWatchTest {
    private val watch = ExposureWatch()

    private fun run(seconds: Int, brightness: Float, locked: Boolean = true) = repeat(seconds * 10) { watch.update(brightness, locked, 100) }

    @Test
    fun `nur eine anhaltende deutliche Aenderung zaehlt`() {
        run(10, 100f)
        run(60, 88f) // übliche Schwankung bei Tageslicht
        assertFalse(watch.isStale)
        run(3, 60f) // jemand steht vor der Kamera
        run(1, 100f)
        assertFalse(watch.isStale)
        run(5, 75f)
        assertTrue(watch.isStale)
    }

    @Test
    fun `nach dem Anpassen und ohne Sperre beginnt es neu`() {
        run(1, 100f)
        run(6, 50f)
        watch.reset()
        run(60, 50f)
        assertFalse(watch.isStale)
        run(60, 10f, locked = false)
        assertFalse(watch.isStale)
    }
}
