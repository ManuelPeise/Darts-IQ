package de.dartsiq.dartvision.camera

import de.dartsiq.dartvision.diagnostics.Problem

/** Zustand der Kamera für die Oberfläche. */
data class CameraState(
    val isReady: Boolean = false,
    val zoomRatio: Float = 1f,
    val minZoomRatio: Float = 1f,
    val maxZoomRatio: Float = 1f,
    val isLocked: Boolean = false,
    val isCapturing: Boolean = false,
    val isSeriesRunning: Boolean = false,
    /** Automatisches Foto nach jeder Bewegung, sobald das Bild wieder ruhig ist. */
    val isAutoCaptureOn: Boolean = false,
    /** Eine Hand war im Bild: Es wird gezogen, bis die Scheibe leer ist zählt kein Wurf. */
    val isPulling: Boolean = false,
    val sessionName: String = "",
    val savedCount: Int = 0,
    val lastSaved: String? = null,
    /** Störung mit Text für Spieler; null = alles in Ordnung. */
    val problem: Problem? = null,
    /** Technischer Fehlertext, nur für den Einrichten-Bildschirm. */
    val error: String? = null,
)

/** Messwerte des letzten Vorschau-Frames. Getrennt vom [CameraState], weil sie sich rund 30-mal je Sekunde ändern. */
data class FrameInfo(
    val brightness: Float = 0f,
    val motion: Float = 0f,
    /** Gleitender Mittelwert der Bewegung über etwa 1 s, für die Anzeige (Einzelwerte schwanken durch Rauschen). */
    val motionAverage: Float = 0f,
    val exposureTimeNs: Long? = null,
    val iso: Int? = null,
    /** Fokusdistanz in Dioptrien (1 / Meter), 0 = unendlich. */
    val focusDistanceDiopter: Float? = null,
) {
    /** Wirklich ruhig (wie vor der Kalibrierung verlangt). */
    val isSettled: Boolean get() = isStill && motionAverage <= de.dartsiq.dartvision.vision.monitor.SettleDetector.MAX_MEAN_MOTION

    /** Grobe Schwelle für ein ruhiges Bild; wird in Phase 3 anhand von Testdaten festgelegt. */
    val isStill: Boolean get() = motion < STILL_THRESHOLD

    companion object {
        const val STILL_THRESHOLD = 1.5f
    }
}
