package de.dartsiq.dartvision.camera

import android.content.Context

/** Dauerhafte Kameraeinstellungen (Zoom bleibt zwischen App-Starts erhalten). */
class SettingsStore(context: Context) {
    private val prefs = context.getSharedPreferences("camera_settings", Context.MODE_PRIVATE)

    var zoomRatio: Float
        get() = prefs.getFloat(KEY_ZOOM, 1f)
        set(value) = prefs.edit().putFloat(KEY_ZOOM, value).apply()

    private companion object {
        const val KEY_ZOOM = "zoom_ratio"
    }
}
