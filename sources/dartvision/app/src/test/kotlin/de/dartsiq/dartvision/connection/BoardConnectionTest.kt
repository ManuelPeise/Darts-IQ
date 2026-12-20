package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardRing
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.cancelChildren
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException
import java.util.UUID

class BoardConnectionTest {
    private class FakeStore(override var pairing: Pairing?) : PairingStore {
        override var callerCursor: CallerCursor? = null
    }

    private class FakeApi : BackendApi {
        val sent = ArrayList<String>()
        val ages = ArrayList<Long>()
        val heartbeats = ArrayList<Heartbeat>()
        var tokens = 0
        var validToken = "t1"

        /** Wird vor jedem Senden aufgerufen und kann einen Fehler werfen. */
        var onSend: (attempt: Int) -> Unit = {}
        var onHeartbeat: () -> Unit = {}
        var onToken: () -> Unit = {}
        var corrections = emptyList<BoardCorrection>()
        var emptyBoardRequest: String? = null
        private var attempts = 0

        /** Antworten auf Ansage-Anfragen; null = Verbindung bricht ab. Sind alle verbraucht, wartet die Anfrage. */
        val batches = ArrayDeque<AnnouncementBatch?>()
        val cursors = ArrayList<CallerCursor?>()

        override suspend fun announcements(baseUrl: String, accessToken: String, after: CallerCursor?): AnnouncementBatch {
            check(accessToken)
            cursors += after
            if (batches.isEmpty()) awaitCancellation()
            return batches.removeFirst() ?: throw IOException("weg")
        }

        /** Spielstände; null = Verbindung bricht ab. Sind alle verbraucht, wartet die Anfrage. */
        val games = ArrayDeque<(() -> BoardGame?)>()
        val known = ArrayList<Long?>()

        override suspend fun game(baseUrl: String, accessToken: String, known: BoardGame?): BoardGame? {
            check(accessToken)
            this.known += known?.version
            if (games.isEmpty()) awaitCancellation()
            return games.removeFirst()()
        }

        override suspend fun claim(baseUrl: String, code: String, name: String): ClaimedBoard {
            if (code == "alt") throw BackendException(400, "Der Code ist abgelaufen.")
            if (code == "offline") throw IOException("kein Netz")
            return ClaimedBoard("neu", "Keller")
        }

        override suspend fun accessToken(baseUrl: String, sensorToken: String): String {
            onToken()
            tokens++
            return validToken
        }

        private fun check(token: String) {
            if (token != validToken) throw BackendException(401, "abgelaufen")
        }

        override suspend fun heartbeat(baseUrl: String, accessToken: String, request: Heartbeat): HeartbeatReply {
            check(accessToken)
            onHeartbeat()
            heartbeats += request
            return HeartbeatReply("Board", true, corrections, "c${heartbeats.size}", emptyBoardRequest).also { corrections = emptyList() }
        }

        override suspend fun sendDart(baseUrl: String, accessToken: String, dart: BoardEvent.Dart, ageMs: Long) {
            check(accessToken)
            onSend(++attempts)
            sent += dart.field.label
            ages += ageMs
        }

        override suspend fun sendRoundEnd(baseUrl: String, accessToken: String, event: BoardEvent.RoundEnd) {
            check(accessToken)
            onSend(++attempts)
            sent += "Ende"
        }
    }

    private val api = FakeApi()
    private val store = FakeStore(Pairing("http://board", "geheim", "Board"))
    private val status = MutableStateFlow(SensorStatus(SensorState.RUNNING))
    private val corrections = ArrayList<BoardCorrection>()
    private val said = ArrayList<String>()
    private var emptied = 0
    private var now = 0L
    private val round = UUID.randomUUID()

    private fun dart(field: Int, atNs: Long = now) =
        BoardEvent.Dart(UUID.randomUUID(), round, BoardField(BoardRing.TRIPLE, field), false, null, atNs)

    private fun test(allowHttp: Boolean = true, block: suspend CoroutineScope.(BoardConnection) -> Unit) = runBlocking {
        val connection = BoardConnection(
            api, store, this, status, "S24", allowHttp, { corrections += it },
            onAnnouncements = { items, new -> said += (if (new) "neu:" else "") + items.joinToString { it.text } },
            onEmptyBoard = { emptied++ }, log = {}, nowNs = { now },
            timing = BoardConnection.Timing(heartbeatMs = 40, rejectedMs = 40, retryMs = listOf(5)),
        )
        try {
            block(connection)
        } finally {
            coroutineContext.cancelChildren()
        }
    }

    private suspend fun until(condition: () -> Boolean) = withTimeout(2_000) { while (!condition()) delay(2) }

    @Test
    fun `Scheibe ist leer vom Board gilt je Meldung einmal`() = test {
        api.emptyBoardRequest = "a"
        until { emptied == 1 }
        val seen = api.heartbeats.size
        until { api.heartbeats.size >= seen + 2 }
        assertEquals(1, emptied)

        api.emptyBoardRequest = "b"
        until { emptied == 2 }
    }

    @Test
    fun `sendet der Reihe nach und wiederholt bei Netzfehler und Konflikt`() = test { c ->
        api.onSend = { n ->
            if (n == 1) throw IOException("weg")
            if (n == 2) throw BackendException(409, "Konflikt")
            if (n == 3) throw BackendException(502, "Proxy")
        }
        c.send(dart(20))
        c.send(dart(19))
        c.send(BoardEvent.RoundEnd(round))
        until { api.sent.size == 3 }
        assertEquals(listOf("T20", "T19", "Ende"), api.sent)
    }

    @Test
    fun `Alter wird beim Senden berechnet, nicht beim Einreihen`() = test { c ->
        api.onSend = { n -> if (n == 1) { now = 12_000_000_000; throw IOException("weg") } }
        c.send(dart(20, atNs = 0))
        until { api.sent.size == 1 }
        assertEquals(listOf(12_000L), api.ages)
    }

    @Test
    fun `ungueltiger Dart blockiert die folgenden nicht`() = test { c ->
        api.onSend = { n -> if (n == 1) throw BackendException(400, "Feld gibt es nicht") }
        c.send(dart(20))
        c.send(dart(19))
        until { api.sent.size == 1 }
        assertEquals(listOf("T19"), api.sent)
    }

    @Test
    fun `zu alte Darts werden verworfen`() = test { c ->
        api.onSend = { n -> if (n == 1) { now = 11 * 60_000_000_000; throw IOException("weg") } }
        c.send(dart(20, atNs = 0))
        c.send(BoardEvent.Dart(UUID.randomUUID(), round, BoardField(BoardRing.SINGLE, 1), false, null, 11 * 60_000_000_000))
        until { api.sent.size == 1 }
        assertEquals(listOf("S1"), api.sent)
    }

    @Test
    fun `abgelaufenes Zugangstoken wird einmal erneuert`() = test { c ->
        until { c.info.value.state == ConnectionState.CONNECTED }
        api.validToken = "t2"
        c.send(dart(20))
        until { api.sent.size == 1 && api.heartbeats.size > 2 }
        assertEquals(2, api.tokens)
        assertEquals(ConnectionState.CONNECTED, c.info.value.state)
    }

    @Test
    fun `entfernte Kamera wird gemeldet, Ausfall nur als Wiederverbinden`() = test { c ->
        until { c.info.value.state == ConnectionState.CONNECTED }
        api.onHeartbeat = { throw IOException("weg") }
        until { c.info.value.state == ConnectionState.RECONNECTING }
        api.onHeartbeat = {}
        until { c.info.value.state == ConnectionState.CONNECTED }
        api.validToken = "anderes"
        api.onToken = { throw BackendException(401, "entfernt") }
        until { c.info.value.state == ConnectionState.REJECTED }
        assertTrue(c.info.value.isPaired)
    }

    @Test
    fun `Zustandswechsel wird sofort gemeldet, im Hintergrund nichts`() = test { c ->
        until { api.heartbeats.size == 1 }
        status.value = SensorStatus(SensorState.ERROR, "Kamera weg")
        until { api.heartbeats.lastOrNull()?.status?.problem == "Kamera weg" }
        c.setForeground(false)
        delay(60)
        val n = api.heartbeats.size
        delay(120)
        assertEquals(n, api.heartbeats.size)
    }

    @Test
    fun `Korrekturen kommen an und der Zeiger wandert mit`() = test {
        val correction = BoardCorrection(UUID.randomUUID(), null)
        api.corrections = listOf(correction)
        until { api.heartbeats.size == 2 }
        assertEquals(listOf(correction), corrections)
        assertNull(api.heartbeats[0].correctionsCursor)
        assertEquals("c1", api.heartbeats[1].correctionsCursor)
    }

    private fun batch(game: Long, cursor: Int, vararg texts: String) =
        AnnouncementBatch(CallerCursor(game, cursor), texts.map { Announcement(it, false) })

    @Test
    fun `Ansagen kommen einmal, auch nach Abbruch`() {
        api.batches += listOf(batch(5, 1, "Game On!"), null, batch(5, 1), batch(5, 2, "Bust!"), batch(6, 1, "Game On!"), AnnouncementBatch(null, emptyList()))
        test { until { api.batches.isEmpty() && api.cursors.size == 7 } }
        assertEquals(listOf("neu:Game On!", "Bust!", "neu:Game On!", "neu:"), said)
        assertEquals(listOf(null, CallerCursor(5, 1), CallerCursor(5, 1), CallerCursor(5, 1), CallerCursor(5, 2), CallerCursor(6, 1), null), api.cursors)
    }

    @Test
    fun `nach Neustart der App geht es beim Merker weiter`() {
        store.callerCursor = CallerCursor(5, 7)
        api.batches += batch(5, 8, "Sixty")
        test { until { said.size == 1 } }
        assertEquals(CallerCursor(5, 7), api.cursors.first())
        assertEquals(listOf("Sixty"), said)
        assertEquals(CallerCursor(5, 8), store.callerCursor)
    }

    private fun game(version: Long) = BoardGame(5, version, "501", false, false, emptyList(), null, null)

    @Test
    fun `Spielstand folgt dem Board und uebersteht einen Netzfehler`() {
        api.games += listOf({ game(1) }, { throw IOException("weg") }, { game(2) })
        test { c ->
            until { api.known.size == 4 }
            assertEquals(2L, c.game.value?.version)
            assertEquals(listOf(null, 1L, 1L, 2L), api.known)
            c.disconnect()
            assertNull(c.game.value)
        }
    }

    @Test
    fun `geschlossenes Spiel verschwindet aus der Anzeige`() {
        api.games += listOf({ game(1) }, { null })
        test { c ->
            until { api.known.size == 3 }
            assertNull(c.game.value)
        }
    }

    @Test
    fun `koppeln, Fehler erklaeren und trennen`() = test { c ->
        assertNotNull(c.connect("http://board/pair?code=a"))
        assertEquals("Der Code ist abgelaufen.", c.connect("http://board/sensor?code=alt"))
        assertTrue(c.connect("http://board/sensor?code=offline")!!.contains("WLAN"))
        assertEquals("geheim", store.pairing?.sensorToken)

        assertNull(c.connect("http://neu/sensor?code=gut"))
        assertEquals(Pairing("http://neu", "neu", "Keller"), store.pairing)

        c.disconnect()
        assertNull(store.pairing)
        assertFalse(c.info.value.isPaired)
        c.send(dart(20))
        delay(30)
        assertEquals(0, api.sent.size)
    }

    @Test
    fun `Release koppelt nicht unverschluesselt`() = test(allowHttp = false) { c ->
        assertTrue(c.connect("http://board/sensor?code=gut")!!.contains("https"))
        assertNull(c.connect("https://board/sensor?code=gut"))
    }
}
