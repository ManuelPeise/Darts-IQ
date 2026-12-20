package de.dartsiq.dartvision.detection

import ai.onnxruntime.OnnxTensor
import ai.onnxruntime.OrtEnvironment
import ai.onnxruntime.OrtSession
import android.content.Context
import de.dartsiq.dartvision.vision.detection.TipModel
import de.dartsiq.dartvision.vision.detection.TipPrediction
import java.nio.FloatBuffer

/**
 * Spitzen-Modell aus den App-Assets (assets/tip_net.onnx, Export von tools/ml/train_tip.py) über ONNX Runtime.
 * Neues Modell: Datei ersetzen (als eine Datei ohne .onnx.data) und den Namen in assets/tip_net.txt eintragen.
 */
class OnnxTipModel private constructor(
    private val env: OrtEnvironment,
    private val session: OrtSession,
    /** Name des Trainingslaufs (aus assets/tip_net.txt), für Protokoll und Anzeige. */
    val name: String,
) : TipModel, AutoCloseable {

    private val shape = longArrayOf(1, 3, TipModel.CROP_H.toLong(), TipModel.CROP_W.toLong())

    private var closed = false

    @Synchronized
    override fun predict(input: FloatArray): TipPrediction {
        check(!closed) { "Modell ist geschlossen" }
        OnnxTensor.createTensor(env, FloatBuffer.wrap(input), shape).use { tensor ->
            session.run(mapOf(INPUT to tensor)).use { result ->
                @Suppress("UNCHECKED_CAST")
                val xy = (result.get(OUTPUT_XY).get().value as Array<FloatArray>)[0]
                val conf = (result.get(OUTPUT_CONF).get().value as FloatArray)[0]
                return TipPrediction(xy[0].toDouble(), xy[1].toDouble(), conf.toDouble())
            }
        }
    }

    /** Wartet auf eine laufende Berechnung: Schließen mittendrin könnte die App nativ abstürzen lassen. */
    @Synchronized
    override fun close() {
        if (closed) return
        closed = true
        session.close()
    }

    companion object {
        private const val ASSET = "tip_net.onnx"
        private const val ASSET_NAME = "tip_net.txt"
        private const val INPUT = "crop"
        private const val OUTPUT_XY = "tip_xy"
        private const val OUTPUT_CONF = "confidence"

        /** Lädt das Modell; null, wenn keines in den Assets liegt (dann klassische Spitzenverfolgung). */
        fun load(context: Context): OnnxTipModel? {
            val bytes = try {
                context.assets.open(ASSET).use { it.readBytes() }
            } catch (_: java.io.IOException) {
                return null
            }
            val name = try {
                context.assets.open(ASSET_NAME).use { it.readBytes().toString(Charsets.UTF_8).trim() }
            } catch (_: java.io.IOException) {
                ASSET
            }
            val env = OrtEnvironment.getEnvironment()
            val options = OrtSession.SessionOptions().apply { setIntraOpNumThreads(2) }
            return OnnxTipModel(env, env.createSession(bytes, options), name)
        }
    }
}
