package de.dartsiq.dartvision.detection

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.BitmapRegionDecoder
import android.graphics.Rect
import android.media.ExifInterface
import android.os.Build
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.detection.RgbFrame
import java.io.ByteArrayInputStream
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

/**
 * Liest aus einem JPEG nur den Bereich um die Scheibe (spart Speicher: ca. 1/4 des Bildes).
 * Sensor-Ausrichtung, die EXIF-Drehung wird wie bei der Kalibrierung bewusst ignoriert.
 */
object FrameDecoder {
    /** px Rand um die Suchmaske (Modell-Ausschnitt reicht bis ca. 150 px über das Barrel-Ende hinaus). */
    private const val MARGIN_PX = 220

    fun size(jpeg: ByteArray): Pair<Int, Int> {
        val o = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeByteArray(jpeg, 0, jpeg.size, o)
        return o.outWidth to o.outHeight
    }

    /** Kleines Graustufenbild des ganzen Fotos, vergleichbar mit der Vorschau des Analyse-Streams. */
    fun thumbnail(jpeg: ByteArray): de.dartsiq.dartvision.vision.monitor.LumaThumbnail? {
        val o = BitmapFactory.Options().apply { inSampleSize = 4 }
        val bmp = BitmapFactory.decodeByteArray(jpeg, 0, jpeg.size, o) ?: return null
        try {
            val px = IntArray(bmp.width * bmp.height)
            bmp.getPixels(px, 0, bmp.width, 0, 0, bmp.width, bmp.height)
            val luma = ByteArray(px.size) {
                val p = px[it]
                ((((p shr 16) and 0xFF) * 4899 + ((p shr 8) and 0xFF) * 9617 + (p and 0xFF) * 1868 + 8192) shr 14).toByte()
            }
            return de.dartsiq.dartvision.vision.monitor.LumaThumbnail.fromLuma(luma, bmp.width, bmp.height, bmp.width)
        } finally {
            bmp.recycle()
        }
    }

    /**
     * Wirksame Brennweite (35-mm-Äquivalent) bei digitalem Zoom [zoom]: 23 mm · Zoom, falls EXIF den Zoom nicht
     * schon enthält (größerer Wert gewinnt).
     */
    fun effectiveFocal35(jpeg: ByteArray, zoom: Double): Double = maxOf(focal35(jpeg), 23.0 * zoom)

    /** Brennweite (35-mm-Äquivalent) aus EXIF, sonst 23 mm (S24-Hauptkamera). */
    fun focal35(jpeg: ByteArray): Double = try {
        ExifInterface(ByteArrayInputStream(jpeg)).getAttributeInt(ExifInterface.TAG_FOCAL_LENGTH_IN_35MM_FILM, 0)
            .takeIf { it > 0 }?.toDouble() ?: 23.0
    } catch (_: Exception) {
        23.0
    }

    /** Bildbereich um den Kreis [radiusMm] (Scheibenkoordinaten) zuzüglich Rand. */
    fun boardRect(boardFromImage: Homography, radiusMm: Double, width: Int, height: Int): Rect {
        val imageFromBoard = boardFromImage.inverse()
        var minX = Double.MAX_VALUE; var minY = Double.MAX_VALUE
        var maxX = -Double.MAX_VALUE; var maxY = -Double.MAX_VALUE
        for (k in 0 until 72) {
            val a = 2 * PI * k / 72
            val p = imageFromBoard.map(Point2(radiusMm * cos(a), radiusMm * sin(a)))
            minX = minOf(minX, p.x); minY = minOf(minY, p.y); maxX = maxOf(maxX, p.x); maxY = maxOf(maxY, p.y)
        }
        return Rect(
            (minX.toInt() - MARGIN_PX).coerceIn(0, width - 1),
            (minY.toInt() - MARGIN_PX).coerceIn(0, height - 1),
            (maxX.toInt() + MARGIN_PX).coerceIn(1, width),
            (maxY.toInt() + MARGIN_PX).coerceIn(1, height),
        )
    }

    fun decode(jpeg: ByteArray, rect: Rect): RgbFrame {
        val decoder = if (Build.VERSION.SDK_INT >= 31) {
            BitmapRegionDecoder.newInstance(jpeg, 0, jpeg.size)
        } else {
            @Suppress("DEPRECATION")
            BitmapRegionDecoder.newInstance(jpeg, 0, jpeg.size, false)
        } ?: throw IllegalArgumentException("Bild konnte nicht gelesen werden")
        try {
            val options = BitmapFactory.Options().apply { inPreferredConfig = Bitmap.Config.ARGB_8888 }
            val bmp = decoder.decodeRegion(rect, options) ?: throw IllegalArgumentException("Bildbereich konnte nicht gelesen werden")
            try {
                val pixels = IntArray(bmp.width * bmp.height)
                bmp.getPixels(pixels, 0, bmp.width, 0, 0, bmp.width, bmp.height)
                return RgbFrame(bmp.width, bmp.height, pixels, rect.left, rect.top)
            } finally {
                bmp.recycle()
            }
        } finally {
            decoder.recycle()
        }
    }
}
