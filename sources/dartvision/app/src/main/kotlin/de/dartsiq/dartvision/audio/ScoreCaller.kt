package de.dartsiq.dartvision.audio

import android.content.Context
import android.os.Handler
import android.os.Looper
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import android.speech.tts.Voice
import de.dartsiq.dartvision.connection.Announcement
import de.dartsiq.dartvision.diagnostics.AppLog
import java.util.Locale

/**
 * Caller auf Englisch wie in der Web-App (britische Stimme, Tempo 0,95). Mit gekoppeltem Board spricht er die Ansagen des
 * Backends ([announce]), im freien Spiel ohne Board nur die Punkte der Aufnahme ([call]).
 * Nutzt die Sprachausgabe des Geräts; ohne passende Stimme bleibt die App stumm.
 */
class ScoreCaller(context: Context) {
    private var ready = false
    private val tts: TextToSpeech = TextToSpeech(context.applicationContext) { status -> onInit(status) }

    private fun onInit(status: Int) {
        if (status != TextToSpeech.SUCCESS) {
            AppLog.w("Sprachausgabe nicht verfügbar ($status)")
            return
        }
        ready = try {
            val voice = pickVoice()
            if (voice != null) tts.setVoice(voice) == TextToSpeech.SUCCESS
            else tts.setLanguage(Locale.UK) >= TextToSpeech.LANG_AVAILABLE || tts.setLanguage(Locale.US) >= TextToSpeech.LANG_AVAILABLE
        } catch (e: Exception) {
            AppLog.w("Keine englische Stimme", e)
            false
        }
        tts.setSpeechRate(0.95f)
        tts.setOnUtteranceProgressListener(object : UtteranceProgressListener() {
            override fun onStart(utteranceId: String?) = Unit

            override fun onDone(utteranceId: String?) = finished(utteranceId)

            @Deprecated("Ältere Sprachausgaben melden Fehler nur hier")
            override fun onError(utteranceId: String?) = finished(utteranceId)

            override fun onError(utteranceId: String?, errorCode: Int) = finished(utteranceId)
        })
    }

    private val main = Handler(Looper.getMainLooper())
    private val queue = AnnouncementQueue(::speak)
    private var utterances = 0

    /** Laufende Ansage und was danach geschieht. */
    private var current: Pair<String, () -> Unit>? = null

    /** Rückmeldung der Sprachausgabe aus einem fremden Thread. */
    private fun finished(utteranceId: String?) {
        main.post { complete(utteranceId) }
    }

    private fun complete(utteranceId: String?) {
        val (id, done) = current ?: return
        if (id != utteranceId) return
        current = null
        done()
    }

    private fun speak(item: Announcement, done: () -> Unit) {
        if (!ready) {
            done()
            return
        }
        val id = "announcement-${++utterances}"
        current = id to done
        // Vor einer Punktansage kurz warten: Sonst fällt sie in die zwei Töne für die leere Scheibe
        if (!item.isPlayerCall) tts.playSilentUtterance(PAUSE_MS, TextToSpeech.QUEUE_ADD, null)
        if (tts.speak(item.text, TextToSpeech.QUEUE_ADD, null, id) != TextToSpeech.SUCCESS) finished(id)
        // Manche Sprachausgaben melden das Ende nicht: nach dieser Zeit geht es trotzdem weiter
        main.postDelayed({ complete(id) }, MAX_SPEECH_MS)
    }

    /** Ansagen des Backends, der Reihe nach. [isNewGame]: Wartendes aus dem vorigen Spiel entfällt. */
    fun announce(items: List<Announcement>, isNewGame: Boolean) {
        if (isNewGame) queue.dropWaiting()
        queue.add(items)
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
        queue.clear()
        current = null
        tts.stop()
    }

    fun release() {
        ready = false
        main.removeCallbacksAndMessages(null)
        tts.shutdown()
    }

    companion object {
        private const val PAUSE_MS = 400L
        private const val MAX_SPEECH_MS = 8_000L

        fun text(score: Int): String = when (score) {
            0 -> "No score"
            180 -> "One hundred and eighty!"
            else -> score.toString()
        }
    }
}
