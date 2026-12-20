package de.dartsiq.dartvision.vision.monitor

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Test
import kotlin.math.abs
import kotlin.random.Random

/** Die schnelle Rechnung (gleitende Summen, vorzeitiger Abbruch) muss genau das Ergebnis der einfachen liefern. */
class EmptyBoardCheckContrastTest {
    private val w = 320
    private val h = 240

    private fun reflect(i: Int, n: Int) = if (i < 0) -i else if (i >= n) 2 * n - 2 - i else i

    private fun simpleContrast(t: LumaThumbnail) = IntArray(w * h) { i ->
        var sum = 0
        for (dy in -4..4) for (dx in -4..4) sum += t.data[reflect(i / w + dy, h) * w + reflect(i % w + dx, w)].toInt() and 0xFF
        Math.round(128.0 * (t.data[i].toInt() and 0xFF) / (sum / 81.0 + 8.0)).toInt()
    }

    private fun simpleChanged(ref: IntArray, cur: IntArray): Int {
        var n = 0
        for (y in 1 until h - 1) for (x in 1 until w - 1) {
            if ((-1..1).all { dy -> (-1..1).all { dx -> abs(cur[y * w + x] - ref[(y + dy) * w + x + dx]) > 30 } }) n++
        }
        return n
    }

    @Test
    fun `gleiches Ergebnis wie die einfache Rechnung`() {
        val random = Random(1)
        val a = LumaThumbnail(w, h, random.nextBytes(w * h))
        val b = LumaThumbnail(w, h, ByteArray(w * h) { if (random.nextInt(4) == 0) random.nextInt().toByte() else a.data[it] })
        val ca = simpleContrast(a)
        val cb = simpleContrast(b)
        assertEquals(ca.toList(), EmptyBoardCheck.relativeContrast(a).toList())
        assertEquals(simpleChanged(ca, cb), EmptyBoardCheck.changedPixels(a, b))
        assertEquals(0, EmptyBoardCheck.changedPixels(a, a))
    }
}
