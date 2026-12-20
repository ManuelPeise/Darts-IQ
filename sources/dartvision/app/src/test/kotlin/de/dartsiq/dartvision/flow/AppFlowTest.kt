package de.dartsiq.dartvision.flow

import de.dartsiq.dartvision.diagnostics.Problem
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class AppFlowTest {
    private val failed = CalibrationResult.Failed("Grund")
    private val error = AppState.Error(ErrorKind.CALIBRATION, "Grund")

    private fun flow(auto: Boolean, vararg results: CalibrationResult) = AppFlow(auto).apply {
        onCamera(ready = true, problem = null)
        results.forEach { onCalibration(it) }
    }

    @Test
    fun `Release startet nach der Kalibrierung von selbst`() {
        val f = AppFlow(autoStart = true)
        assertEquals(AppState.Initializing, f.state.value)
        f.onCalibration(CalibrationResult.Busy)
        assertEquals(AppState.Initializing, f.state.value)
        f.onCamera(ready = true, problem = null)
        assertEquals(AppState.Calibrating, f.state.value)
        f.onCalibration(CalibrationResult.Valid)
        assertEquals(AppState.Playing, f.state.value)
    }

    @Test
    fun `Entwickler-Build wartet auf den Start von Hand`() {
        val f = flow(auto = false)
        assertFalse(f.start())
        f.onCalibration(CalibrationResult.Valid)
        assertEquals(AppState.Ready, f.state.value)
        assertTrue(f.start())
        assertEquals(AppState.Playing, f.state.value)
    }

    @Test
    fun `ohne gueltige Kalibrierung kein Spiel`() {
        val f = flow(auto = true, failed)
        assertEquals(error, f.state.value)
        assertFalse(f.start())
        // Automatischer neuer Versuch: Grund bleibt sichtbar
        f.onCalibration(CalibrationResult.Busy)
        assertEquals(error, f.state.value)
        f.onCalibration(CalibrationResult.Valid)
        assertEquals(AppState.Playing, f.state.value)
    }

    @Test
    fun `Kalibrierung im Spiel beendet es nicht`() {
        val f = flow(auto = true, CalibrationResult.Valid)
        f.onCalibration(CalibrationResult.Busy)
        f.onCalibration(failed)
        assertEquals(AppState.Playing, f.state.value)
        f.pause()
        f.onCalibration(CalibrationResult.Valid)
        assertEquals(AppState.Paused, f.state.value)
        assertTrue(f.resume())
        assertEquals(AppState.Playing, f.state.value)
    }

    @Test
    fun `neu kalibrieren wartet auf ein neues Ergebnis`() {
        val f = flow(auto = true, CalibrationResult.Valid)
        assertTrue(f.recalibrate())
        assertEquals(AppState.Calibrating, f.state.value)
        f.onCalibration(CalibrationResult.Busy)
        f.onCalibration(CalibrationResult.Valid)
        assertEquals(AppState.Playing, f.state.value)
    }

    @Test
    fun `bereit geht bei neuer Kalibrierung zurueck`() {
        val f = flow(auto = false, CalibrationResult.Valid, CalibrationResult.Busy)
        assertEquals(AppState.Calibrating, f.state.value)
    }

    @Test
    fun `Kamerafehler beim Start und Erholung`() {
        val f = AppFlow(autoStart = true)
        f.onCamera(ready = false, problem = Problem.CAMERA_LOST)
        assertEquals(ErrorKind.CAMERA, (f.state.value as AppState.Error).kind)
        assertFalse(f.recalibrate())
        f.onCamera(ready = true, problem = null)
        assertEquals(AppState.Calibrating, f.state.value)
    }

    @Test
    fun `Kameraausfall vor dem Spiel ist ein Fehler im Spiel nur ein Hinweis`() {
        val f = flow(auto = false, CalibrationResult.Valid)
        f.onCamera(ready = true, problem = Problem.CAMERA_DARK)
        assertEquals(AppState.Error(ErrorKind.CAMERA, Problem.CAMERA_DARK.playerText), f.state.value)
        f.onCalibration(CalibrationResult.Busy)
        assertFalse(f.start())
        f.onCamera(ready = true, problem = null)
        f.onCalibration(CalibrationResult.Valid)
        assertTrue(f.start())
        f.onCamera(ready = true, problem = Problem.CAMERA_LOST)
        assertEquals(AppState.Playing, f.state.value)
    }
}
