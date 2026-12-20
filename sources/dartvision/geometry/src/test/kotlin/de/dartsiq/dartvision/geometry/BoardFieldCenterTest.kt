package de.dartsiq.dartvision.geometry

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test

class BoardFieldCenterTest {
    @Test
    fun `Mitte liegt im eigenen Feld`() {
        val profile = BoardProfile.NOMINAL
        val fields = BoardDimensions.SECTORS.flatMap { s ->
            listOf(BoardRing.SINGLE, BoardRing.DOUBLE, BoardRing.TRIPLE).map { BoardField(it, s) }
        } + listOf(BoardRing.DOUBLE_BULL, BoardRing.OUTER_BULL, BoardRing.MISS).map { BoardField(it, 0) }
        fields.forEach { assertEquals(it, BoardField.at(it.center(profile), profile)) }
    }
}
