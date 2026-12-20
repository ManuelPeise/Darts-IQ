package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.diagnostics.Problem
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

/** Zustand der App. Verbindungen zu einem Backend gehören bewusst nicht dazu: Sie halten das Spiel nie auf. */
sealed interface AppState {
    /** Kamera startet. */
    data object Initializing : AppState
    data object Calibrating : AppState
    /** Kalibriert, wartet auf den Spielstart von Hand. */
    data object Ready : AppState
    data object Playing : AppState
    data object Paused : AppState
    /** [message] ist für Spieler formuliert. */
    data class Error(val kind: ErrorKind, val message: String) : AppState
}

enum class ErrorKind { CAMERA, CALIBRATION }

/** Vereinfachter Stand der Kalibrierung für den Ablauf. */
sealed interface CalibrationResult {
    data object Busy : CalibrationResult
    data object Valid : CalibrationResult
    data class Failed(val message: String) : CalibrationResult
}

/**
 * Ablauf der App als reine Zustandsmaschine, ohne Android und ohne UI. Wirkungen (Auto-Foto, Kalibrierung) löst
 * [AppCoordinator] aus. Mit [autoStart] folgt auf die erste gültige Kalibrierung direkt das Spiel.
 *
 * Ein laufendes oder pausiertes Spiel bleibt bestehen, wenn unterwegs die Kamera ausfällt, neu kalibriert wird oder
 * das fehlschlägt; der Spielbildschirm zeigt dann einen Hinweis.
 */
class AppFlow(private val autoStart: Boolean) {
    private val _state = MutableStateFlow<AppState>(AppState.Initializing)
    val state: StateFlow<AppState> = _state.asStateFlow()

    private var calibration: CalibrationResult = CalibrationResult.Busy

    /** [problem]: Die Kamera liefert kein brauchbares Bild. */
    fun onCamera(ready: Boolean, problem: Problem?) {
        val s = _state.value
        if (s is AppState.Playing || s is AppState.Paused) return
        if (problem != null) {
            _state.value = AppState.Error(ErrorKind.CAMERA, problem.playerText)
        } else if (ready && (s is AppState.Initializing || (s is AppState.Error && s.kind == ErrorKind.CAMERA))) {
            _state.value = AppState.Calibrating
            onCalibration(calibration)
        }
    }

    fun onCalibration(result: CalibrationResult) {
        calibration = result
        val s = _state.value
        val calibrating = s is AppState.Calibrating || (s is AppState.Error && s.kind == ErrorKind.CALIBRATION)
        if (!calibrating && s !is AppState.Ready) return
        _state.value = when (result) {
            CalibrationResult.Valid -> if (calibrating && autoStart) AppState.Playing else AppState.Ready
            is CalibrationResult.Failed -> AppState.Error(ErrorKind.CALIBRATION, result.message)
            // Nach einem Fehlschlag bleibt der Grund sichtbar, bis ein neuer Versuch gelingt
            CalibrationResult.Busy -> if (s is AppState.Error) s else AppState.Calibrating
        }
    }

    /** Spielstart von Hand; nur nach gültiger Kalibrierung. */
    fun start(): Boolean = move(AppState.Playing) { it is AppState.Ready }

    fun pause(): Boolean = move(AppState.Paused) { it is AppState.Playing }

    fun resume(): Boolean = move(AppState.Playing) { it is AppState.Paused }

    /** Zurück zum Ausrichten: beendet das Spiel bzw. startet nach einem Fehler einen neuen Versuch. */
    fun recalibrate(): Boolean {
        calibration = CalibrationResult.Busy
        return move(AppState.Calibrating) {
            it !is AppState.Initializing && !(it is AppState.Error && it.kind == ErrorKind.CAMERA)
        }
    }

    private fun move(to: AppState, allowed: (AppState) -> Boolean): Boolean {
        if (!allowed(_state.value)) return false
        _state.value = to
        return true
    }
}
