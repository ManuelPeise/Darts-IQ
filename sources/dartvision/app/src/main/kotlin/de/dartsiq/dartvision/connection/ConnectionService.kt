package de.dartsiq.dartvision.connection

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

/** Verbindung zu Darts-IQ. Gehört bewusst nicht zum Spielablauf: Kein Zustand hier hält das lokale Spiel auf. */
enum class ConnectionState(val text: String) {
    NOT_CONNECTED("Nicht verbunden"),
    CONNECTING("Verbindung wird aufgebaut"),
    CONNECTED("Verbunden"),
    INTERRUPTED("Verbindung unterbrochen"),
    RECONNECTING("Verbindung wird wiederhergestellt"),
    FAILED("Verbindung fehlgeschlagen"),
}

/** Einzige Stelle, über die Oberfläche und Ablauf mit der Verbindung zu tun haben. */
interface ConnectionService {
    val state: StateFlow<ConnectionState>

    /** [code] aus dem QR-Code der Web-App. Einmalig gültig; nie speichern oder protokollieren. */
    suspend fun connect(code: String)

    suspend fun disconnect()
}

/** Rein lokaler Betrieb: kein Netzwerk, immer „Nicht verbunden“. */
class LocalConnectionService : ConnectionService {
    private val _state = MutableStateFlow(ConnectionState.NOT_CONNECTED)
    override val state: StateFlow<ConnectionState> = _state.asStateFlow()

    override suspend fun connect(code: String) = Unit

    override suspend fun disconnect() = Unit
}
