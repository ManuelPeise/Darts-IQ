package de.dartsiq.dartvision.vision.calibration

import de.dartsiq.dartvision.geometry.Homography
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class AutoZoomTest {
    // Scheibe mittig, 2 px/mm: Radius 170 + 30 mm = 400 px; Bild 4080×3060 (halbe Höhe 1530)
    private val boardFromImage = Homography.similarity(2.0, 2040.0, 1530.0).inverse()

    @Test
    fun smallBoardIsZoomedUpToTheLimit() {
        val z = AutoZoom.suggest(boardFromImage, 170.0, 4080, 3060, 1.0, maxZoom = 1.5)
        assertEquals(1.5, z, 1e-9)
    }

    @Test
    fun largeBoardStaysAtOne() {
        val big = Homography.similarity(8.0, 2040.0, 1530.0).inverse() // 200 mm · 8 = 1600 px > halbe Höhe 1530
        val z = AutoZoom.suggest(big, 170.0, 4080, 3060, 1.0, maxZoom = 1.5)
        assertEquals(1.0, z, 1e-9)
    }

    @Test
    fun boardAtEdgeLimitsZoom() {
        // Scheibe weit rechts: Abstand zur Mitte begrenzt den Zoom
        val off = Homography.similarity(2.0, 3200.0, 1530.0).inverse() // rechter Rand bei 3600 px, Mitte 2040
        val z = AutoZoom.suggest(off, 170.0, 4080, 3060, 1.0, maxZoom = 1.5)
        assertEquals(2040.0 / 1560.0 * 0.92, z, 1e-6)
        assertTrue(AutoZoom.shouldChange(1.0, z))
    }
}
