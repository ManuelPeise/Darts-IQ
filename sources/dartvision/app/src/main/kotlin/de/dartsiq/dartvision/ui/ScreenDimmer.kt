package de.dartsiq.dartvision.ui

import android.provider.Settings
import android.view.Window
import android.view.WindowManager
import de.dartsiq.dartvision.config.DisplayConfig
import de.dartsiq.dartvision.diagnostics.AppLog
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.util.Locale

/**
 * Dunkelt das Display im laufenden Spiel nach kurzer Zeit ohne Berührung ab (weniger Wärme und Akkuverbrauch).
 * Gilt nur für das Fenster dieser App; die Einstellung des Geräts bleibt unverändert und braucht keine Berechtigung.
 */
class ScreenDimmer(private val window: Window, private val config: DisplayConfig, private val scope: CoroutineScope) {
    private var playing = false
    private var job: Job? = null

    fun setPlaying(on: Boolean) {
        if (playing == on) return
        playing = on
        onTouch()
    }

    /** Sofort wieder normale Helligkeit; im Spiel beginnt die Wartezeit neu. */
    fun onTouch() {
        job?.cancel()
        setBrightness(WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE)
        if (!playing) return
        job = scope.launch {
            delay(config.dimAfterMs)
            // Relativ zur Geräteeinstellung: Die Werte sind linear, ein Regler in der Mitte kann schon unter 0,2 liegen
            val normal = systemBrightness()
            val dimmed = minOf(normal, maxOf(normal * config.dimFactor, config.minBrightness))
            AppLog.i("Display gedimmt: %.3f → %.3f".format(Locale.ROOT, normal, dimmed))
            setBrightness(dimmed)
        }
    }

    private fun systemBrightness(): Float =
        Settings.System.getInt(window.context.contentResolver, Settings.System.SCREEN_BRIGHTNESS, MAX_SYSTEM_BRIGHTNESS) /
            MAX_SYSTEM_BRIGHTNESS.toFloat()

    private fun setBrightness(value: Float) {
        val attributes = window.attributes
        if (attributes.screenBrightness == value) return
        attributes.screenBrightness = value
        window.attributes = attributes
    }

    private companion object {
        const val MAX_SYSTEM_BRIGHTNESS = 255
    }
}
