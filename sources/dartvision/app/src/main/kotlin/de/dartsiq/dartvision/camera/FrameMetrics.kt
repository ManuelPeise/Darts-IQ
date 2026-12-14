package de.dartsiq.dartvision.camera

import kotlin.math.abs

/**
 * Einfache Bildkennzahlen aus der Y-Ebene (Helligkeit) eines Analyse-Frames:
 * mittlere Helligkeit und Bewegung als mittlere absolute Differenz zum vorherigen Frame
 * auf einem groben Raster. Werte jeweils 0..255.
 *
 * Arbeitet ohne Allokationen pro Frame (Puffer werden wiederverwendet). Nicht threadsicher –
 * nur aus dem Analyse-Thread aufrufen.
 */
class FrameMetrics(
    private val gridWidth: Int = 64,
    private val gridHeight: Int = 48,
) {
    data class Result(val brightness: Float, val motion: Float)

    private val current = FloatArray(gridWidth * gridHeight)
    private val previous = FloatArray(gridWidth * gridHeight)
    private var hasPrevious = false

    fun update(luma: ByteArray, width: Int, height: Int, rowStride: Int): Result {
        require(width >= gridWidth && height >= gridHeight) { "Bild kleiner als Raster" }
        require(rowStride >= width && luma.size >= rowStride * (height - 1) + width) { "Puffer zu klein" }

        var total = 0f
        for (gy in 0 until gridHeight) {
            val y0 = gy * height / gridHeight
            val y1 = (gy + 1) * height / gridHeight
            for (gx in 0 until gridWidth) {
                val x0 = gx * width / gridWidth
                val x1 = (gx + 1) * width / gridWidth
                var sum = 0L
                var count = 0
                var y = y0
                while (y < y1) {
                    val row = y * rowStride
                    var x = x0
                    while (x < x1) {
                        sum += luma[row + x].toInt() and 0xFF
                        count++
                        x += 2
                    }
                    y += 2
                }
                val value = sum.toFloat() / count
                current[gy * gridWidth + gx] = value
                total += value
            }
        }

        var motion = 0f
        if (hasPrevious) {
            var diff = 0f
            for (i in current.indices) diff += abs(current[i] - previous[i])
            motion = diff / current.size
        }
        current.copyInto(previous)
        hasPrevious = true

        return Result(brightness = total / current.size, motion = motion)
    }

    fun reset() {
        hasPrevious = false
    }
}
