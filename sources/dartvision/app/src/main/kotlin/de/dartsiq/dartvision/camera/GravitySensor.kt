package de.dartsiq.dartvision.camera

import android.content.Context
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.sin

/**
 * Liest die Schwerkraftrichtung des Geräts. Daraus wird berechnet, in welche Richtung im
 * Rohbild der Kamera „oben“ liegt – dort liegt bei einer korrekt aufgehängten Scheibe die 20.
 * Unabhängig davon, wie das Handy auf dem Stativ steht (EXIF-Drehung ist dafür nicht verlässlich).
 */
class GravitySensor(context: Context) : SensorEventListener {
    private val manager = context.getSystemService(Context.SENSOR_SERVICE) as SensorManager
    private val sensor: Sensor? =
        manager.getDefaultSensor(Sensor.TYPE_GRAVITY) ?: manager.getDefaultSensor(Sensor.TYPE_ACCELEROMETER)

    @Volatile
    var gravity: FloatArray? = null
        private set

    fun start() {
        sensor?.let { manager.registerListener(this, it, SensorManager.SENSOR_DELAY_UI) }
    }

    fun stop() {
        manager.unregisterListener(this)
    }

    override fun onSensorChanged(event: SensorEvent) {
        gravity = event.values.copyOf(3)
    }

    override fun onAccuracyChanged(sensor: Sensor?, accuracy: Int) = Unit

    companion object {
        /**
         * Richtung „oben“ im Rohbild (x rechts, y unten), normiert; null, wenn das Gerät fast
         * waagerecht liegt. [sensorRotationDegrees] = Drehung des Sensors gegenüber der
         * natürlichen Geräteausrichtung (CameraInfo.sensorRotationDegrees, Rückkamera meist 90).
         */
        fun upInImage(gravity: FloatArray, sensorRotationDegrees: Int): Pair<Double, Double>? {
            // Gerätekoordinaten: x rechts, y oben; der Sensor misst die Gegenkraft (zeigt nach oben)
            val dx = gravity[0].toDouble()
            val dy = -gravity[1].toDouble() // in Bildkonvention (y nach unten)
            val len = hypot(dx, dy)
            if (len < 2.0) return null
            // Vom aufrechten Gerätebild ins Rohbild: um -sensorRotation drehen
            val phi = Math.toRadians(-sensorRotationDegrees.toDouble())
            val x = dx * cos(phi) - dy * sin(phi)
            val y = dx * sin(phi) + dy * cos(phi)
            return Pair(x / len, y / len)
        }
    }
}
