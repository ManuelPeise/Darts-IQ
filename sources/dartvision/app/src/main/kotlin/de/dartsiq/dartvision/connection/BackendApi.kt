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

    /** [ageMs]: Zeit seit dem Foto, bei jedem Versuch neu (die Uhren von App und Server sind nicht gleich). */
    suspend fun sendDart(baseUrl: String, accessToken: String, dart: BoardEvent.Dart, ageMs: Long)

    suspend fun sendRoundEnd(baseUrl: String, accessToken: String, event: BoardEvent.RoundEnd)
}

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
    /** Am Board ist ein Spiel geöffnet, in das die Darts zählen. */
    val isGameOpen: Boolean,
    val corrections: List<BoardCorrection>,
    val correctionsCursor: String?,
)

/** Zustand der App für das Board. Namen wie SensorStateEnum im Backend. */
enum class SensorState(val wireName: String) {
    STARTING("Starting"), CALIBRATING("Calibrating"), READY("Ready"), RUNNING("Running"), PAUSED("Paused"), ERROR("Error")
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
