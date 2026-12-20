package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardRing
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Test

class ConnectionTest {
    @Test
    fun `lokaler Betrieb bleibt immer unverbunden`() {
        val service = LocalConnectionService()
        runBlocking { service.connect("code") }
        assertEquals(ConnectionState.NOT_CONNECTED, service.state.value)
        runBlocking { service.disconnect() }
        assertEquals(ConnectionState.NOT_CONNECTED, service.state.value)
    }

    @Test
    fun `Felder passen zum Backend und ergeben dieselben Punkte`() {
        val expected = mapOf(
            BoardField(BoardRing.MISS, 0) to (0 to 1),
            BoardField(BoardRing.OUTER_BULL, 0) to (25 to 1),
            BoardField(BoardRing.DOUBLE_BULL, 0) to (25 to 2),
            BoardField(BoardRing.SINGLE, 5) to (5 to 1),
            BoardField(BoardRing.DOUBLE, 16) to (16 to 2),
            BoardField(BoardRing.TRIPLE, 20) to (20 to 3),
        )
        for ((field, value) in expected) {
            assertEquals(value, field.toBackend())
            assertEquals(field.score, value.first * value.second)
        }
    }
}
