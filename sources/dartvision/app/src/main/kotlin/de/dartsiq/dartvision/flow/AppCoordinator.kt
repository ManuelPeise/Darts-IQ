package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.camera.CameraController
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch

/** Verbindet [AppFlow] mit Kamera und Kalibrierung. Auto-Foto läuft genau dann, wenn das Spiel läuft. */
class AppCoordinator(
    private val camera: CameraController,
    private val calibration: CalibrationController,
    autoStart: Boolean,
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val flow = AppFlow(autoStart)
    val state: StateFlow<AppState> = flow.state

    init {
        scope.launch {
            camera.state.map { it.isReady to it.problem?.takeIf { p -> p.blocksCamera } }.distinctUntilChanged()
                .collect { (ready, problem) ->
                    // Belichtung, Ausschnitt und Leerbild gelten nach einem Ausfall nicht mehr
                    if (problem != null) calibration.onCameraLost()
                    changing { flow.onCamera(ready, problem) }
                }
        }
        scope.launch {
            calibration.status.collect { changing { flow.onCalibration(it.toResult()) } }
        }
    }

    /** Beginnt das Spiel automatisch, ist gerade kalibriert worden: direkt zählen, ohne zweite Kalibrierung. */
    private fun changing(event: () -> Unit) {
        val before = state.value
        event()
        if (before !is AppState.Playing && state.value is AppState.Playing) {
            camera.setAutoCapture(true)
            camera.signalReady()
        }
    }

    private fun CalibrationStatus.toResult(): CalibrationResult = when (this) {
        CalibrationStatus.None, is CalibrationStatus.Waiting, is CalibrationStatus.Calibrating -> CalibrationResult.Busy
        is CalibrationStatus.Valid, is CalibrationStatus.Uncertain -> CalibrationResult.Valid
        is CalibrationStatus.Failed -> CalibrationResult.Failed(playerMessage)
    }

    /** Spielstart von Hand. Kalibriert vorher neu, weil das Bild seit der letzten Kalibrierung gewandert sein kann. */
    fun startGame() {
        if (flow.start()) calibration.setAutoCapture(true)
    }

    fun pause() {
        if (flow.pause()) calibration.setAutoCapture(false)
    }

    /** In der Pause kann sich alles verändert haben: neu kalibrieren, neue Runde mit leerer Scheibe. */
    fun resume() {
        if (flow.resume()) calibration.setAutoCapture(true)
    }

    /** „Neu kalibrieren“ bzw. „Erneut versuchen“. */
    fun recalibrate() {
        if (!flow.recalibrate()) return
        calibration.setAutoCapture(false)
        calibration.recalibrate()
    }

    fun release() = scope.cancel()
}
