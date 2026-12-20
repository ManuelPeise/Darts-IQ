package de.dartsiq.dartvision

import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.view.MotionEvent
import android.view.WindowManager
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import de.dartsiq.dartvision.audio.ScoreCaller
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.SettingsStore
import de.dartsiq.dartvision.config.AppConfig
import de.dartsiq.dartvision.connection.BoardConnection
import de.dartsiq.dartvision.connection.HttpBackendApi
import de.dartsiq.dartvision.connection.PrefsPairingStore
import de.dartsiq.dartvision.connection.QrScanner
import de.dartsiq.dartvision.detection.ThrowController
import de.dartsiq.dartvision.diagnostics.AppLog
import de.dartsiq.dartvision.diagnostics.DiagnosticsExport
import de.dartsiq.dartvision.diagnostics.PerfMonitor
import de.dartsiq.dartvision.flow.AppCoordinator
import de.dartsiq.dartvision.flow.AppState
import de.dartsiq.dartvision.flow.sensorStatusOf
import de.dartsiq.dartvision.ui.CameraPermissionGate
import de.dartsiq.dartvision.ui.CameraScreen
import de.dartsiq.dartvision.ui.DartVisionTheme
import de.dartsiq.dartvision.ui.PairingState
import de.dartsiq.dartvision.ui.ScoreboardState
import de.dartsiq.dartvision.ui.ScreenDimmer
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext

class MainActivity : ComponentActivity() {

    private lateinit var controller: CameraController
    private lateinit var calibration: CalibrationController
    private lateinit var throws: ThrowController
    private lateinit var coordinator: AppCoordinator
    private lateinit var caller: ScoreCaller
    private lateinit var connection: BoardConnection
    private val pairing = MutableStateFlow<PairingState>(PairingState.Off)
    private lateinit var dimmer: ScreenDimmer
    private val config = AppConfig.forBuild(BuildConfig.BUILD_TYPE, BuildConfig.VERSION_NAME)

    /** null, wenn dieser Build nicht misst. */
    private var perf: PerfMonitor? = null
    private val uiScope: CoroutineScope = MainScope()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        AppLog.install(applicationContext)
        AppLog.i("App-Start: Version ${config.versionName}, Build ${config.buildName}, ${Build.MODEL}, Android ${Build.VERSION.RELEASE}")
        if (config.measurePerformance) perf = PerfMonitor(applicationContext)
        perf?.startMark("activity_erzeugt")
        // Die App ist immer dunkel: Ohne Vorgabe richten sich die Systemleisten nach dem hellen Design des Handys
        enableEdgeToEdge(SystemBarStyle.dark(Color.TRANSPARENT), SystemBarStyle.dark(Color.TRANSPARENT))
        // Display bleibt während der Nutzung an (Stativbetrieb)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)

        if (!org.opencv.android.OpenCVLoader.initLocal()) {
            AppLog.e("OpenCV konnte nicht geladen werden")
        }

        perf?.startMark("opencv_geladen")

        controller = CameraController(applicationContext, SettingsStore(applicationContext), config)
        calibration = CalibrationController(applicationContext, controller, config) { timing, result ->
            AppLog.i("Kalibrierung: $result (${timing.totalMs.toInt()} ms)")
            perf?.calibration(timing, result)
        }
        throws = ThrowController(applicationContext, controller, calibration)
        coordinator = AppCoordinator(controller, calibration, autoStart = config.autoStartGame)
        caller = ScoreCaller(applicationContext)
        // Normales Ziehen dauert nur Sekunden und braucht keinen Hinweis am Board
        val waitsForEmpty = MutableStateFlow(false)
        uiScope.launch {
            controller.state.map { it.isPulling }.distinctUntilChanged().collectLatest { pulling ->
                waitsForEmpty.value = false
                if (pulling) {
                    delay(WAITS_FOR_EMPTY_MS)
                    waitsForEmpty.value = true
                }
            }
        }
        connection = BoardConnection(
            api = HttpBackendApi(),
            store = PrefsPairingStore(applicationContext),
            scope = uiScope,
            status = combine(coordinator.state, calibration.status, controller.state, waitsForEmpty) { app, calibrated, camera, waits ->
                val valid = calibrated is CalibrationStatus.Valid || calibrated is CalibrationStatus.Uncertain
                sensorStatusOf(app, valid, camera.problem, waits)
            }.stateIn(uiScope, SharingStarted.Eagerly, sensorStatusOf(AppState.Initializing, false, null)),
            deviceName = Build.MODEL,
            allowHttp = config.allowHttp,
            // Korrekturen sind nur als Trainingsdaten in einer gespeicherten Sitzung von Nutzen
            onCorrection = if (config.storeSessions) throws::applyCorrection else null,
            onAnnouncements = { items, isNewGame -> caller.announce(items, isNewGame) },
            onEmptyBoard = throws::newRound,
            log = AppLog::i,
        )
        uiScope.launch { throws.boardEvents.collect { connection.send(it) } }
        uiScope.launch {
            connection.info.map { it.isPaired }.distinctUntilChanged().collect { if (!it) caller.stop() }
        }
        AppLog.i("Modell: ${throws.state.value.modelName ?: "fehlt"}")
        dimmer = ScreenDimmer(window, config.display, uiScope)
        uiScope.launch {
            coordinator.state.collect {
                AppLog.i("Zustand: $it")
                dimmer.setPlaying(it is AppState.Playing)
            }
        }
        uiScope.launch {
            throws.finishedRounds.collect { round ->
                val board = ScoreboardState.fromRound(round)
                // Mit gekoppeltem Board kommen die Ansagen aus dem Backend
                if (board.roundDarts.isNotEmpty() && !connection.info.value.isPaired) caller.call(board.roundTotal)
            }
        }
        perf?.startMark("modell_geladen")
        perf?.let { startPerfMonitor(it) }

        setContent {
            DartVisionTheme {
                CameraPermissionGate {
                    CameraScreen(
                        controller = controller,
                        calibration = calibration,
                        throws = throws,
                        coordinator = coordinator,
                        developerTools = config.developerTools,
                        versionLabel = config.versionLabel,
                        connection = connection,
                        pairing = pairing,
                        onPair = ::startPairing,
                        onCancelPairing = ::endPairing,
                        onShareDiagnostics = ::shareDiagnostics,
                        lifecycleOwner = this@MainActivity,
                    )
                }
            }
        }
    }

    /** QR-Code mit der laufenden Kamera suchen. Die Kalibrierung ruht so lange: Sie würde den Fokus auf die Scheibe sperren. */
    private fun startPairing() {
        if (pairing.value !is PairingState.Off) return
        pairing.value = PairingState.Scanning()
        calibration.onEnterBackground()
        controller.setLocked(false)
        val scanner = QrScanner()
        controller.onLuma = { luma, width, height, rowStride ->
            if (pairing.value is PairingState.Scanning) scanner.scan(luma, width, height, rowStride)?.let(::onQrCode)
        }
    }

    /** Aus dem Analyse-Thread; jeder Code wird nur einmal versucht, sonst liefe dieselbe Meldung in Schleife. */
    private fun onQrCode(text: String) {
        val before = pairing.value as? PairingState.Scanning ?: return
        if (text == lastQrCode || !pairing.compareAndSet(before, PairingState.Connecting)) return
        lastQrCode = text
        uiScope.launch {
            val problem = connection.connect(text)
            if (pairing.value !is PairingState.Connecting) return@launch // inzwischen abgebrochen
            if (problem == null) {
                Toast.makeText(this@MainActivity, "Gekoppelt. Jetzt das Handy ins Stativ setzen.", Toast.LENGTH_LONG).show()
                endPairing()
            } else {
                pairing.value = PairingState.Scanning(problem)
            }
        }
    }

    @Volatile
    private var lastQrCode: String? = null

    private fun endPairing() {
        if (pairing.value is PairingState.Off) return
        controller.onLuma = null
        lastQrCode = null
        pairing.value = PairingState.Off
        calibration.onReturn()
    }

    /** Protokoll und Geräteangaben als ZIP ablegen und das Teilen-Menü öffnen. */
    private fun shareDiagnostics() {
        val info = listOf(
            "App: DartMetrics-Vision ${config.versionName} (${config.buildName})",
            "Modell: ${throws.state.value.modelName ?: "fehlt"}",
            "Zustand: ${coordinator.state.value}",
            "Störung Kamera: ${controller.state.value.problem ?: "keine"}",
            "Störung Erkennung: ${throws.state.value.problem ?: "keine"}",
            "Board: ${connection.info.value.state.text}",
        )
        uiScope.launch {
            val uri = withContext(Dispatchers.IO) { AppLog.guard("Diagnose-Export") { DiagnosticsExport.create(applicationContext, info) } }
            val shared = uri != null && AppLog.guard("Teilen der Diagnose") { startActivity(DiagnosticsExport.shareIntent(uri)) } != null
            if (!shared) {
                val text = if (uri == null) "Diagnose konnte nicht gespeichert werden" else "Diagnose liegt unter Download/DartMetrics-Vision"
                Toast.makeText(this@MainActivity, text, Toast.LENGTH_LONG).show()
            }
        }
    }

    /** Leistungsmessung: laufende Werte und die Meilensteine bis zur ersten gültigen Kalibrierung. */
    private fun startPerfMonitor(perf: PerfMonitor) {
        perf.start(
            window,
            object : PerfMonitor.Session {
                override val analysedFrames: Int get() = controller.analysedFrames
                override val images: Int get() = controller.state.value.savedCount
                override fun write(name: String, text: String) = controller.writeSessionText(name, "text/csv", text)
            },
            throws.state.value.modelName,
            config.buildName,
        )
        uiScope.launch {
            controller.state.first { it.isReady }
            perf.startMark("kamera_bereit")
        }
        uiScope.launch {
            controller.frame.first { it.brightness > 0f }
            perf.startMark("erster_kamera_frame")
        }
        uiScope.launch {
            calibration.status.first { it is CalibrationStatus.Valid }
            perf.startMark("erste_kalibrierung_gueltig")
        }
    }

    override fun onStart() {
        super.onStart()
        perf?.setForeground(true)
        controller.setForeground(true)
        connection.setForeground(true)
        calibration.onReturn()
    }

    /** Nur echtes Antippen zählt; onUserInteraction käme auch bei einer Mausbewegung in der Spiegelung. */
    override fun dispatchTouchEvent(event: MotionEvent): Boolean {
        if (event.actionMasked == MotionEvent.ACTION_DOWN && ::dimmer.isInitialized) dimmer.onTouch()
        return super.dispatchTouchEvent(event)
    }

    override fun onStop() {
        caller.stop()
        endPairing()
        connection.setForeground(false)
        calibration.onEnterBackground()
        controller.setForeground(false)
        perf?.setForeground(false)
        super.onStop()
    }

    override fun onDestroy() {
        uiScope.cancel()
        perf?.stop(window)
        caller.release()
        coordinator.release()
        throws.release()
        calibration.release()
        controller.release()
        super.onDestroy()
    }

    private companion object {
        /** Länger als die App selbst braucht, um ein hängendes Ziehen aufzulösen (4 s Ruhe und ein Foto). */
        const val WAITS_FOR_EMPTY_MS = 7_000L
    }
}
