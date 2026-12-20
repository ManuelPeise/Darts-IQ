package de.dartsiq.dartvision.connection

import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardRing
import kotlinx.coroutines.flow.Flow
import java.util.UUID

/** REST-Zugriff auf Darts-IQ. Noch ohne Implementierung; Würfe gehen später nur hierüber, nie über die Live-Verbindung. */
interface BackendApi {
    suspend fun submitThrow(gameId: Long, request: ThrowRequest): ThrowStatus
}

/** Entspricht ThrowRequest im Backend. Dieselbe [throwId] zählt dort nur einmal, Wiederholen ist also gefahrlos. */
data class ThrowRequest(
    val throwId: UUID,
    val participantId: Long,
    val expectedVersion: Long,
    /** 0 = daneben, 1–20, 25 = Bull. */
    val segment: Int,
    /** 1 = Single, 2 = Double, 3 = Triple. */
    val multiplier: Int,
)

/** Entspricht ThrowStatusEnum im Backend. */
enum class ThrowStatus { ACCEPTED, DUPLICATE, REJECTED, CONFLICT }

/** Live-Änderungen (SignalR, /hubs/game). Noch ohne Implementierung; nur ein Anstoß, den Stand neu zu laden. */
interface RealtimeClient {
    val events: Flow<RealtimeEvent>

    suspend fun start()

    suspend fun stop()
}

enum class RealtimeEvent { GAME_CHANGED, DEVICE_CHANGED }

/** Feld als Segment und Multiplikator, wie das Backend es erwartet. */
fun BoardField.toBackend(): Pair<Int, Int> = when (ring) {
    BoardRing.MISS -> 0 to 1
    BoardRing.OUTER_BULL -> 25 to 1
    BoardRing.DOUBLE_BULL -> 25 to 2
    BoardRing.DOUBLE -> sector to 2
    BoardRing.TRIPLE -> sector to 3
    BoardRing.SINGLE -> sector to 1
}
