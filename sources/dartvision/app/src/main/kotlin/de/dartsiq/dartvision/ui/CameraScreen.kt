package de.dartsiq.dartvision.ui

import androidx.camera.view.PreviewView
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Slider
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.lifecycle.LifecycleOwner
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.CameraState
import de.dartsiq.dartvision.camera.FrameInfo
import de.dartsiq.dartvision.connection.ConnectionService
import de.dartsiq.dartvision.detection.ThrowController
import de.dartsiq.dartvision.flow.AppCoordinator
import de.dartsiq.dartvision.flow.AppState
import kotlinx.coroutines.flow.StateFlow
import java.util.Locale

@Composable
fun CameraScreen(
    controller: CameraController,
    calibration: CalibrationController,
    throws: ThrowController,
    coordinator: AppCoordinator,
    /** Einrichten-Bildschirm statt des schlichten Startbildschirms. */
    developerTools: Boolean,
    versionLabel: String,
    connection: ConnectionService,
    pairing: StateFlow<PairingState>,
    onPair: () -> Unit,
    onCancelPairing: () -> Unit,
    onShareDiagnostics: () -> Unit,
    lifecycleOwner: LifecycleOwner,
) {
    val state by controller.state.collectAsState()
    val calibrationState by calibration.state.collectAsState()
    val calibrationStatus by calibration.status.collectAsState()
    val cameraProblem = state.problem?.takeIf { it.blocksCamera }
    val throwState by throws.state.collectAsState()
    val appState by coordinator.state.collectAsState()
    val playing = appState is AppState.Playing || appState is AppState.Paused
    // Nur Entwickler-Builds: Einrichten auch während des Spiels ansehen; die Kamera bleibt immer gebunden
    var setup by androidx.compose.runtime.remember { androidx.compose.runtime.mutableStateOf(developerTools) }
    val connectionInfo by connection.info.collectAsState()
    val boardGame by connection.game.collectAsState()
    val pairingState by pairing.collectAsState()
    val versionText = "DartMetrics-Vision $versionLabel · Modell ${throwState.modelName ?: "fehlt"}"

    // Zeitmessung: Zeitpunkt, zu dem das Ergebnis des letzten Wurfs gezeichnet wird
    val lastImage = throwState.round.lastOrNull()?.image
    androidx.compose.runtime.LaunchedEffect(lastImage) {
        if (lastImage != null) {
            androidx.compose.runtime.withFrameNanos { }
            throws.markDisplayed(lastImage)
        }
    }

    // Beginnt am Board ein Kamera-Spiel, von selbst zum Spielbildschirm wechseln; je Spiel nur einmal, damit „Einrichten“ offen bleiben kann
    val cameraGameId = boardGame?.takeIf { !it.isManual && !it.isFinished }?.gameId
    var openedGameId by androidx.compose.runtime.remember { androidx.compose.runtime.mutableStateOf<Long?>(null) }
    val canOpen = pairingState is PairingState.Off && (playing || appState is AppState.Ready)
    androidx.compose.runtime.LaunchedEffect(cameraGameId, canOpen) {
        if (cameraGameId != null && canOpen && cameraGameId != openedGameId) {
            openedGameId = cameraGameId
            coordinator.startGame() // läuft die Erkennung schon, wird nur der Bildschirm gewechselt
            setup = false
        }
    }

    Box(Modifier.fillMaxSize().background(Color.Black)) {
        AndroidView(
            modifier = Modifier.fillMaxSize(),
            factory = { ctx ->
                PreviewView(ctx).apply {
                    // Ganzes Sensorbild zeigen, damit sichtbar ist, was gespeichert wird
                    scaleType = PreviewView.ScaleType.FIT_CENTER
                    // Eigene Ebene (SurfaceView): Im Spiel verdeckt, muss die Oberfläche nicht jedes Kamerabild mitzeichnen
                    implementationMode = PreviewView.ImplementationMode.PERFORMANCE
                }.also { controller.bind(lifecycleOwner, it) }
            },
        )

        if (pairingState !is PairingState.Off) {
            PairingOverlay(pairingState, onCancelPairing)
            return@Box
        }

        if (playing && !setup) {
            val stored = when (val st = calibrationStatus) {
                is CalibrationStatus.Valid -> st.stored
                is CalibrationStatus.Uncertain -> st.stored
                else -> null
            }
            val statusText = when {
                cameraProblem != null -> "Kamera gestört"
                state.isPulling -> "Darts werden gezogen – geht es nicht weiter, „Scheibe leer“ tippen"
                calibrationStatus is CalibrationStatus.Uncertain -> "Kamera evtl. verschoben – wird geprüft"
                calibrationStatus is CalibrationStatus.Valid -> "Bereit"
                else -> "Einen Moment …"
            }
            val statusOk = calibrationStatus is CalibrationStatus.Valid && !state.isPulling && cameraProblem == null
            val notice = cameraProblem?.playerText ?: calibrationNotice(calibrationStatus)
            val setupLabel = if (developerTools) "Einrichten" else "Neu kalibrieren"
            val onSetup: () -> Unit = { if (developerTools) setup = true else coordinator.recalibrate() }

            val warning = if (cameraProblem != null) null else (state.problem ?: throwState.problem)?.playerText

            if (connectionInfo.isPaired) {
                SensorScreen(
                    throws = throwState,
                    connection = connectionInfo,
                    game = boardGame,
                    profile = stored?.profile,
                    statusText = statusText,
                    statusOk = statusOk,
                    notice = notice,
                    warning = warning,
                    paused = appState is AppState.Paused,
                    onPause = coordinator::pause,
                    onResume = coordinator::resume,
                    onNewRound = throws::newRound,
                    setupLabel = setupLabel,
                    onSetup = onSetup,
                    onShareDiagnostics = onShareDiagnostics,
                )
                return@Box
            }
            GameScreen(
                state = throwState,
                profile = stored?.profile,
                statusText = statusText,
                statusOk = statusOk,
                notice = notice,
                warning = warning,
                paused = appState is AppState.Paused,
                onPause = coordinator::pause,
                onResume = coordinator::resume,
                setupLabel = setupLabel,
                onSetup = onSetup,
                onConfirm = throws::confirm,
                onNewRound = throws::newRound,
                onShareDiagnostics = onShareDiagnostics,
            )
            return@Box
        }

        if (!developerTools) {
            StartScreen(
                appState, calibrationStatus, versionText, connectionInfo,
                onPair = onPair,
                onUnpair = connection::disconnect,
                onRetry = coordinator::recalibrate,
                onShareDiagnostics = onShareDiagnostics,
            )
            return@Box
        }

        Button(
            onClick = {
                coordinator.startGame() // läuft das Spiel schon, wird nur der Bildschirm gewechselt
                setup = false
            },
            enabled = playing || appState is AppState.Ready,
            modifier = Modifier.align(Alignment.CenterEnd).safeDrawingPadding().padding(12.dp),
        ) { Text("Spiel") }

        Column(Modifier.align(Alignment.TopCenter).safeDrawingPadding().padding(12.dp)) {
            StatusPanel(state, controller.frame, calibrationStatus, storesSession = controller.storesSession)
            Spacer(Modifier.height(8.dp))
            // Koppeln bewegt das Handy und nutzt die Kamera: nicht während des Spiels
            if (!playing) {
                BoardRow(
                    connectionInfo, onPair, connection::disconnect,
                    Modifier.clip(RoundedCornerShape(12.dp)).background(Panel).padding(horizontal = 12.dp),
                )
                Spacer(Modifier.height(8.dp))
            }
            ThrowPanel(
                throwState,
                onConfirm = throws::confirm,
                onDartSet = throws::setDartSet,
                onMarkEmpty = throws::markEmpty,
            )
        }

        ControlPanel(
            state = state,
            onZoom = controller::setZoom,
            onLock = controller::setLocked,
            onCapture = controller::captureSingle,
            onSeries = { controller.toggleSeries() },
            onCalibrate = calibration::start,
            onAutoCapture = { on ->
                when {
                    !on -> coordinator.pause()
                    appState is AppState.Paused -> coordinator.resume()
                    else -> coordinator.startGame()
                }
            },
            autoCaptureEnabled = playing || appState is AppState.Ready,
            onDismissError = controller::clearError,
            storesSession = controller.storesSession,
            versionText = versionText,
            onShareDiagnostics = onShareDiagnostics,
            storage = { if (controller.storesSession && !playing) StorageRow(controller) },
            modifier = Modifier.align(Alignment.BottomCenter).safeDrawingPadding().padding(12.dp),
        )

        CalibrationResultDialog(calibrationState, onDismiss = calibration::dismiss)
    }
}

/** Hinweis im Spiel, solange wegen der Kalibrierung nicht gezählt wird; sonst null. */
private fun calibrationNotice(status: CalibrationStatus): String? = when (status) {
    is CalibrationStatus.Waiting -> if (status.forPlayer) status.message else REALIGN_NOTICE
    is CalibrationStatus.Calibrating, CalibrationStatus.None -> REALIGN_NOTICE
    is CalibrationStatus.Failed -> "${status.playerMessage} Ein neuer Versuch startet gleich von selbst."
    is CalibrationStatus.Valid, is CalibrationStatus.Uncertain -> null
}

private const val REALIGN_NOTICE = "Kamera wird neu ausgerichtet – bitte kurz nicht werfen"

@Composable
private fun StatusPanel(
    state: CameraState,
    frames: StateFlow<FrameInfo>,
    calibration: CalibrationStatus,
    storesSession: Boolean,
    modifier: Modifier = Modifier,
) {
    // Erst hier sammeln: Die Werte wechseln je Kamerabild, der übrige Bildschirm soll davon nichts merken
    val frame by frames.collectAsState()
    Column(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(Panel)
            .padding(12.dp),
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            val (color, text) = when {
                !state.isReady -> Color.Gray to "Kamera startet …"
                frame.isSettled -> Accent to "Bild ruhig"
                frame.isStill -> Warning to "Fast ruhig"
                else -> Warning to "Bewegung"
            }
            Box(Modifier.size(10.dp).clip(CircleShape).background(color))
            Spacer(Modifier.width(8.dp))
            Text(text, color = Color.White, style = MaterialTheme.typography.titleSmall)
            Spacer(Modifier.weight(1f))
            Text(
                if (state.isLocked) "Gesperrt" else "Automatik",
                color = if (state.isLocked) Accent else Warning,
                style = MaterialTheme.typography.labelMedium,
            )
        }
        Spacer(Modifier.height(6.dp))
        Text(
            "Bewegung %.2f · Helligkeit %.0f · %s · ISO %s · Fokus %s".format(
                Locale.ROOT,
                frame.motionAverage,
                frame.brightness,
                formatExposure(frame.exposureTimeNs),
                frame.iso?.toString() ?: "–",
                frame.focusDistanceDiopter?.let { "%.2f dpt".format(Locale.ROOT, it) } ?: "–",
            ),
            color = Color.LightGray,
            style = MaterialTheme.typography.bodySmall,
        )
        state.problem?.let { Text(it.playerText, color = Danger, style = MaterialTheme.typography.bodySmall) }
        val (calColor, calText) = when (calibration) {
            CalibrationStatus.None -> Warning to "Keine Kalibrierung"
            is CalibrationStatus.Waiting -> Color.LightGray to calibration.message
            is CalibrationStatus.Calibrating -> Warning to calibration.message
            is CalibrationStatus.Valid -> (if (calibration.warnings.isEmpty()) Accent else Warning) to
                "Kalibrierung gültig (Ringe %.2f mm, Versatz %.1f px)".format(
                    Locale.ROOT, calibration.stored.rings.rmsMm, calibration.shiftPx,
                )
            is CalibrationStatus.Uncertain -> Warning to calibration.message
            is CalibrationStatus.Failed -> Danger to calibration.message
        }
        Text(calText, color = calColor, style = MaterialTheme.typography.bodySmall)
        if (calibration is CalibrationStatus.Valid) {
            calibration.warnings.forEach { Text("⚠ $it", color = Warning, style = MaterialTheme.typography.bodySmall) }
        }
        Text(
            if (storesSession) {
                "Sitzung ${state.sessionName} · ${state.savedCount} Bilder" + (state.lastSaved?.let { " · zuletzt $it" } ?: "")
            } else {
                "Fotos werden nicht gespeichert"
            },
            color = Color.LightGray,
            style = MaterialTheme.typography.bodySmall,
        )
    }
}

@Composable
private fun ControlPanel(
    state: CameraState,
    onZoom: (Float) -> Unit,
    onLock: (Boolean) -> Unit,
    onCapture: () -> Unit,
    onSeries: () -> Unit,
    onCalibrate: () -> Unit,
    onAutoCapture: (Boolean) -> Unit,
    /** Erst nach gültiger Kalibrierung. */
    autoCaptureEnabled: Boolean,
    onDismissError: () -> Unit,
    /** Ohne Speicherung sind Einzelfoto und Serie sinnlos und entfallen. */
    storesSession: Boolean,
    versionText: String,
    onShareDiagnostics: () -> Unit,
    storage: @Composable () -> Unit,
    modifier: Modifier = Modifier,
) {
    Column(
        modifier
            .fillMaxWidth()
            .clip(RoundedCornerShape(12.dp))
            .background(Panel)
            .padding(12.dp),
    ) {
        state.error?.let { message ->
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(message, color = Danger, style = MaterialTheme.typography.bodySmall, modifier = Modifier.weight(1f))
                TextButton(onClick = onDismissError) { Text("OK") }
            }
        }

        Text(
            "Zoom %.2f×".format(Locale.ROOT, state.zoomRatio),
            color = Color.White,
            style = MaterialTheme.typography.labelLarge,
        )
        Slider(
            value = state.zoomRatio,
            onValueChange = onZoom,
            valueRange = state.minZoomRatio..maxOf(state.maxZoomRatio, state.minZoomRatio + 0.01f),
            // Zoomänderung löst automatisch eine neue Kalibrierung aus
            enabled = state.isReady,
        )

        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.SpaceBetween,
            verticalAlignment = Alignment.CenterVertically,
        ) {
            FilterChip(
                selected = state.isLocked,
                onClick = { onLock(!state.isLocked) },
                enabled = state.isReady,
                label = { Text(if (state.isLocked) "Entsperren" else "Sperren") },
            )
            if (storesSession) {
                Button(
                    onClick = onCapture,
                    enabled = state.isReady && !state.isCapturing && !state.isSeriesRunning,
                    shape = CircleShape,
                    modifier = Modifier.size(72.dp),
                    colors = ButtonDefaults.buttonColors(containerColor = Color.White, contentColor = Color.Black),
                ) { Text("Foto") }
                OutlinedButton(onClick = onSeries, enabled = state.isReady) {
                    Text(if (state.isSeriesRunning) "Serie stoppen" else "Serie starten")
                }
            }
        }
        Spacer(Modifier.height(8.dp))
        Row(verticalAlignment = Alignment.CenterVertically) {
            FilterChip(
                selected = state.isAutoCaptureOn,
                onClick = { onAutoCapture(!state.isAutoCaptureOn) },
                enabled = autoCaptureEnabled,
                label = { Text(if (state.isAutoCaptureOn) "Auto-Foto an" else "Auto-Foto aus") },
            )
            Spacer(Modifier.width(8.dp))
            Text(
                "Foto nach jedem Wurf, sobald das Bild ruhig ist",
                color = Color.LightGray,
                style = MaterialTheme.typography.bodySmall,
            )
        }
        Spacer(Modifier.height(4.dp))
        OutlinedButton(
            onClick = onCalibrate,
            enabled = state.isReady && !state.isCapturing && !state.isSeriesRunning,
            modifier = Modifier.fillMaxWidth(),
        ) { Text("Jetzt neu kalibrieren") }
        storage()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(versionText, color = Color.Gray, style = MaterialTheme.typography.labelSmall, modifier = Modifier.weight(1f))
            TextButton(onClick = onShareDiagnostics) { Text("Diagnose teilen") }
        }
    }
}

private fun formatExposure(ns: Long?): String {
    if (ns == null || ns <= 0) return "–"
    val seconds = ns / 1_000_000_000.0
    return if (seconds >= 0.5) "%.1f s".format(Locale.ROOT, seconds) else "1/%d s".format(Locale.ROOT, (1 / seconds).toInt())
}
