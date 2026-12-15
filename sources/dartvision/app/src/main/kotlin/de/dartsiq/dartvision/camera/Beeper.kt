package de.dartsiq.dartvision.camera

import android.media.AudioManager
import android.media.ToneGenerator

/** Kurze Signaltöne: einer nach jedem Foto, zwei nach einem Leerbild. */
class Beeper {
    private val tone: ToneGenerator? = try {
        ToneGenerator(AudioManager.STREAM_NOTIFICATION, VOLUME)
    } catch (e: RuntimeException) {
        // Kein Tonerzeuger verfügbar (z. B. Audio-Ressourcen belegt) – dann eben ohne Ton
        null
    }

    fun single() {
        tone?.startTone(ToneGenerator.TONE_PROP_BEEP, 120)
    }

    fun double() {
        tone?.startTone(ToneGenerator.TONE_PROP_BEEP2, 300)
    }

    fun release() {
        tone?.release()
    }

    private companion object {
        const val VOLUME = 80
    }
}
