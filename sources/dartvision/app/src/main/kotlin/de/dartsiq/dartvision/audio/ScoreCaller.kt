package de.dartsiq.dartvision.audio

import android.content.Context
import android.speech.tts.TextToSpeech
import android.speech.tts.Voice
import java.util.Locale

/**
 * Caller: sagt die Punkte einer Aufnahme auf Englisch an, wie in der Web-App (britische Stimme, Tempo 0,95).
 * Nutzt die Sprachausgabe des Geräts; ohne passende Stimme bleibt die App stumm.
 */
class ScoreCaller(context: Context) {
    private var ready = false
    private val tts: TextToSpeech = TextToSpeech(context.applicationContext) { status -> onInit(status) }

    private fun onInit(status: Int) {
        if (status != TextToSpeech.SUCCESS) {
            android.util.Log.w("DartVision", "Sprachausgabe nicht verfügbar ($status)")
            return
        }
        ready = try {
            val voice = pickVoice()
            if (voice != null) tts.setVoice(voice) == TextToSpeech.SUCCESS
            else tts.setLanguage(Locale.UK) >= TextToSpeech.LANG_AVAILABLE || tts.setLanguage(Locale.US) >= TextToSpeech.LANG_AVAILABLE
        } catch (e: Exception) {
            android.util.Log.w("DartVision", "Keine englische Stimme", e)
            false
        }
        tts.setSpeechRate(0.95f)
    }

    /** Britische Stimme bevorzugen, sonst irgendeine englische; nur Stimmen, die ohne Internet funktionieren. */
    private fun pickVoice(): Voice? {
        val voices = tts.voices.orEmpty().filter {
            it.locale.language == "en" && !it.isNetworkConnectionRequired &&
                TextToSpeech.Engine.KEY_FEATURE_NOT_INSTALLED !in it.features.orEmpty()
        }
        return voices.firstOrNull { it.locale.country == "GB" } ?: voices.firstOrNull()
    }

    fun call(score: Int) {
        if (!ready) return
        // Kurz warten, damit die Ansage nicht in die zwei Töne für die leere Scheibe fällt
        tts.playSilentUtterance(PAUSE_MS, TextToSpeech.QUEUE_FLUSH, null)
        tts.speak(text(score), TextToSpeech.QUEUE_ADD, null, "score")
    }

    fun stop() {
        tts.stop()
    }

    fun release() {
        ready = false
        tts.shutdown()
    }

    companion object {
        private const val PAUSE_MS = 400L

        /** Wie callPoints in der Web-App (caller.ts). */
        fun text(score: Int): String = when (score) {
            0 -> "No score"
            180 -> "One hundred and eighty!"
            else -> score.toString()
        }
    }
}
