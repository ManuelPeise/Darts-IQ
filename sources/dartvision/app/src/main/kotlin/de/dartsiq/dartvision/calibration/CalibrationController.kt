package de.dartsiq.dartvision.calibration

import android.graphics.Bitmap
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.BoardCalibration
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

/** Zustand der Kalibrierung für die Oberfläche. */
sealed interface CalibrationUiState {
    data object Idle : CalibrationUiState
    data class Running(val step: String) : CalibrationUiState
    data class Done(val calibration: BoardCalibration, val preview: Bitmap, val durationMs: Long, val shotName: String) : CalibrationUiState
    data class Failed(val message: String) : CalibrationUiState
}

/** Startet Aufnahme und Kalibrierung; das Ergebnis wird (noch) nur angezeigt, nicht gespeichert. */
class CalibrationController(private val camera: CameraController) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val runner = CalibrationRunner()
    private val _state = MutableStateFlow<CalibrationUiState>(CalibrationUiState.Idle)
    val state: StateFlow<CalibrationUiState> = _state.asStateFlow()

    fun start() {
        if (_state.value is CalibrationUiState.Running) return
        scope.launch {
            _state.value = CalibrationUiState.Running("Foto wird aufgenommen …")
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
                CalibrationUiState.Done(outcome.calibration, outcome.preview, outcome.durationMs, shot.name)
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

    fun release() = scope.cancel()
}
