package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardRing

/** REST-Zugriff auf Darts-IQ. Netzfehler kommen als IOException, abgelehnte Anfragen als [BackendException]. */
interface BackendApi {
    /** Kopplungscode einlösen. */
    suspend fun claim(baseUrl: String, code: String, name: String): ClaimedBoard

    /** Sensor-Token gegen kurzlebiges Zugangstoken tauschen. */
    suspend fun accessToken(baseUrl: String, sensorToken: String): String

    suspend fun heartbeat(baseUrl: String, accessToken: String, request: Heartbeat): HeartbeatReply

    /** Neue Ansagen; der Server antwortet erst, wenn es welche gibt, spätestens nach 20 s. [after] null = von vorn. */
    suspend fun announcements(baseUrl: String, accessToken: String, after: CallerCursor?): AnnouncementBatch

    /** Spielstand am Board; der Server antwortet bei einer Änderung gegenüber [known], spätestens nach 20 s. null = kein Spiel offen. */
    suspend fun game(baseUrl: String, accessToken: String, known: BoardGame?): BoardGame?

    /** [ageMs]: Zeit seit dem Foto, bei jedem Versuch neu (die Uhren von App und Server sind nicht gleich). */
    suspend fun sendDart(baseUrl: String, accessToken: String, dart: BoardEvent.Dart, ageMs: Long)

    suspend fun sendRoundEnd(baseUrl: String, accessToken: String, event: BoardEvent.RoundEnd)
}

/** Bis zu welcher Ansage eines Spiels schon gesprochen wurde. */
data class CallerCursor(val gameId: Long, val sequence: Int)

/** Fertiger englischer Text aus dem Backend. */
data class Announcement(
    val text: String,
    /** Aufruf des nächsten Spielers; entfällt, wenn schon eine neuere Ansage wartet. */
    val isPlayerCall: Boolean,
)

/** [cursor] null: Am Board ist kein Spiel geöffnet. */
data class AnnouncementBatch(val cursor: CallerCursor?, val items: List<Announcement>)

class BackendException(val status: Int, message: String) : Exception(message)

data class ClaimedBoard(val sensorToken: String, val boardName: String)

data class Heartbeat(
    val status: SensorStatus,
    /** Korrekturen vom Board mitliefern (nur sinnvoll, wenn die Sitzung gespeichert wird). */
    val wantsCorrections: Boolean,
    /** Wert aus der letzten Antwort; null beim ersten Mal. */
    val correctionsCursor: String?,
)

data class HeartbeatReply(
    val boardName: String,
    /** Am Board ist ein Spiel geöffnet. */
    val isGameOpen: Boolean,
    val corrections: List<BoardCorrection>,
    val correctionsCursor: String?,
    /** Kennung der letzten Meldung „Scheibe ist leer“ am Board; null = keine offen. */
    val emptyBoardRequest: String? = null,
)

/** Zustand der App für das Board. Namen wie SensorStateEnum im Backend. */
enum class SensorState(val wireName: String) {
    STARTING("Starting"), CALIBRATING("Calibrating"), READY("Ready"), RUNNING("Running"), PAUSED("Paused"), ERROR("Error"),

    /** Wartet ungewöhnlich lange auf die leere Scheibe und zählt so lange nichts. */
    WAITING_FOR_EMPTY("WaitingForEmpty")
}

/** [problem]: Ursache einer Störung, für Spieler formuliert. */
data class SensorStatus(val state: SensorState, val problem: String? = null)

/** Feld als Segment und Multiplikator, wie das Backend es erwartet. */
fun BoardField.toBackend(): Pair<Int, Int> = when (ring) {
    BoardRing.MISS -> 0 to 1
    BoardRing.OUTER_BULL -> 25 to 1
    BoardRing.DOUBLE_BULL -> 25 to 2
    BoardRing.DOUBLE -> sector to 2
    BoardRing.TRIPLE -> sector to 3
    BoardRing.SINGLE -> sector to 1
}

/** Umkehrung von [toBackend]. */
fun fieldFromBackend(segment: Int, multiplier: Int): BoardField = when {
    segment == 0 -> BoardField(BoardRing.MISS, 0)
    segment == 25 -> BoardField(if (multiplier == 2) BoardRing.DOUBLE_BULL else BoardRing.OUTER_BULL, 0)
    multiplier == 3 -> BoardField(BoardRing.TRIPLE, segment)
    multiplier == 2 -> BoardField(BoardRing.DOUBLE, segment)
    else -> BoardField(BoardRing.SINGLE, segment)
}
