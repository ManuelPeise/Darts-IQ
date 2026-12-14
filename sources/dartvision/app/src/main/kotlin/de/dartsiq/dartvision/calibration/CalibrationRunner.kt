package de.dartsiq.dartvision.calibration

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.BoardCalibration
import de.dartsiq.dartvision.vision.calibration.BoardCalibrator
import de.dartsiq.dartvision.vision.calibration.BoardImage
import org.opencv.android.Utils
import org.opencv.core.Mat
import org.opencv.imgproc.Imgproc

/** Ergebnis eines Kalibrierlaufs auf einem Foto. */
data class CalibrationOutcome(
    val calibration: BoardCalibration,
    val preview: Bitmap,
    val durationMs: Long,
)

/**
 * Führt die Kalibrierung auf einem JPEG in voller Auflösung aus (Sensor-Ausrichtung, EXIF wird
 * bewusst ignoriert). Rechenintensiv – nur auf einem Hintergrund-Thread aufrufen.
 */
class CalibrationRunner(private val calibrator: BoardCalibrator = BoardCalibrator()) {

    fun run(jpeg: ByteArray, upInImage: Point2): CalibrationOutcome {
        val start = System.currentTimeMillis()
        val options = BitmapFactory.Options().apply { inPreferredConfig = Bitmap.Config.ARGB_8888 }
        val bitmap = BitmapFactory.decodeByteArray(jpeg, 0, jpeg.size, options)
            ?: throw IllegalArgumentException("Bild konnte nicht gelesen werden")
        try {
            val coarse = run {
                val rgba = Mat()
                val bgr = Mat()
                try {
                    Utils.bitmapToMat(bitmap, rgba)
                    Imgproc.cvtColor(rgba, bgr, Imgproc.COLOR_RGBA2BGR)
                    rgba.release()
                    CoarseBoardDetector.detect(bgr)
                } finally {
                    rgba.release()
                    bgr.release()
                }
            }
            val image = run {
                val pixels = IntArray(bitmap.width * bitmap.height)
                bitmap.getPixels(pixels, 0, bitmap.width, 0, 0, bitmap.width, bitmap.height)
                BoardImage.fromArgb(pixels, bitmap.width, bitmap.height)
            }
            val calibration = calibrator.calibrate(image, coarse, upInImage)
            val preview = CalibrationOverlay.render(bitmap, calibration)
            return CalibrationOutcome(calibration, preview, System.currentTimeMillis() - start)
        } finally {
            bitmap.recycle()
        }
    }
}
