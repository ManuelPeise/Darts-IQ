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

    override var callerCursor: CallerCursor?
        get() = if (prefs.contains(KEY_CALLER_GAME)) CallerCursor(prefs.getLong(KEY_CALLER_GAME, 0), prefs.getInt(KEY_CALLER_SEQUENCE, 0)) else null
        set(value) {
            val edit = prefs.edit()
            if (value == null) edit.remove(KEY_CALLER_GAME).remove(KEY_CALLER_SEQUENCE)
            else edit.putLong(KEY_CALLER_GAME, value.gameId).putInt(KEY_CALLER_SEQUENCE, value.sequence)
            edit.apply()
        }

    private companion object {
        const val KEY_URL = "base_url"
        const val KEY_TOKEN = "sensor_token"
        const val KEY_BOARD = "board_name"
        const val KEY_CALLER_GAME = "caller_game"
        const val KEY_CALLER_SEQUENCE = "caller_sequence"
    }
}
