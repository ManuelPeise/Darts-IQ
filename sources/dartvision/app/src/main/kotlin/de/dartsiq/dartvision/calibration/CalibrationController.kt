package de.dartsiq.dartvision.calibration

import android.content.Context
import android.graphics.Bitmap
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.BoardCalibration
import de.dartsiq.dartvision.vision.monitor.ImageShiftEstimator
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.time.Instant
import kotlin.math.abs

/** Ablauf einer Kalibrierung für die Oberfläche (Dialog). */
sealed interface CalibrationUiState {
    data object Idle : CalibrationUiState
    data class Running(val step: String) : CalibrationUiState
    data class Done(val calibration: BoardCalibration, val preview: Bitmap, val durationMs: Long, val shotName: String, val saved: Boolean) : CalibrationUiState
    data class Failed(val message: String) : CalibrationUiState
}

/** Gültigkeit der aktiven Kalibrierung im laufenden Betrieb. */
sealed interface CalibrationStatus {
    data object None : CalibrationStatus
    /** Geladen, aber noch nicht gegen das Livebild geprüft (z. B. Bild unruhig). */
    data class Unchecked(val stored: StoredCalibration) : CalibrationStatus
    data class Valid(val stored: StoredCalibration, val shiftPx: Double) : CalibrationStatus
    data class Invalid(val stored: StoredCalibration, val reason: String) : CalibrationStatus
}

/**
 * Startet Aufnahme und Kalibrierung, speichert gültige Ergebnisse und prüft laufend,
 * ob sich die Kamera seit der Kalibrierung bewegt hat.
 */
class CalibrationController(context: Context, private val camera: CameraController) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val runner = CalibrationRunner()
    private val store = CalibrationStore(context)

    private val _state = MutableStateFlow<CalibrationUiState>(CalibrationUiState.Idle)
    val state: StateFlow<CalibrationUiState> = _state.asStateFlow()

    private val _status = MutableStateFlow<CalibrationStatus>(CalibrationStatus.None)
    val status: StateFlow<CalibrationStatus> = _status.asStateFlow()

    init {
        scope.launch {
            val stored = withContext(Dispatchers.IO) { store.load() }
            if (stored != null) _status.value = CalibrationStatus.Unchecked(stored)
            monitor()
        }
    }

    fun start() {
        if (_state.value is CalibrationUiState.Running) return
        scope.launch {
            _state.value = CalibrationUiState.Running("Foto wird aufgenommen …")
            val reference = camera.latestThumbnail()
            val zoom = camera.state.value.zoomRatio
            val shot = camera.captureForCalibration()
            if (shot == null) {
                _state.value = CalibrationUiState.Failed("Foto konnte nicht aufgenommen werden.")
                return@launch
            }
            val up = shot.upInImage
            if (up == null) {
                _state.value = CalibrationUiState.Failed("Lage des Handys unbekannt (liegt es flach?). Handy aufrecht ins Stativ setzen.")
                return@launch
            }
            _state.value = CalibrationUiState.Running("Scheibe wird vermessen …")
            _state.value = try {
                val outcome = withContext(Dispatchers.Default) { runner.run(shot.jpeg, Point2(up.first, up.second)) }
                val c = outcome.calibration
                var saved = false
                if (c.isAcceptable) {
                    val stored = StoredCalibration(
                        boardFromImage = c.boardFromImage,
                        profile = c.profile,
                        rings = c.rings,
                        wires = c.wires,
                        colorAgreement = c.colorAgreement,
                        upAlignment = c.upAlignment,
                        imageWidth = c.imageWidth,
                        imageHeight = c.imageHeight,
                        zoomRatio = zoom,
                        createdAtUtc = Instant.now().toString(),
                        shotName = shot.name,
                        reference = reference,
                    )
                    withContext(Dispatchers.IO) { store.save(stored, outcome.preview) }
                    _status.value = CalibrationStatus.Valid(stored, 0.0)
                    saved = true
                }
                CalibrationUiState.Done(c, outcome.preview, outcome.durationMs, shot.name, saved)
            } catch (e: Exception) {
                CalibrationUiState.Failed("Kalibrierung fehlgeschlagen: ${e.message}")
            } catch (e: OutOfMemoryError) {
                CalibrationUiState.Failed("Zu wenig Speicher für die Kalibrierung.")
            }
        }
    }

    fun dismiss() {
        if (_state.value !is CalibrationUiState.Running) _state.value = CalibrationUiState.Idle
    }

    /** Vergleicht alle 2 s das ruhige Livebild mit der Referenz der Kalibrierung. */
    private suspend fun monitor() {
        while (scope.isActive) {
            delay(CHECK_INTERVAL_MS)
            val stored = when (val s = _status.value) {
                is CalibrationStatus.Unchecked -> s.stored
                is CalibrationStatus.Valid -> s.stored
                is CalibrationStatus.Invalid -> s.stored
                CalibrationStatus.None -> null
            } ?: continue
            if (_state.value is CalibrationUiState.Running) continue
            val cam = camera.state.value
            if (!cam.isReady || !cam.isStill) continue

            if (abs(cam.zoomRatio - stored.zoomRatio) > 0.01f) {
                _status.value = CalibrationStatus.Invalid(stored, "Zoom geändert (%.2f× statt %.2f×)".format(cam.zoomRatio, stored.zoomRatio))
                continue
            }
            val reference = stored.reference
            val current = camera.latestThumbnail()
            if (reference == null || current == null) continue

            val shift = withContext(Dispatchers.Default) { ImageShiftEstimator.estimate(reference, current) }
            val shiftPx = shift.length * stored.imageWidth / reference.width
            _status.value = if (shiftPx > MAX_SHIFT_PX || shift.correlation < MIN_CORRELATION) {
                CalibrationStatus.Invalid(stored, "Kamera bewegt (%.0f px) – bitte neu kalibrieren".format(shiftPx))
            } else {
                CalibrationStatus.Valid(stored, shiftPx)
            }
        }
    }

    fun release() = scope.cancel()

    private companion object {
        const val CHECK_INTERVAL_MS = 2000L
        /** ca. 1 mm auf der Scheibe bei ~3,4 px/mm; vorläufige Grenze. */
        const val MAX_SHIFT_PX = 3.0
        const val MIN_CORRELATION = 0.6
    }
}
