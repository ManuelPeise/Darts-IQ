package de.dartsiq.dartvision.vision.detection

import kotlin.math.abs
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

/**
 * Prüft, ob zwischen zwei Fotos wirklich etwas Neues auf der Scheibe ist. Wandert das Bild nur um ein Pixel (Stativ
 * setzt sich, optische Stabilisierung), hielt die Erkennung verschobene Kanten für einen Dart, meist „Miss“ am Rand.
 * Hier wird zuerst die Verschiebung ausgeglichen; übrig bleibt nur, was neu ist.
 *
 * 20.12.2026 an 946 Würfen aus 24 Sitzungen geprüft (halbe Auflösung, Ausgleich in ganzen Pixeln für die 342 unsicheren):
 * 7 Fotos ohne neuen Dart höchstens 131 Pixel, unauffälligster echter Dart 627.
 */
object BoardChange {
    /** Kleinste zusammenhängende Veränderung (Pixel in halber Auflösung), die ein Dart sein kann. */
    const val MIN_DART_PIXELS = 300

    /** Dasselbe für eine Scheibe, die mit [pxPerMm] im Bild ist. */
    fun minDartPixels(pxPerMm: Double): Int = BoardScale.factor(pxPerMm).let { (MIN_DART_PIXELS * it * it).roundToInt() }

    /** Graustufen, um die ein Pixel außerhalb des Bereichs seiner Nachbarn im alten Foto liegen muss. */
    private const val THRESHOLD = 20

    /** Größte ausgeglichene Verschiebung (halbe Auflösung); dazu kommt ±1 durch den Nachbarschaftsvergleich. */
    private const val MAX_SHIFT = 4

    /** Für die Suche der Verschiebung genügt jedes vierte Pixel; Neues darf sie nicht bestimmen. */
    private const val STEP = 4
    private const val CLIP = 40

    /** Größte zusammenhängende Veränderung nach dem Ausgleich der Verschiebung. */
    fun largest(before: RgbFrame, after: RgbFrame): Int {
        require(before.width == after.width && before.height == after.height) { "Ausschnitte verschieden" }
        val w = before.width / 2
        val h = before.height / 2
        val a = blur(half(before, w, h), w, h)
        val b = blur(half(after, w, h), w, h)
        val (dx, dy) = shift(a, b, w, h)

        val changed = BooleanArray(w * h)
        for (y in MAX_SHIFT until h - MAX_SHIFT) for (x in MAX_SHIFT until w - MAX_SHIFT) {
            val v = b[(y + dy) * w + x + dx]
            // Fast immer passt schon der Pixel an derselben Stelle
            if (abs(v - a[y * w + x]) <= THRESHOLD) continue
            var lo = 255
            var hi = 0
            for (ny in y - 1..y + 1) for (nx in x - 1..x + 1) {
                val r = a[ny * w + nx]
                lo = min(lo, r)
                hi = max(hi, r)
            }
            changed[y * w + x] = v - hi > THRESHOLD || lo - v > THRESHOLD
        }
        return largestArea(changed, w)
    }

    private fun half(f: RgbFrame, w: Int, h: Int): IntArray {
        val g = f.gray().data
        return IntArray(w * h) {
            val i = it / w * 2 * f.width + it % w * 2
            ((g[i].toInt() and 0xFF) + (g[i + 1].toInt() and 0xFF) +
                (g[i + f.width].toInt() and 0xFF) + (g[i + f.width + 1].toInt() and 0xFF) + 2) / 4
        }
    }

    /** Glättung 1-4-6-4-1 in beiden Richtungen; der Rand wird ohnehin nicht ausgewertet. */
    private fun blur(v: IntArray, w: Int, h: Int): IntArray {
        val rows = v.copyOf()
        for (y in 0 until h) for (x in 2 until w - 2) {
            val i = y * w + x
            rows[i] = v[i - 2] + 4 * v[i - 1] + 6 * v[i] + 4 * v[i + 1] + v[i + 2]
        }
        for (y in 0 until h) for (x in intArrayOf(0, 1, w - 2, w - 1)) rows[y * w + x] = 16 * v[y * w + x]
        val out = IntArray(w * h) { (rows[it] + 8) / 16 }
        for (y in 2 until h - 2) for (x in 0 until w) {
            val i = y * w + x
            out[i] = (rows[i - 2 * w] + 4 * rows[i - w] + 6 * rows[i] + 4 * rows[i + w] + rows[i + 2 * w] + 128) / 256
        }
        return out
    }

    private fun shift(a: IntArray, b: IntArray, w: Int, h: Int): Pair<Int, Int> {
        var best = Long.MAX_VALUE
        var result = 0 to 0
        for (dy in -MAX_SHIFT..MAX_SHIFT) for (dx in -MAX_SHIFT..MAX_SHIFT) {
            var sum = 0L
            for (y in MAX_SHIFT until h - MAX_SHIFT step STEP) {
                val ra = y * w
                val rb = (y + dy) * w + dx
                for (x in MAX_SHIFT until w - MAX_SHIFT step STEP) sum += min(abs(a[ra + x] - b[rb + x]), CLIP)
            }
            if (sum < best) {
                best = sum
                result = dx to dy
            }
        }
        return result
    }

    /** Größe der größten Fläche (8er-Nachbarschaft). Der Rand von [changed] ist immer false. */
    private fun largestArea(changed: BooleanArray, w: Int): Int {
        val stack = IntArray(changed.size)
        var largest = 0
        for (start in changed.indices) {
            if (!changed[start]) continue
            changed[start] = false
            stack[0] = start
            var top = 1
            var area = 0
            while (top > 0) {
                val i = stack[--top]
                area++
                for (dy in -1..1) for (dx in -1..1) {
                    val n = i + dy * w + dx
                    if (changed[n]) {
                        changed[n] = false
                        stack[top++] = n
                    }
                }
            }
            largest = max(largest, area)
        }
        return largest
    }
}
