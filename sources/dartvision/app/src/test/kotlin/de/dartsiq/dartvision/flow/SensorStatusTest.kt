package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.connection.SensorState
import de.dartsiq.dartvision.diagnostics.Problem
import org.junit.Assert.assertEquals
import org.junit.Test

class SensorStatusTest {
    @Test
    fun `im Spiel zaehlen Kamerastoerung und Neukalibrierung`() {
        assertEquals(SensorState.RUNNING, sensorStatusOf(AppState.Playing, true, null).state)
        assertEquals(SensorState.CALIBRATING, sensorStatusOf(AppState.Playing, false, null).state)
        // Störung ohne Bildausfall: Die Erkennung läuft weiter
        assertEquals(SensorState.RUNNING, sensorStatusOf(AppState.Playing, true, Problem.STORAGE_FAILED).state)
        val lost = sensorStatusOf(AppState.Playing, true, Problem.CAMERA_LOST)
        assertEquals(SensorState.ERROR, lost.state)
        assertEquals(Problem.CAMERA_LOST.playerText, lost.problem)
    }
}
