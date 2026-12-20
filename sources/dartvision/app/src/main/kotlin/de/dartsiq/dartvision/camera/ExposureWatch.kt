package de.dartsiq.dartvision.camera

import kotlin.math.abs

/**
 * Merkt, wenn die gesperrte Belichtung nicht mehr zum Licht passt (Dämmerung, Sonne, Lampe). Reine Auswertung ohne Android.
 * Gemessen an den Sitzungen bis 20.12.2026: im Kunstlicht schwankt die Helligkeit um 3 %, bei Tageslicht bis 30 %.
 */
class ExposureWatch {
    private var reference: Float? = null
    private var deviatingMs = 0L

    /** Das Licht ist seit einer Weile deutlich anders als beim Sperren. */
    val isStale: Boolean get() = deviatingMs >= STALE_MS

    /** Belichtung neu bestimmt: Ab jetzt zählt die nächste Helligkeit als richtig. */
    fun reset() {
        reference = null
        deviatingMs = 0
    }

    fun update(brightness: Float, locked: Boolean, tickMs: Long) {
        if (!locked) return reset()
        val expected = reference ?: brightness.also { reference = it }
        if (expected <= 0f) return reset()
        deviatingMs = if (abs(brightness / expected - 1) > MAX_DEVIATION) deviatingMs + tickMs else 0
    }

    companion object {
        const val MAX_DEVIATION = 0.2f

        /** Eine Hand oder Person vor der Kamera ist schneller wieder weg. */
        const val STALE_MS = 5_000L
    }
}
