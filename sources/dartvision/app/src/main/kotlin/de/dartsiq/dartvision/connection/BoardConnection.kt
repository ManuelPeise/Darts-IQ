package de.dartsiq.dartvision.connection

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withTimeoutOrNull
import java.io.IOException

/**
 * Verbindung zum Board: meldet regelmäßig den Zustand und sendet Darts einzeln und streng der Reihe nach.
 * Ein Netzfehler hält nur das Senden auf; die Warteschlange wird nachgeholt, sobald der Server wieder antwortet.
 *
 * Alle Aufrufe und [scope] laufen auf demselben Thread (Main), daher ohne weitere Sperren.
 */
class BoardConnection(
    private val api: BackendApi,
    private val store: PairingStore,
    private val scope: CoroutineScope,
    /** Aktueller Zustand der App; eine Änderung wird sofort gemeldet. */
    private val status: StateFlow<SensorStatus>,
    /** Anzeigename am Board, z. B. das Handymodell. */
    private val deviceName: String,
    /** Unverschlüsselte Server erlauben (nur Entwickler-Builds im Heimnetz). */
    private val allowHttp: Boolean,
    /** Korrekturen vom Board; null, wenn sie hier niemand braucht. */
    private val onCorrection: ((BoardCorrection) -> Unit)?,
    /** Ansagen des Backends; der zweite Wert ist true, wenn am Board ein anderes Spiel geöffnet wurde. */
    private val onAnnouncements: (List<Announcement>, Boolean) -> Unit,
    /** Am Board wurde „Scheibe ist leer“ gemeldet. */
    private val onEmptyBoard: () -> Unit,
    private val log: (String) -> Unit,
    private val nowNs: () -> Long = System::nanoTime,
    private val timing: Timing = Timing(),
) : ConnectionService {

    data class Timing(
        /** Das Board hält die Kamera nach 15 s ohne Meldung für getrennt. */
        val heartbeatMs: Long = 5_000,
        /** Solange das Board „Scheibe ist leer“ anbietet: Der Druck auf den Knopf soll schnell ankommen. */
        val waitingMs: Long = 1_000,
        /** Nach einer Ablehnung (entfernt, gesperrt) nur noch selten nachfragen. */
        val rejectedMs: Long = 30_000,
        val retryMs: List<Long> = listOf(300, 1_000, 2_000, 5_000),
        /** Ohne Netz: Ältere Darts verwerfen, am Board sind sie längst von Hand eingetragen. */
        val maxAgeMs: Long = 10 * 60_000,
        /** Der Server antwortet, nimmt die Anfrage aber nicht an: früher aufgeben, sonst blockiert ein Dart alle folgenden. */
        val maxAgeRefusedMs: Long = 2 * 60_000,
    )

    private class Queued(val event: BoardEvent, val sinceNs: Long)

    private val _info = MutableStateFlow(ConnectionInfo())
    override val info: StateFlow<ConnectionInfo> = _info.asStateFlow()

    private val _game = MutableStateFlow<BoardGame?>(null)
    override val game: StateFlow<BoardGame?> = _game.asStateFlow()

    private val foreground = MutableStateFlow(true)
    private val queue = ArrayDeque<Queued>()
    private val wake = Channel<Unit>(Channel.CONFLATED)
    private var jobs: List<Job> = emptyList()

    private val tokenMutex = Mutex()
    private var accessToken: String? = null
    private var correctionsCursor: String? = null
    private var emptyBoardRequest: String? = null

    init {
        store.pairing?.let { start(it) }
    }

    /** App im Hintergrund: Die Kamera steht, also keine Zustandsmeldungen; offene Darts gehen noch raus. */
    fun setForeground(on: Boolean) {
        foreground.value = on
    }

    fun send(event: BoardEvent) {
        if (jobs.isEmpty()) return
        queue += Queued(event, (event as? BoardEvent.Dart)?.photoAtNs ?: nowNs())
        wake.trySend(Unit)
    }

    override suspend fun connect(qrText: String): String? {
        val link = PairingLink.parse(qrText) ?: return "Das ist nicht der QR-Code „Kamera koppeln“ vom Board."
        if (!link.isEncrypted && !allowHttp) return "Diese Version verbindet sich nur verschlüsselt (https)."

        val before = _info.value
        _info.value = before.copy(state = ConnectionState.CONNECTING)
        val claimed = try {
            api.claim(link.baseUrl, link.code, deviceName)
        } catch (e: BackendException) {
            log("Koppeln abgelehnt (${e.status})")
            _info.value = before
            return e.message ?: "Das Board hat die Kopplung abgelehnt."
        } catch (e: IOException) {
            log("Koppeln fehlgeschlagen: ${e.javaClass.simpleName}")
            _info.value = before
            return "Der Server ist nicht erreichbar. Ist das Handy im selben WLAN wie das Board?"
        }
        val pairing = Pairing(link.baseUrl, claimed.sensorToken, claimed.boardName)
        store.pairing = pairing
        stop()
        start(pairing)
        log("Mit Board „${claimed.boardName}“ gekoppelt")
        return null
    }

    override fun disconnect() {
        stop()
        store.pairing = null
        _info.value = ConnectionInfo()
        log("Kopplung entfernt")
    }

    private fun start(pairing: Pairing) {
        _info.value = ConnectionInfo(ConnectionState.CONNECTING, pairing.boardName)
        jobs = listOf(
            scope.launch { heartbeatLoop(pairing) },
            scope.launch { sendLoop(pairing) },
            scope.launch { announceLoop(pairing) },
            scope.launch { gameLoop(pairing) },
        )
    }

    private fun stop() {
        jobs.forEach { it.cancel() }
        jobs = emptyList()
        queue.clear()
        accessToken = null
        correctionsCursor = null
        _game.value = null
    }

    private suspend fun heartbeatLoop(pairing: Pairing) {
        while (true) {
            foreground.first { it }
            val sent = status.value
            var wait = if (sent.state == SensorState.WAITING_FOR_EMPTY) timing.waitingMs else timing.heartbeatMs
            val next = try {
                val reply = authorized(pairing) { token ->
                    api.heartbeat(pairing.baseUrl, token, Heartbeat(sent, onCorrection != null, correctionsCursor))
                }
                reply.corrections.forEach { onCorrection?.invoke(it) }
                correctionsCursor = reply.correctionsCursor ?: correctionsCursor
                // Das Board wiederholt die Meldung eine Weile, falls eine Antwort verloren geht
                if (reply.emptyBoardRequest != null && reply.emptyBoardRequest != emptyBoardRequest) {
                    emptyBoardRequest = reply.emptyBoardRequest
                    log("Scheibe am Board als leer gemeldet")
                    onEmptyBoard()
                }
                ConnectionInfo(ConnectionState.CONNECTED, reply.boardName, reply.isGameOpen)
            } catch (e: BackendException) {
                if (e.status == UNAUTHORIZED) {
                    wait = timing.rejectedMs
                    ConnectionInfo(ConnectionState.REJECTED, pairing.boardName)
                } else {
                    ConnectionInfo(ConnectionState.RECONNECTING, pairing.boardName)
                }
            } catch (e: IOException) {
                ConnectionInfo(ConnectionState.RECONNECTING, pairing.boardName)
            }
            if (next.state != _info.value.state) log("Verbindung: ${next.state.text}")
            _info.value = next
            withTimeoutOrNull(wait) { status.first { it != sent } }
        }
    }

    /**
     * Holt die Ansagen mit einer offenen Anfrage. Der Merker wandert vor dem Sprechen weiter: Nach einem Abbruch fehlt
     * höchstens eine Ansage, doppelt kommt keine. Zu alte lässt der Server weg.
     */
    private suspend fun announceLoop(pairing: Pairing) {
        while (true) {
            foreground.first { it }
            val before = store.callerCursor
            try {
                val batch = authorized(pairing) { token -> api.announcements(pairing.baseUrl, token, before) }
                val isNewGame = batch.cursor?.gameId != before?.gameId
                if (batch.cursor != null && batch.cursor != before) store.callerCursor = batch.cursor
                // Ohne geöffnetes Spiel antwortet der Server sofort, solange noch ein Merker mitgeht
                if (batch.cursor == null) store.callerCursor = null
                if (foreground.value && (batch.items.isNotEmpty() || isNewGame)) onAnnouncements(batch.items, isNewGame)
            } catch (e: BackendException) {
                delay(if (e.status == UNAUTHORIZED) timing.rejectedMs else timing.heartbeatMs)
            } catch (e: IOException) {
                delay(timing.retryMs.last())
            }
        }
    }

    /** Hält den Spielstand für die Anzeige aktuell. Bei einem Ausfall bleibt der letzte Stand stehen, die Statuszeile zeigt es. */
    private suspend fun gameLoop(pairing: Pairing) {
        while (true) {
            foreground.first { it }
            try {
                _game.value = authorized(pairing) { token -> api.game(pairing.baseUrl, token, _game.value) }
            } catch (e: BackendException) {
                if (e.status == UNAUTHORIZED) _game.value = null
                delay(if (e.status == UNAUTHORIZED) timing.rejectedMs else timing.heartbeatMs)
            } catch (e: IOException) {
                delay(timing.retryMs.last())
            }
        }
    }

    private suspend fun sendLoop(pairing: Pairing) {
        var failures = 0
        while (true) {
            val head = queue.firstOrNull()
            if (head == null) {
                wake.receive()
                continue
            }
            val refused = try {
                authorized(pairing) { token -> transmit(pairing, token, head.event) }
                queue.remove(head)
                failures = 0
                continue
            } catch (e: BackendException) {
                if (e.status in FINAL_ERRORS) {
                    log("${describe(head.event)} abgelehnt (${e.status}): ${e.message}")
                    queue.remove(head)
                    continue
                }
                true
            } catch (e: IOException) {
                false
            }
            if (ageMs(head.sinceNs) > if (refused) timing.maxAgeRefusedMs else timing.maxAgeMs) {
                log("${describe(head.event)} zu alt, verworfen")
                queue.remove(head)
                continue
            }
            delay(timing.retryMs[minOf(failures++, timing.retryMs.lastIndex)])
        }
    }

    private suspend fun transmit(pairing: Pairing, token: String, event: BoardEvent) = when (event) {
        is BoardEvent.Dart -> api.sendDart(pairing.baseUrl, token, event, ageMs(event.photoAtNs))
        is BoardEvent.RoundEnd -> api.sendRoundEnd(pairing.baseUrl, token, event)
    }

    private fun ageMs(sinceNs: Long) = ((nowNs() - sinceNs) / 1_000_000).coerceAtLeast(0)

    private fun describe(event: BoardEvent) = when (event) {
        is BoardEvent.Dart -> "Dart ${event.field.label}"
        is BoardEvent.RoundEnd -> "Ende der Aufnahme"
    }

    /** Führt [call] mit gültigem Zugangstoken aus; nach einem 401 genau einmal mit einem neuen. */
    private suspend fun <T> authorized(pairing: Pairing, call: suspend (String) -> T): T {
        val token = currentToken(pairing, rejected = null)
        return try {
            call(token)
        } catch (e: BackendException) {
            if (e.status != UNAUTHORIZED) throw e
            call(currentToken(pairing, rejected = token))
        }
    }

    /** Zustandsmeldung und Senden laufen nebeneinander: Nur einer holt ein neues Token. */
    private suspend fun currentToken(pairing: Pairing, rejected: String?): String = tokenMutex.withLock {
        accessToken?.takeIf { it != rejected }
            ?: api.accessToken(pairing.baseUrl, pairing.sensorToken).also { accessToken = it }
    }

    private companion object {
        const val UNAUTHORIZED = 401

        /** Wiederholen hilft nicht: ungültige Anfrage oder falsche Rolle. */
        val FINAL_ERRORS = setOf(400, 403, 422)
    }
}
