package de.dartsiq.dartvision.detection

import android.content.Context
import java.io.IOException
import java.security.MessageDigest

/** Modelldatei samt Herkunft, unabhängig davon, woher sie kommt. */
class ModelFile(
    /** Name des Trainingslaufs, für Protokoll und Anzeige. */
    val name: String,
    val bytes: ByteArray,
) {
    val sha256: String by lazy {
        MessageDigest.getInstance("SHA-256").digest(bytes).joinToString("") { "%02x".format(it) }
    }
}

/**
 * Besorgt das Spitzen-Modell. Heute immer das mitgelieferte (assets/tip_net.onnx, Name in assets/tip_net.txt).
 * Ein später nachgeladenes Modell käme hier hinzu: Prüfsumme vergleichen, sonst Rückfall auf das mitgelieferte.
 */
class ModelSource(private val context: Context) {
    /** null, wenn kein Modell mitgeliefert ist (dann klassische Spitzenverfolgung). */
    fun load(): ModelFile? {
        val bytes = readAsset("tip_net.onnx") ?: return null
        return ModelFile(readAsset("tip_net.txt")?.toString(Charsets.UTF_8)?.trim() ?: "tip_net.onnx", bytes)
    }

    private fun readAsset(name: String): ByteArray? = try {
        context.assets.open(name).use { it.readBytes() }
    } catch (_: IOException) {
        null
    }
}
