package de.dartsiq.dartvision

import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.SettingsStore
import de.dartsiq.dartvision.detection.ThrowController
import de.dartsiq.dartvision.diagnostics.PerfMonitor
import de.dartsiq.dartvision.ui.CameraPermissionGate
import de.dartsiq.dartvision.ui.CameraScreen
import de.dartsiq.dartvision.ui.DartVisionTheme
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {

    private lateinit var controller: CameraController
    private lateinit var calibration: CalibrationController
    private lateinit var throws: ThrowController
    private lateinit var perf: PerfMonitor
    private val perfScope: CoroutineScope = MainScope()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        perf = PerfMonitor(applicationContext)
        perf.startMark("activity_erzeugt")
        enableEdgeToEdge()
        // Display bleibt während der Nutzung an (Stativbetrieb)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        if (!org.opencv.android.OpenCVLoader.initLocal()) {
            android.util.Log.e("DartVision", "OpenCV konnte nicht geladen werden")
        }

        perf.startMark("opencv_geladen")

        controller = CameraController(applicationContext, SettingsStore(applicationContext))
        calibration = CalibrationController(applicationContext, controller, perf::calibration)
        throws = ThrowController(applicationContext, controller, calibration)
        perf.startMark("modell_geladen")
        startPerfMonitor()

        setContent {
            DartVisionTheme {
                CameraPermissionGate {
                    CameraScreen(
                        controller = controller,
                        calibration = calibration,
                        throws = throws,
                        lifecycleOwner = this@MainActivity,
                    )
                }
            }
        }
    }

    /** Leistungsmessung: laufende Werte und die Meilensteine bis zur ersten gültigen Kalibrierung. */
    private fun startPerfMonitor() {
        perf.start(
            window,
            object : PerfMonitor.Session {
                override val analysedFrames: Int get() = controller.analysedFrames
                override val images: Int get() = controller.state.value.savedCount
                override fun write(name: String, text: String) = controller.writeSessionText(name, "text/csv", text)
            },
            throws.state.value.modelName,
        )
        perfScope.launch {
            controller.state.first { it.isReady }
            perf.startMark("kamera_bereit")
        }
        perfScope.launch {
            controller.state.first { it.brightness > 0f }
            perf.startMark("erster_kamera_frame")
        }
        perfScope.launch {
            calibration.status.first { it is CalibrationStatus.Valid }
            perf.startMark("erste_kalibrierung_gueltig")
        }
    }

    override fun onStart() {
        super.onStart()
        perf.setForeground(true)
        calibration.onReturn()
    }

    override fun onStop() {
        calibration.onEnterBackground()
        perf.setForeground(false)
        super.onStop()
    }

    override fun onDestroy() {
        perfScope.cancel()
        perf.stop(window)
        throws.release()
        calibration.release()
        controller.release()
        super.onDestroy()
    }
}
