package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.floor
import kotlin.math.max
import kotlin.math.sin

/**
 * Macht Fotos vor und nach einer Bewegung der Kamera vergleichbar. Genau ist das nur in der Ebene der Scheibe; steckende
 * Darts stehen davor und verschieben sich bei größeren Bewegungen etwas.
 */
object FrameAlign {
    /** Kleinere Unterschiede gleicht die Erkennung selbst aus; Umrechnen würde das Bild nur unnötig weichzeichnen. */
    const val MIN_SHIFT_PX = 3.0

    /** Größter Abstand (px), um den ein Punkt am Rand der Scheibe zwischen beiden Kalibrierungen wandert. */
    fun shiftPx(old: Homography, new: Homography): Double {
        val a = old.inverse()
        val b = new.inverse()
        var largest = a.map(Point2.ORIGIN).distanceTo(b.map(Point2.ORIGIN))
        for (k in 0 until 12) {
            val angle = 2 * PI * k / 12
            val p = Point2(170 * cos(angle), 170 * sin(angle))
            largest = max(largest, a.map(p).distanceTo(b.map(p)))
        }
        return largest
    }

    /** [frame] (Kalibrierung [old]) so, wie ihn die Kamera mit der Kalibrierung [new] gesehen hätte. */
    fun align(frame: RgbFrame, old: Homography, new: Homography, x0: Int, y0: Int, width: Int, height: Int): RgbFrame {
        val toOld = old.inverse()
        val out = IntArray(width * height)
        for (y in 0 until height) for (x in 0 until width) {
            val p = toOld.map(new.map(Point2((x + x0).toDouble(), (y + y0).toDouble())))
            val sx = (p.x - frame.x0).coerceIn(0.0, frame.width - 1.001)
            val sy = (p.y - frame.y0).coerceIn(0.0, frame.height - 1.001)
            val ix = floor(sx).toInt()
            val iy = floor(sy).toInt()
            val fx = ((sx - ix) * 256).toInt()
            val fy = ((sy - iy) * 256).toInt()
            val i = iy * frame.width + ix
            val a = frame.pixels[i]
            val b = frame.pixels[i + 1]
            val c = frame.pixels[i + frame.width]
            val d = frame.pixels[i + frame.width + 1]
            var rgb = 0
            for (shift in intArrayOf(16, 8, 0)) {
                val top = ((a shr shift) and 0xFF) * (256 - fx) + ((b shr shift) and 0xFF) * fx
                val bottom = ((c shr shift) and 0xFF) * (256 - fx) + ((d shr shift) and 0xFF) * fx
                rgb = rgb or (((top * (256 - fy) + bottom * fy + 32768) shr 16) shl shift)
            }
            out[y * width + x] = rgb
        }
        return RgbFrame(width, height, out, x0, y0)
    }
}
