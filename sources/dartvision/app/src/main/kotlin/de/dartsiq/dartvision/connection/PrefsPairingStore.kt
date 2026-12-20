package de.dartsiq.dartvision.connection

import android.content.Context

/** Kopplung im privaten App-Speicher (vom Backup ausgenommen, siehe Manifest). Nie protokollieren. */
class PrefsPairingStore(context: Context) : PairingStore {
    private val prefs = context.getSharedPreferences("board_connection", Context.MODE_PRIVATE)

    override var pairing: Pairing?
        get() {
            val baseUrl = prefs.getString(KEY_URL, null) ?: return null
            val token = prefs.getString(KEY_TOKEN, null) ?: return null
            return Pairing(baseUrl, token, prefs.getString(KEY_BOARD, null) ?: "Board")
        }
        set(value) {
            val edit = prefs.edit().clear()
            if (value != null) {
                edit.putString(KEY_URL, value.baseUrl).putString(KEY_TOKEN, value.sensorToken).putString(KEY_BOARD, value.boardName)
            }
            edit.apply()
        }

    private companion object {
        const val KEY_URL = "base_url"
        const val KEY_TOKEN = "sensor_token"
        const val KEY_BOARD = "board_name"
    }
}
