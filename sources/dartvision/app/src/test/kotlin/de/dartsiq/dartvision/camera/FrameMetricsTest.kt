package de.dartsiq.dartvision.camera

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class FrameMetricsTest {

    private val width = 640
    private val height = 480

    private fun frame(value: Int, rowStride: Int = width) =
        ByteArray(rowStride * height) { value.toByte() }

    @Test
    fun firstFrameHasNoMotion() {
        val result = FrameMetrics().update(frame(100), width, height, width)
        assertEquals(0f, result.motion, 0f)
        assertEquals(100f, result.brightness, 0.001f)
    }

    @Test
    fun identicalFramesHaveNoMotion() {
        val metrics = FrameMetrics()
        metrics.update(frame(80), width, height, width)
        val result = metrics.update(frame(80), width, height, width)
        assertEquals(0f, result.motion, 0f)
    }

    @Test
    fun uniformChangeIsMeasuredAsMotion() {
        val metrics = FrameMetrics()
        metrics.update(frame(50), width, height, width)
        val result = metrics.update(frame(60), width, height, width)
        assertEquals(10f, result.motion, 0.001f)
    }

    @Test
    fun localChangeGivesSmallButPositiveMotion() {
        val metrics = FrameMetrics()
        metrics.update(frame(50), width, height, width)
        val changed = frame(50).also { data ->
            for (y in 0 until 40) for (x in 0 until 40) data[y * width + x] = 250.toByte()
        }
        val result = metrics.update(changed, width, height, width)
        assertTrue(result.motion > 0f)
        assertTrue(result.motion < 10f)
    }

    @Test
    fun rowPaddingIsIgnored() {
        val stride = width + 64
        val data = frame(100, stride).also { d ->
            for (y in 0 until height) for (x in width until stride) d[y * stride + x] = 255.toByte()
        }
        val result = FrameMetrics().update(data, width, height, stride)
        assertEquals(100f, result.brightness, 0.001f)
    }

    @Test
    fun valuesAbove127AreReadUnsigned() {
        val result = FrameMetrics().update(frame(200), width, height, width)
        assertEquals(200f, result.brightness, 0.001f)
    }

    @Test
    fun resetStartsWithoutMotion() {
        val metrics = FrameMetrics()
        metrics.update(frame(10), width, height, width)
        metrics.reset()
        val result = metrics.update(frame(200), width, height, width)
        assertEquals(0f, result.motion, 0f)
    }
}
