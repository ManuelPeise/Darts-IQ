package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test

class BoardProfileNominalTest {
    private val profile = BoardProfile(tripleCenterMm = 101.6)

    @Test
    fun `Feld bleibt bei der Umrechnung auf Normmasse gleich`() {
        for (r in listOf(3.0, 12.0, 60.0, 97.7, 101.6, 105.5, 106.5, 140.0, 162.5, 169.9, 180.0)) {
            val p = Point2(r * 0.6, r * 0.8)
            assertEquals(BoardField.at(p, profile), BoardField.at(profile.toNominal(p), BoardProfile.NOMINAL), "Radius $r")
        }
    }

    @Test
    fun `Umrechnung ist umkehrbar`() {
        val p = Point2(-70.0, 72.0)
        assertEquals(0.0, profile.fromNominal(profile.toNominal(p)).distanceTo(p), 1e-9)
    }
}
