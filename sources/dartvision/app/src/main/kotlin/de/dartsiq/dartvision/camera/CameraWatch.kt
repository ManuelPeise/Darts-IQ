package de.dartsiq.dartvision.camera

/**
 * Erkennt, ob die Kamera ausgefallen ist: Es kommen keine Frames mehr oder nur noch schwarze (Kamerazugriff gesperrt,
 * Licht aus). Reine Auswertung ohne Android; [CameraController] ruft [update] regelmäßig auf.
 */
class CameraWatch {
    enum class Failure { NO_FRAMES, DARK }

    var failure: Failure? = null
        private set

    private var lastFrames = 0
    /** Letzte Änderung des Frame-Zählers; null = Überwachung beginnt neu. */
    private var lastFrameMs: Long? = null
    private var darkSinceMs: Long? = null
    private var attempts = 0
    private var nextAttemptMs = 0L

    /** true: Die Kamera jetzt neu verbinden. Im Hintergrund steht sie absichtlich, dort wird nichts gewertet. */
    fun update(nowMs: Long, frames: Int, brightness: Float, foreground: Boolean): Boolean {
        val last = lastFrameMs
        if (!foreground || last == null) {
            lastFrameMs = if (foreground) nowMs else null
            lastFrames = frames
            darkSinceMs = null
            attempts = 0
            nextAttemptMs = 0
            return false
        }
        if (frames != lastFrames) {
            lastFrames = frames
            lastFrameMs = nowMs
            attempts = 0
            nextAttemptMs = 0
            if (brightness >= DARK_BRIGHTNESS) {
                darkSinceMs = null
                failure = null
            } else {
                val since = darkSinceMs ?: nowMs.also { darkSinceMs = it }
                if (nowMs - since >= DARK_MS) failure = Failure.DARK
            }
            return false
        }
        if (nowMs - last < NO_FRAMES_MS) return false
        failure = Failure.NO_FRAMES
        darkSinceMs = null
        if (nowMs < nextAttemptMs) return false
        nextAttemptMs = nowMs + RETRY_MS[minOf(attempts++, RETRY_MS.lastIndex)]
        return true
    }

    companion object {
        /** Der erste Frame kommt nach dem Start in gut 1 s; Fotos halten den Stream höchstens kurz an. */
        const val NO_FRAMES_MS = 5000L
        const val DARK_MS = 3000L

        /** Mittlere Helligkeit (0–255); im Spiel liegt sie um 100. */
        const val DARK_BRIGHTNESS = 20f
        private val RETRY_MS = longArrayOf(5_000, 10_000, 20_000, 30_000)
    }
}
