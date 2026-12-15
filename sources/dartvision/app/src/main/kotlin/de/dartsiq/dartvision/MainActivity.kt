package de.dartsiq.dartvision

import android.os.Bundle
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.SettingsStore
import de.dartsiq.dartvision.detection.ThrowController
import de.dartsiq.dartvision.ui.CameraPermissionGate
import de.dartsiq.dartvision.ui.CameraScreen
import de.dartsiq.dartvision.ui.DartVisionTheme

class MainActivity : ComponentActivity() {

    private lateinit var controller: CameraController
    private lateinit var calibration: CalibrationController
    private lateinit var throws: ThrowController

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        // Display bleibt während der Nutzung an (Stativbetrieb)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        if (!org.opencv.android.OpenCVLoader.initLocal()) {
            android.util.Log.e("DartVision", "OpenCV konnte nicht geladen werden")
        }

        controller = CameraController(applicationContext, SettingsStore(applicationContext))
        calibration = CalibrationController(applicationContext, controller)
        throws = ThrowController(applicationContext, controller, calibration)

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

    override fun onDestroy() {
        throws.release()
        calibration.release()
        controller.release()
        super.onDestroy()
    }
}
