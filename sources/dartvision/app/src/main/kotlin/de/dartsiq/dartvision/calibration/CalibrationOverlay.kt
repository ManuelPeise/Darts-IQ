package de.dartsiq.dartvision.calibration

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Matrix
import android.graphics.Paint
import android.graphics.Path
import de.dartsiq.dartvision.geometry.BoardDimensions
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.BoardCalibration
import kotlin.math.PI
import kotlin.math.cos
import kotlin.math.sin

/** Zeichnet das Kalibrierergebnis (gemessene Bänder, Drähte, Zahlen) in eine verkleinerte Vorschau. */
object CalibrationOverlay {

    fun render(source: Bitmap, calibration: BoardCalibration, scale: Float = 0.35f, displayRotation: Int = 90): Bitmap {
        val w = (source.width * scale).toInt()
        val h = (source.height * scale).toInt()
        val bmp = Bitmap.createScaledBitmap(source, w, h, true).copy(Bitmap.Config.ARGB_8888, true)
        val canvas = Canvas(bmp)
        val imageFromBoard = calibration.boardFromImage.inverse()
        fun toView(p: Point2): Point2 = imageFromBoard.map(p) * scale.toDouble()

        val line = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            color = Color.CYAN
            style = Paint.Style.STROKE
            strokeWidth = 1.5f
        }
        val p = calibration.profile
        val radii = listOf(
            BoardDimensions.DOUBLE_BULL_RADIUS, BoardDimensions.OUTER_BULL_RADIUS,
            p.tripleInnerMm, p.tripleOuterMm, p.doubleInnerMm, p.doubleOuterMm,
        )
        for (r in radii) {
            val path = Path()
            for (k in 0..360) {
                val a = 2 * PI * k / 360
                val q = toView(Point2(r * cos(a), r * sin(a)))
                if (k == 0) path.moveTo(q.x.toFloat(), q.y.toFloat()) else path.lineTo(q.x.toFloat(), q.y.toFloat())
            }
            canvas.drawPath(path, line)
        }
        for (i in 0 until 20) {
            val a = BoardDimensions.wireAngle(i)
            val q0 = toView(Point2(BoardDimensions.OUTER_BULL_RADIUS * cos(a), BoardDimensions.OUTER_BULL_RADIUS * sin(a)))
            val q1 = toView(Point2(p.doubleOuterMm * cos(a), p.doubleOuterMm * sin(a)))
            canvas.drawLine(q0.x.toFloat(), q0.y.toFloat(), q1.x.toFloat(), q1.y.toFloat(), line)
        }

        val rotated = Matrix().apply { postRotate(displayRotation.toFloat()) }
        val display = Bitmap.createBitmap(bmp, 0, 0, w, h, rotated, true)
        bmp.recycle()

        // Zahlen nach dem Drehen zeichnen, damit sie aufrecht stehen
        val text = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            color = Color.YELLOW
            textSize = 28f
            textAlign = Paint.Align.CENTER
            isFakeBoldText = true
        }
        val out = display.copy(Bitmap.Config.ARGB_8888, true)
        display.recycle()
        val c2 = Canvas(out)
        for (i in 0 until 20) {
            val a = BoardDimensions.sectorCenterAngle(i)
            val q = toView(Point2(188 * cos(a), 188 * sin(a)))
            val pts = floatArrayOf(q.x.toFloat(), q.y.toFloat())
            rotationMatrix(w, h, displayRotation).mapPoints(pts)
            c2.drawText(BoardDimensions.SECTORS[i].toString(), pts[0], pts[1] + 10f, text)
        }
        return out
    }

    /** Abbildung eines Punkts aus dem ungedrehten in das gedrehte Bild (wie Bitmap.createBitmap mit Drehung). */
    private fun rotationMatrix(w: Int, h: Int, degrees: Int): Matrix = Matrix().apply {
        postRotate(degrees.toFloat())
        val pts = floatArrayOf(0f, 0f, w.toFloat(), 0f, 0f, h.toFloat(), w.toFloat(), h.toFloat())
        mapPoints(pts)
        val minX = minOf(pts[0], pts[2], pts[4], pts[6])
        val minY = minOf(pts[1], pts[3], pts[5], pts[7])
        postTranslate(-minX, -minY)
    }
}
