package de.dartsiq.dartvision.connection

import kotlinx.coroutines.flow.StateFlow

/** Verbindung zu einem Board in Darts-IQ. Gehört bewusst nicht zum Spielablauf: Kein Zustand hier hält die Erkennung auf. */
enum class ConnectionState(val text: String) {
    NOT_CONNECTED("Nicht verbunden"),
    CONNECTING("Verbindung wird aufgebaut"),
    CONNECTED("Verbunden"),
    RECONNECTING("Verbindung wird wiederhergestellt"),

    /** Das Board kennt diese Kamera nicht mehr (entfernt, ersetzt oder gesperrt). */
    REJECTED("Nicht mehr gekoppelt"),
}

data class ConnectionInfo(
    val state: ConnectionState = ConnectionState.NOT_CONNECTED,
    /** Name des Boards; null = nicht gekoppelt. */
    val boardName: String? = null,
    val isGameOpen: Boolean = false,
) {
    /** Gekoppelt: Gezählt und korrigiert wird am Board, nicht in der App. */
    val isPaired: Boolean get() = boardName != null
}

/** Einzige Stelle, über die Oberfläche und Ablauf mit der Verbindung zu tun haben. */
interface ConnectionService {
    val info: StateFlow<ConnectionInfo>

    /** Am Board geöffnetes Spiel, null = keines. Ändert sich mit jedem Dart. */
    val game: StateFlow<BoardGame?>

    /** [qrText]: Inhalt des QR-Codes am Board. Liefert null bei Erfolg, sonst einen Hinweis für den Benutzer. */
    suspend fun connect(qrText: String): String?

    /** Kopplung auf diesem Handy vergessen. */
    fun disconnect()
}

/** Dauerhaft gespeicherte Kopplung. */
data class Pairing(val baseUrl: String, val sensorToken: String, val boardName: String)

interface PairingStore {
    var pairing: Pairing?

    /** Übersteht einen Neustart der App, damit keine Ansage doppelt kommt. */
    var callerCursor: CallerCursor?
}
