package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField

/** Am Board geöffnetes Spiel, vom Backend fertig für die Anzeige aufbereitet. Hier wird nichts gerechnet. */
data class BoardGame(
    val gameId: Long,
    val version: Long,
    /** z. B. „501 · Leg 2 · First to 3“. */
    val title: String,
    /** Von Hand gezählt: Die Kamera zählt nicht mit, und das Board sagt an. */
    val isManual: Boolean,
    val isFinished: Boolean,
    val players: List<BoardPlayer>,
    /** Checkout-Weg für den Spieler am Zug. */
    val checkout: String?,
    val lastTurn: BoardTurn?,
)

data class BoardPlayer(
    val name: String,
    val legsWon: Int,
    /** Rest, Punkte oder aktuelles Ziel, je nach Modus. */
    val value: String,
    val isCurrent: Boolean,
    val isWinner: Boolean,
)

/** Laufende oder zuletzt geworfene Aufnahme, mit den Korrekturen vom Board. */
data class BoardTurn(val playerName: String, val isBot: Boolean, val points: Int, val isBust: Boolean, val darts: List<BoardDart>)

data class BoardDart(val label: String, val field: BoardField)
