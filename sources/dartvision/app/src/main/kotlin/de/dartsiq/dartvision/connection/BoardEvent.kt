package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.Point2
import java.util.UUID

/** Was die Erkennung dem Board meldet. Die Erkennung selbst weiß nichts von der Verbindung. */
sealed interface BoardEvent {
    val roundId: UUID

    /** Neuer Dart. */
    data class Dart(
        /** Bleibt bei Wiederholungen gleich: Das Backend zählt jede Kennung nur einmal. */
        val throwId: UUID,
        override val roundId: UUID,
        val field: BoardField,
        val estimated: Boolean,
        /** Lage in mm, umgerechnet auf Normmaße (BoardProfile.toNominal); bei „geschätzt“ die beste Vermutung. */
        val boardMm: Point2?,
        /** Zeitpunkt des Fotos, System.nanoTime(). */
        val photoAtNs: Long,
    ) : BoardEvent

    /** Scheibe ist leer: Die Aufnahme ist bestätigt. */
    data class RoundEnd(override val roundId: UUID) : BoardEvent
}

/** Korrektur am Board zu einem Dart dieser App. [field] null = „kein Dart“, [boardMm] = Lage in Normmaßen, falls bekannt. */
data class BoardCorrection(val throwId: UUID, val field: BoardField?, val boardMm: Point2? = null)
