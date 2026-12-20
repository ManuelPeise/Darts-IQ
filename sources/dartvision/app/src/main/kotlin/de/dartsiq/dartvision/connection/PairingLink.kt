package de.dartsiq.dartvision.connection

import java.net.URI
import java.net.URISyntaxException
import java.net.URLDecoder

/** Inhalt des QR-Codes „Kamera koppeln“: `http://192.168.178.46:8080/sensor?code=…`. */
data class PairingLink(
    /** Adresse des Servers ohne Schrägstrich am Ende. */
    val baseUrl: String,
    /** Einmalig gültig; nie speichern oder protokollieren. */
    val code: String,
) {
    val isEncrypted: Boolean get() = baseUrl.startsWith("https://")

    companion object {
        private const val PATH = "/sensor"

        /** null, wenn es kein Kopplungscode ist (z. B. der QR-Code für Mitspieler). */
        fun parse(text: String): PairingLink? {
            val uri = try {
                URI(text.trim())
            } catch (_: URISyntaxException) {
                return null
            }
            val scheme = uri.scheme?.lowercase() ?: return null
            val path = uri.path ?: return null
            if (scheme != "http" && scheme != "https" || uri.host == null || !path.endsWith(PATH)) return null
            val code = uri.rawQuery.orEmpty().split("&")
                .firstOrNull { it.startsWith("code=") }
                ?.let { URLDecoder.decode(it.removePrefix("code="), "UTF-8") }
            if (code.isNullOrBlank()) return null
            val port = if (uri.port >= 0) ":${uri.port}" else ""
            return PairingLink("$scheme://${uri.host}$port${path.removeSuffix(PATH)}", code)
        }
    }
}
