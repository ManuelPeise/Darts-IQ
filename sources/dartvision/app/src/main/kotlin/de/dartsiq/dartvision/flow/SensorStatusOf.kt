package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.connection.SensorState
import de.dartsiq.dartvision.connection.SensorStatus
import de.dartsiq.dartvision.diagnostics.Problem

/** Zustand für das Board. Im laufenden Spiel zählen auch Störungen und eine Neukalibrierung, die [AppFlow] nicht abbildet. */
fun sensorStatusOf(app: AppState, isCalibrated: Boolean, problem: Problem?): SensorStatus = when (app) {
    AppState.Initializing -> SensorStatus(SensorState.STARTING)
    AppState.Calibrating -> SensorStatus(SensorState.CALIBRATING)
    AppState.Ready -> SensorStatus(SensorState.READY)
    AppState.Paused -> SensorStatus(SensorState.PAUSED)
    is AppState.Error -> SensorStatus(SensorState.ERROR, app.message)
    AppState.Playing -> when {
        problem?.blocksCamera == true -> SensorStatus(SensorState.ERROR, problem.playerText)
        !isCalibrated -> SensorStatus(SensorState.CALIBRATING)
        else -> SensorStatus(SensorState.RUNNING)
    }
}
