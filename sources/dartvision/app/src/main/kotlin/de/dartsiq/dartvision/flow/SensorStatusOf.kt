package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.connection.SensorState
import de.dartsiq.dartvision.connection.SensorStatus
import de.dartsiq.dartvision.diagnostics.Problem

/**
 * Zustand für das Board. Im laufenden Spiel zählen auch Störungen und eine Neukalibrierung, die [AppFlow] nicht abbildet.
 * [waitsForEmpty]: Das Ziehen dauert schon so lange, dass der Spieler am Board helfen können soll.
 */
fun sensorStatusOf(app: AppState, isCalibrated: Boolean, problem: Problem?, waitsForEmpty: Boolean = false): SensorStatus = when (app) {
    AppState.Initializing -> SensorStatus(SensorState.STARTING)
    AppState.Calibrating -> SensorStatus(SensorState.CALIBRATING)
    AppState.Ready -> SensorStatus(SensorState.READY)
    AppState.Paused -> SensorStatus(SensorState.PAUSED)
    is AppState.Error -> SensorStatus(SensorState.ERROR, app.message)
    AppState.Playing -> when {
        problem?.blocksCamera == true -> SensorStatus(SensorState.ERROR, problem.playerText)
        !isCalibrated -> SensorStatus(SensorState.CALIBRATING)
        waitsForEmpty -> SensorStatus(SensorState.WAITING_FOR_EMPTY)
        else -> SensorStatus(SensorState.RUNNING)
    }
}
