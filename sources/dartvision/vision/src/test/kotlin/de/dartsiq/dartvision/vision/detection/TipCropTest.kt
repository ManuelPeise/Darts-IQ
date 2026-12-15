package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.Point2
import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import kotlin.math.sqrt

class TipCropTest {
    @Test
    fun anchorAndUpDirectionMapLikeTraining() {
        val anchor = Point2(1500.0, 2000.0)
        val up = Point2(0.6, -0.8)
        val crop = TipCrop(anchor, up)
        // Barrel-Ende liegt im Ausschnitt bei (48, 48)
        val a = crop.toImage(TipModel.ANCHOR_X, TipModel.ANCHOR_Y)
        assertEquals(anchor.x, a.x, 1e-9)
        assertEquals(anchor.y, a.y, 1e-9)
        // Im Ausschnitt nach unten (Richtung Spitze) = im Bild entgegen „up“
        val b = crop.toImage(TipModel.ANCHOR_X, TipModel.ANCHOR_Y + 10)
        assertEquals(anchor.x - 6.0, b.x, 1e-9)
        assertEquals(anchor.y + 8.0, b.y, 1e-9)
    }

    @Test
    fun inputSamplesFrameWithOffset() {
        // Waagrechter Farbverlauf im Bildausschnitt ab (100, 200); Rot = x-Koordinate im ganzen Bild
        val w = 400
        val h = 400
        val frame = RgbFrame(w, h, IntArray(w * h) { ((it % w + 100) % 256) shl 16 }, x0 = 100, y0 = 200)
        val anchor = Point2(300.0, 400.0)
        val crop = TipCrop(anchor, Point2(0.0, -1.0)) // Dart zeigt nach oben: keine Drehung
        val input = crop.input(frame)
        val v = input[TipModel.ANCHOR_Y.toInt() * TipModel.CROP_W + TipModel.ANCHOR_X.toInt()] * 255.0
        assertEquals(300.0 % 256, v, 0.51)
        assertEquals(1.0, sqrt(1.0), 0.0)
    }
}
