package de.dartsiq.dartvision.vision.monitor

/** Was das fertige Foto zeigt (Vorschau des Fotos gegen das vorige Foto und das Leerbild der Runde). */
enum class PhotoContent { EMPTY, HAND, UNCHANGED, DARTS }

/**
 * Prüft das Foto selbst statt der Vorschau bei der Auslösung: Die Aufnahme dauert rund 1,5 s, in dieser Zeit
 * kann eine Hand ins Bild kommen. Grenzen an rund 1200 Auto-Fotos vom 14.–19.12.2026 bestimmt.
 */
object PhotoCheck {
    /** Veränderte Pixel gegen das vorige Foto: Hände 873–3445 (4 Fotos), neue Darts höchstens 635. */
    const val HAND_MIN_CHANGED = 750

    /**
     * Bis hierher gilt ein Bild als unverändert (Vorschau und Foto). Unauffälligster bestätigter Dart im Foto: 11
     * (dunkler Dart auf dunklem Feld, Scheibe klein im Bild); ruhige Vorschau gegen Vorschau: 0–4.
     */
    const val UNCHANGED_MAX = 8

    fun classify(changedVsPrevious: Int?, changedVsEmpty: Int?): PhotoContent {
        // Leer zuerst: Werden drei Darts auf einmal gezogen, ändert sich ebenfalls viel
        if (changedVsEmpty != null && changedVsEmpty <= UNCHANGED_MAX) return PhotoContent.EMPTY
        if (changedVsPrevious != null && changedVsPrevious > HAND_MIN_CHANGED) return PhotoContent.HAND
        if (changedVsPrevious != null && changedVsPrevious <= UNCHANGED_MAX) return PhotoContent.UNCHANGED
        return PhotoContent.DARTS
    }
}

/**
 * Echte Ruhe vor der Kalibrierung: Über [windowMs] muss die mittlere Bewegung klein sein und das Bild darf nicht
 * wandern. Der Vergleich von Bild zu Bild allein übersieht langsames Wandern (Stativ setzt sich). Bleibt das Bild
 * unruhig (z. B. Rauschen bei wenig Licht), gilt es nach [timeoutMs] trotzdem als bereit, siehe [timedOut].
 */
class SettleDetector(private val windowMs: Long = 2000, private val timeoutMs: Long = 20_000) {
    private var start: LumaThumbnail? = null
    private var ms = 0L
    private var sum = 0.0
    private var count = 0
    private var waitedMs = 0L

    /** Die letzte Freigabe kam nur durch Zeitablauf. */
    var timedOut = false
        private set

    fun reset() {
        start = null
        ms = 0
        sum = 0.0
        count = 0
        waitedMs = 0
        timedOut = false
    }

    /** Einmal je Takt aufrufen; true, sobald das Bild ruhig genug zum Kalibrieren ist. */
    fun update(motion: Float, preview: LumaThumbnail?, tickMs: Long): Boolean {
        waitedMs += tickMs
        if (preview == null || motion > MAX_MOTION) {
            start = null
            return false
        }
        if (start == null) {
            start = preview
            ms = 0
            sum = 0.0
            count = 0
        }
        ms += tickMs
        sum += motion
        count++
        if (ms < windowMs) return false
        val shift = ImageShiftEstimator.estimate(start!!, preview).length
        val quiet = sum / count <= MAX_MEAN_MOTION && shift <= MAX_SHIFT_PREVIEW_PX
        start = null
        timedOut = !quiet && waitedMs >= timeoutMs
        return quiet || timedOut
    }

    companion object {
        /** Ruhiges Bild auf dem S24: 0,16–0,17; bei 0,20–0,46 war das Kalibrierfoto 1–4 px versetzt. */
        const val MAX_MEAN_MOTION = 0.2

        /** Einzelner Takt: darüber ist sicher Bewegung im Bild. */
        const val MAX_MOTION = 0.5f

        /** Pixel der Vorschau (320 breit); entspricht etwa 1 px im Foto. */
        const val MAX_SHIFT_PREVIEW_PX = 0.05
    }
}
