package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardRing
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class ConnectionTest {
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
            assertEquals(field, fieldFromBackend(value.first, value.second))
        }
    }

    @Test
    fun `QR-Code liefert Serveradresse und Code`() {
        assertEquals(PairingLink("http://192.168.178.46:8080", "a-b_c"), PairingLink.parse(" http://192.168.178.46:8080/sensor?code=a-b_c "))
        assertEquals(PairingLink("https://darts.test", "a+b"), PairingLink.parse("https://darts.test/sensor?x=1&code=a%2Bb"))
        assertEquals("https://darts.test/iq", PairingLink.parse("https://darts.test/iq/sensor?code=x")?.baseUrl)
    }

    @Test
    fun `andere QR-Codes werden abgelehnt`() {
        for (text in listOf(
            "http://192.168.178.46:8080/pair?code=abc", "http://host/sensor", "http://host/sensor?code=", "WIFI:S:Netz;;", "ftp://host/sensor?code=a", "",
        )) {
            assertNull(text, PairingLink.parse(text))
        }
    }
}
