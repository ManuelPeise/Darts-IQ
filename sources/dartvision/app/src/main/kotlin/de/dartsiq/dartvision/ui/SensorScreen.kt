package de.dartsiq.dartvision.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import de.dartsiq.dartvision.connection.BoardGame
import de.dartsiq.dartvision.connection.BoardPlayer
import de.dartsiq.dartvision.connection.BoardTurn
import de.dartsiq.dartvision.connection.ConnectionInfo
import de.dartsiq.dartvision.connection.ConnectionState
import de.dartsiq.dartvision.detection.ThrowUiState
import de.dartsiq.dartvision.geometry.BoardProfile

/**
 * Anzeige mit gekoppeltem Board: Spielstand des Backends und die Scheibe mit den Darts. Gezählt und korrigiert wird am
 * Board, denn jede Berührung verschiebt die Kamera.
 */
@Composable
fun SensorScreen(
    throws: ThrowUiState,
    connection: ConnectionInfo,
    /** Am Board geöffnetes Spiel, null = keines. */
    game: BoardGame?,
    profile: BoardProfile?,
    statusText: String,
    statusOk: Boolean,
    /** Auffälliger Hinweis, solange nicht erkannt wird, sonst null. */
    notice: String?,
    /** Störung, bei der weiter erkannt wird, sonst null. */
    warning: String?,
    paused: Boolean,
    onPause: () -> Unit,
    onResume: () -> Unit,
    onNewRound: () -> Unit,
    setupLabel: String,
    onSetup: () -> Unit,
    onShareDiagnostics: () -> Unit,
) {
    val online = connection.state == ConnectionState.CONNECTED
    val prof = profile ?: BoardProfile.NOMINAL
    val hint = when {
        notice != null && !paused -> notice
        connection.state == ConnectionState.REJECTED -> "Das Board kennt diese Kamera nicht mehr. Bitte neu koppeln."
        game?.isManual == true -> "Dieses Spiel wird am Board von Hand gezählt. Die Kamera zählt nicht mit."
        warning != null -> warning
        online && !connection.isGameOpen && game == null -> "Am Board ist kein Spiel geöffnet."
        else -> null
    }

    Column(
        Modifier.fillMaxSize().background(Color.Black).safeDrawingPadding().padding(16.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        StatusLine(online, "${connection.boardName} · ${connection.state.text}")
        Spacer(Modifier.height(4.dp))
        StatusLine(statusOk && !paused, if (paused) "Pausiert – es wird nichts gezählt" else statusText)

        if (hint != null) {
            Text(
                hint,
                color = Warning,
                fontSize = 17.sp,
                textAlign = TextAlign.Center,
                modifier = Modifier.fillMaxWidth().padding(top = 10.dp),
            )
        }
        if (game != null) {
            Spacer(Modifier.height(10.dp))
            Text(game.title, color = Color.Gray, fontSize = 14.sp, maxLines = 1)
            Spacer(Modifier.height(6.dp))
            Players(game)
            Spacer(Modifier.height(8.dp))
            TurnRow(game.lastTurn, game.checkout)
        }
        Spacer(Modifier.height(8.dp))

        Box(Modifier.weight(1f).fillMaxWidth(), contentAlignment = Alignment.Center) {
            DartBoard(profile = prof, darts = dartsOnBoard(throws, game, prof), modifier = Modifier.aspectRatio(1f))
        }
        if (notice == null && !paused && throws.info.isNotBlank()) {
            Text(throws.info, color = Color.Gray, fontSize = 12.sp, textAlign = TextAlign.Center, maxLines = 2, modifier = Modifier.padding(vertical = 4.dp))
        }

        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = onNewRound, enabled = !paused && notice == null, modifier = Modifier.weight(1f)) {
                Text("Scheibe leer", fontSize = 13.sp, maxLines = 1)
            }
            OutlinedButton(onClick = if (paused) onResume else onPause, modifier = Modifier.weight(1f)) {
                Text(if (paused) "Fortsetzen" else "Pause", fontSize = 13.sp, maxLines = 1)
            }
        }
        if (paused) {
            Row {
                TextButton(onClick = onSetup) { Text(setupLabel) }
                TextButton(onClick = onShareDiagnostics) { Text("Diagnose teilen") }
            }
        }
    }
}

/** Darts in der Scheibe an der gemessenen Lage; Würfe des Bots stecken nicht wirklich und stehen in der Feldmitte. */
private fun dartsOnBoard(throws: ThrowUiState, game: BoardGame?, profile: BoardProfile): List<DartView> {
    val real = ScoreboardState.fromRound(throws).roundDarts
    val turn = game?.lastTurn
    if (real.isNotEmpty() || turn == null || !turn.isBot) return real
    return turn.darts.mapIndexed { i, d ->
        DartView(image = "bot-$i", label = d.label, score = d.field.score, boardMm = d.field.center(profile), confirmed = true, byPlayer = false)
    }
}

@Composable
private fun Players(game: BoardGame) {
    // Ab vier Spielern kleiner, damit die Scheibe Platz behält
    val large = game.players.size <= 3
    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        game.players.forEach { PlayerRow(it, large) }
    }
}

@Composable
private fun PlayerRow(player: BoardPlayer, large: Boolean) {
    val active = player.isCurrent || player.isWinner
    Row(
        Modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(10.dp))
            .background(if (active) Color(0xFF1E3A2E) else Panel)
            .padding(horizontal = 12.dp, vertical = if (large) 6.dp else 2.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(
            if (player.isWinner) "${player.name} gewinnt" else player.name,
            color = if (active) Color.White else Color.LightGray,
            fontSize = if (large) 20.sp else 16.sp,
            fontWeight = if (active) FontWeight.SemiBold else FontWeight.Normal,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            modifier = Modifier.weight(1f),
        )
        Text("${player.legsWon}", color = Color.Gray, fontSize = 16.sp, modifier = Modifier.padding(horizontal = 12.dp))
        Text(
            player.value,
            color = if (active) Accent else Color.White,
            fontSize = if (large) 36.sp else 22.sp,
            fontWeight = FontWeight.Bold,
            maxLines = 1,
        )
    }
}

/** Laufende oder letzte Aufnahme; ist der nächste Spieler im Checkout-Bereich, dazu der Weg. */
@Composable
private fun TurnRow(turn: BoardTurn?, checkout: String?) {
    if (turn != null) {
        Text(
            "${turn.playerName}: ${turn.darts.joinToString("  ") { it.label }}  ·  ${if (turn.isBust) "Bust" else turn.points.toString()}",
            color = if (turn.isBust) Warning else Color.White,
            fontSize = 18.sp,
            textAlign = TextAlign.Center,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
    }
    if (checkout != null) Text("Checkout: $checkout", color = Accent, fontSize = 16.sp, maxLines = 1)
}

@Composable
private fun StatusLine(ok: Boolean, text: String) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.size(10.dp).clip(CircleShape).background(if (ok) Accent else Warning))
        Spacer(Modifier.width(8.dp))
        Text(text, color = Color.White, fontSize = 14.sp)
    }
}
