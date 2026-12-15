package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import kotlin.math.cos
import kotlin.math.sin

class BoardFieldTest {
    private val profile = BoardProfile.NOMINAL

    private fun at(r: Double, sectorIndex: Int): BoardField {
        val a = BoardDimensions.sectorCenterAngle(sectorIndex)
        return BoardField.at(Point2(r * cos(a), r * sin(a)), profile)
    }

    @Test
    fun ringsAndScores() {
        assertEquals("DB", at(3.0, 0).label)
        assertEquals(50, at(3.0, 0).score)
        assertEquals("SB", at(10.0, 0).label)
        assertEquals(25, at(10.0, 0).score)
        assertEquals("S20", at(50.0, 0).label)
        assertEquals("T20", at(103.0, 0).label)
        assertEquals(60, at(103.0, 0).score)
        assertEquals("S20", at(130.0, 0).label)
        assertEquals("D20", at(166.0, 0).label)
        assertEquals(40, at(166.0, 0).score)
        assertEquals("Miss", at(175.0, 0).label)
        assertEquals(0, at(175.0, 0).score)
    }

    @Test
    fun everySectorAtTriple() {
        for (i in 0 until 20) {
            val f = at(103.0, i)
            assertEquals(BoardRing.TRIPLE, f.ring)
            assertEquals(BoardDimensions.SECTORS[i], f.sector)
        }
    }

    @Test
    fun ringBoundariesFollowProfile() {
        val p = BoardProfile(tripleCenterMm = 101.6, tripleWidthMm = 9.7, doubleWidthMm = 9.7)
        val a = BoardDimensions.sectorCenterAngle(0)
        fun f(r: Double) = BoardField.at(Point2(r * cos(a), r * sin(a)), p).label
        assertEquals("S20", f(96.6))
        assertEquals("T20", f(96.8))
        assertEquals("T20", f(106.4))
        assertEquals("S20", f(106.5))
        assertEquals("D20", f(170.8))
        assertEquals("Miss", f(170.9))
    }
}
