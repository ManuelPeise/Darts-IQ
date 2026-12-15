// Vergleich der Kotlin-Erkennung mit tools/detect_reference.py auf den markierten Sitzungen.
// Kein Teil des Gradle-Builds: wird mit kotlinc zusammen mit geometry/ und vision/ übersetzt (siehe run_parity.sh).
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.vision.detection.CameraPose
import de.dartsiq.dartvision.vision.detection.HitStatus
import de.dartsiq.dartvision.vision.detection.RgbFrame
import de.dartsiq.dartvision.vision.detection.ThrowEvaluator
import de.dartsiq.dartvision.vision.detection.TipModel
import de.dartsiq.dartvision.vision.detection.TipPrediction
import java.io.File
import java.nio.ByteBuffer
import java.nio.ByteOrder
import javax.imageio.ImageIO

/** Modell über tools/parity/ort_bridge.py (ONNX Runtime in Python). */
class BridgeModel(python: String, bridge: String, model: String) : TipModel {
    private val proc = ProcessBuilder(python, bridge, model).redirectError(ProcessBuilder.Redirect.INHERIT).start()
    private val out = proc.outputStream
    private val reader = proc.inputStream.bufferedReader()

    override fun predict(input: FloatArray): TipPrediction {
        val buf = ByteBuffer.allocate(input.size * 4).order(ByteOrder.LITTLE_ENDIAN)
        for (v in input) buf.putFloat(v)
        out.write(buf.array())
        out.flush()
        val p = reader.readLine().trim().split(" ").map { it.toDouble() }
        return TipPrediction(p[0], p[1], p[2])
    }
}

fun load(f: File): RgbFrame {
    val img = ImageIO.read(f) // ImageIO wendet die EXIF-Drehung nicht an (wie IMREAD_IGNORE_ORIENTATION)
    val w = img.width
    val h = img.height
    return RgbFrame(w, h, img.getRGB(0, 0, w, h, null, 0, w))
}

fun num(s: String, key: String): Double = Regex("\"$key\":\\s*([-0-9.eE]+)").find(s)!!.groupValues[1].toDouble()

fun main(args: Array<String>) {
    // <sitzung> <gt.csv> <calib.json> <modell.onnx|-> <erstes Bild|-> <ausgabe.tsv> [python] [bridge]
    val session = File(args[0])
    val calib = File(args[2]).readText()
    val m = Regex("\"boardFromImage\":\\s*\\[([^]]*)]").find(calib)!!.groupValues[1].split(",").map { it.trim().toDouble() }
    val h = Homography(m.toDoubleArray())
    val profile = BoardProfile(num(calib, "tripleCenter"), num(calib, "tripleWidth"), num(calib, "doubleCenter"), num(calib, "doubleWidth"))
    val pose = CameraPose(h, num(calib, "width").toInt(), num(calib, "height").toInt(), num(calib, "focal35"))
    val model = if (args[3] == "-") null else BridgeModel(args.getOrElse(6) { "python3" }, args.getOrElse(7) { "ort_bridge.py" }, args[3])
    val evaluator = ThrowEvaluator(h, profile, pose, model)
    val first = args[4].takeIf { it != "-" }

    // Prüfdatei wie read_ground_truth in Python
    val rows = File(args[1]).readLines(Charsets.UTF_8).map { it.removePrefix("﻿") }
        .filter { it.isNotBlank() && !it.startsWith("#") }.map { it.split(";") }
    val lastEmpty = HashMap<String, String?>()
    var cur: String? = null
    for (r in rows) {
        if (r[3] == "empty") cur = r[0]
        lastEmpty[r[0]] = cur
    }
    val cache = LinkedHashMap<String, RgbFrame>()
    fun frame(name: String): RgbFrame = cache.getOrPut(name) {
        if (cache.size > 4) cache.remove(cache.keys.first())
        load(File(session, name))
    }
    File(args[5]).printWriter().use { pw ->
        pw.println("image\tfield\tstatus\tchoices\ttip_x\ttip_y\tconf\tms")
        for (r in rows) {
            if (r[1].isEmpty() || (first != null && r[0] < first)) continue
            if (r[3] == "occluded" || r[3] == "unknown") continue
            val t0 = System.currentTimeMillis()
            val emptyName = lastEmpty[r[0]]
            val empty = if (emptyName != null && emptyName != r[1]) frame(emptyName) else null
            val ev = evaluator.evaluate(frame(r[1]), frame(r[0]), empty)
            val ms = System.currentTimeMillis() - t0
            if (ev == null) {
                pw.println("${r[0]}\t-\t-\t-\t\t\t\t$ms")
                continue
            }
            val res = ev.result
            val st = if (res.status == HitStatus.CONFIRMED) "BESTÄTIGT" else "GESCHÄTZT"
            pw.println("${r[0]}\t${res.field.label}\t$st\t${res.choices.joinToString("/") { it.label }}\t" +
                "%.2f\t%.2f\t%s\t$ms".format(java.util.Locale.ROOT, ev.detection.tip.x, ev.detection.tip.y, ev.detection.modelConfidence?.let { "%.3f".format(java.util.Locale.ROOT, it) } ?: ""))
            pw.flush()
        }
    }
    System.exit(0)
}
