package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import kotlin.math.PI

class BoardDimensionsTest {

    private fun deg(d: Double) = Math.toRadians(d)

    @Test
    fun mainDirections() {
        assertEquals(20, BoardDimensions.sectorNumberAt(PI / 2))
        assertEquals(6, BoardDimensions.sectorNumberAt(0.0))
        assertEquals(3, BoardDimensions.sectorNumberAt(-PI / 2))
        assertEquals(11, BoardDimensions.sectorNumberAt(PI))
        assertEquals(11, BoardDimensions.sectorNumberAt(-PI))
    }

    @Test
    fun allSectorCentersMapToTheirNumber() {
        for (i in 0 until 20) {
            assertEquals(BoardDimensions.SECTORS[i], BoardDimensions.sectorNumberAt(BoardDimensions.sectorCenterAngle(i)))
            // auch eine volle Umdrehung weiter
            assertEquals(BoardDimensions.SECTORS[i], BoardDimensions.sectorNumberAt(BoardDimensions.sectorCenterAngle(i) + 2 * PI))
        }
    }

    @Test
    fun wiresSeparateNeighbouringSectors() {
        val eps = deg(0.01)
        for (i in 0 until 20) {
            val wire = BoardDimensions.wireAngle(i)
            assertEquals(BoardDimensions.SECTORS[i], BoardDimensions.sectorNumberAt(wire + eps))
            assertEquals(BoardDimensions.SECTORS[(i + 1) % 20], BoardDimensions.sectorNumberAt(wire - eps))
        }
    }

    @Test
    fun wireBetween20And1IsAt81Degrees() {
        assertEquals(81.0, Math.toDegrees(BoardDimensions.wireAngle(0)), 1e-9)
    }

    @Test
    fun ringRadiiAreIncreasing() {
        val r = BoardDimensions.RING_RADII
        for (i in 1 until r.size) assert(r[i] > r[i - 1])
        assertEquals(170.0, r.last(), 0.0)
    }
}
