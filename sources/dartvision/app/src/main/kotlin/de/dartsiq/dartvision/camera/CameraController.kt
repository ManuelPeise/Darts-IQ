package de.dartsiq.dartvision.camera

import android.content.Context
import android.hardware.camera2.CameraCaptureSession
import android.hardware.camera2.CaptureRequest
import android.hardware.camera2.CaptureResult
import android.hardware.camera2.TotalCaptureResult
import android.os.Build
import android.util.Size
import android.view.Surface
import androidx.annotation.OptIn
import androidx.camera.camera2.interop.Camera2CameraControl
import androidx.camera.camera2.interop.Camera2Interop
import androidx.camera.camera2.interop.CaptureRequestOptions
import androidx.camera.camera2.interop.ExperimentalCamera2Interop
import androidx.camera.core.Camera
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageCapture
import androidx.camera.core.ImageCaptureException
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.core.resolutionselector.ResolutionSelector
import androidx.camera.core.resolutionselector.ResolutionStrategy
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import de.dartsiq.dartvision.config.AppConfig
import de.dartsiq.dartvision.diagnostics.AppLog
import de.dartsiq.dartvision.diagnostics.Problem
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import org.json.JSONObject
import java.io.IOException
import java.time.Instant
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import kotlin.coroutines.cancellation.CancellationException
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException

/**
 * Kapselt CameraX: Vorschau, Analyse-Stream (Helligkeit/Bewegung) und Aufnahme in voller Auflösung.
 *
 * Belichtung, Weißabgleich und Fokus lassen sich über Camera2-Interop sperren, damit sich das Bild
 * zwischen Referenz- und Folgeaufnahmen nicht durch die Automatik verändert.
 */
@OptIn(ExperimentalCamera2Interop::class)
class CameraController(
    private val context: Context,
    private val settings: SettingsStore,
    private val config: AppConfig,
) {
    private val store = CaptureStore(context, config.storeSessions)
    private val gravitySensor = GravitySensor(context)
    private var sensorRotationDegrees = 90
    private val metrics = FrameMetrics()
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val analysisExecutor: ExecutorService = Executors.newSingleThreadExecutor()
    private val captureExecutor: ExecutorService = Executors.newSingleThreadExecutor()
    private val captureMutex = Mutex()

    private val _state = MutableStateFlow(
        CameraState(zoomRatio = settings.zoomRatio, sessionName = store.sessionName),
    )
    val state: StateFlow<CameraState> = _state.asStateFlow()

    private val _frame = MutableStateFlow(FrameInfo())

    /** Messwerte je Vorschau-Frame; nur dort sammeln, wo sie laufend gebraucht werden. */
    val frame: StateFlow<FrameInfo> = _frame.asStateFlow()

    private val foreground = MutableStateFlow(true)

    /** App sichtbar oder nicht. Im Hintergrund ruhen Lagesensor, Auto-Foto, Überwachung und Kalibrierablauf. */
    fun setForeground(on: Boolean) {
        foreground.value = on
        if (on) gravitySensor.start() else gravitySensor.stop()
    }

    /** Kehrt sofort zurück, solange die App sichtbar ist, sonst nach der Rückkehr. */
    suspend fun awaitForeground() {
        foreground.first { it }
    }

    private val _shots = MutableSharedFlow<CapturedShot>(extraBufferCapacity = 8)

    /** Auto-Fotos und Kalibrierfotos (JPEG im Speicher) für die Wurferkennung. */
    val shots: SharedFlow<CapturedShot> = _shots

    /** Fotos und Protokolle dieser Sitzung werden gespeichert. */
    val storesSession: Boolean get() = store.enabled

    /** Fotos früherer Sitzungen auf diesem Handy. */
    suspend fun olderPhotos(): StoredPhotos = withContext(Dispatchers.IO) {
        AppLog.guard("Zählen der gespeicherten Fotos") { store.olderPhotos() } ?: StoredPhotos(0, 0)
    }

    /** Löscht die Fotos früherer Sitzungen; die Protokolle bleiben. */
    suspend fun deleteOlderPhotos() {
        val deleted = withContext(Dispatchers.IO) { AppLog.guard("Löschen alter Fotos") { store.deleteOlderPhotos() } }
        AppLog.i("${deleted ?: 0} Fotos früherer Sitzungen gelöscht")
        clear(Problem.STORAGE_LOW)
    }

    /** Schreibt bzw. ersetzt eine Textdatei im Ordner der Sitzung (z. B. throws.csv). */
    fun writeSessionText(name: String, mimeType: String, text: String) = store.replaceText(name, mimeType, text)

    private var camera: Camera? = null
    private var imageCapture: ImageCapture? = null
    private var lumaBuffer = ByteArray(0)

    /** Bekommt jedes Vorschaubild (Graustufen, Breite, Höhe, Zeilenlänge) im Analyse-Thread, z. B. zum Lesen eines QR-Codes. */
    @Volatile
    var onLuma: ((ByteArray, Int, Int, Int) -> Unit)? = null
    @Volatile
    private var frameCounter = 0

    /** Analysierte Vorschau-Frames seit dem Start (nur für die Leistungsmessung). */
    val analysedFrames: Int get() = frameCounter

    @Volatile
    private var thumbnail: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null

    /** Letzte Vorschau des Analyse-Streams (für die Bewegungsprüfung der Kalibrierung). */
    fun latestThumbnail() = thumbnail

    private val beeper = Beeper()

    /** Vorschau der zuletzt als leer erkannten Scheibe (anfangs von der Kalibrierung). */
    @Volatile
    private var emptyReference: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null

    /** [confirmed]: in dieser Sitzung als leer bestätigt (nicht nur aus einer gespeicherten Kalibrierung). */
    fun setEmptyReference(reference: de.dartsiq.dartvision.vision.monitor.LumaThumbnail?, confirmed: Boolean = false) {
        // War das letzte Foto die leere Scheibe, gilt auch dafür der neue Stand
        if (lastCaptured === emptyReference) lastCaptured = reference
        emptyReference = reference
        if (confirmed && reference != null) sessionHasEmpty = true
        if (awaitingFreshBoard && reference != null) {
            lastCaptured = reference
            awaitingFreshBoard = false
            if (_state.value.isAutoCaptureOn) beeper.double() // bereit
        }
        if (reference != null) setPulling(false)
    }

    /** Zwei Töne: Die App ist bereit für den ersten Dart. */
    fun signalReady() = beeper.double()

    /** „Darts werden gezogen“ setzen bzw. beenden. */
    fun setPulling(pulling: Boolean) {
        if (!pulling) beforePull = null
        if (_state.value.isPulling != pulling) _state.update { it.copy(isPulling = pulling) }
    }

    /** Vergleichsbild, bevor die Hand kam: Sieht es wieder so aus, wurde nichts gezogen. */
    @Volatile
    private var beforePull: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null

    /** Letztes Auto-Foto, während dessen Aufnahme sich das Bild noch verändert hat (z. B. schlug gerade ein Dart ein). */
    @Volatile
    private var unsettledShot: String? = null

    /** Das Auto-Foto [name] entstand, während sich das Bild noch veränderte. */
    fun wasUnsettled(name: String): Boolean = unsettledShot == name

    /** Das fertige Foto zeigt die leere Scheibe, obwohl die Vorschau [preview] das nicht erkannt hat. */
    fun acceptEmpty(preview: de.dartsiq.dartvision.vision.monitor.LumaThumbnail?) {
        if (preview == null || awaitingFreshBoard) return
        lastCaptured = preview
        setEmptyReference(preview, confirmed = true)
        beeper.double()
    }

    /** Vorschau zum letzten Auto-Foto; Änderungen dagegen lösen das nächste aus. */
    @Volatile
    private var lastCaptured: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null

    /** Leerbild ist veraltet: keine Auto-Fotos, bis eine neue Kalibrierung die leere Scheibe liefert. */
    @Volatile
    private var awaitingFreshBoard = false

    /**
     * Nach einer Unterbrechung (App im Hintergrund) gelten Belichtung und Leerbild nicht mehr. Auto-Fotos ruhen,
     * bis die nächste gelungene Kalibrierung über [setEmptyReference] ein neues Leerbild setzt.
     */
    fun expectFreshBoard() {
        awaitingFreshBoard = true
        emptyRequested = false
        emptyReference = null
        sessionHasEmpty = false
        lastCaptured = null
        setPulling(false)
    }

    /** Der Spieler hat gemeldet, dass die Scheibe leer ist; das nächste ruhige Bild wird das Leerbild. */
    @Volatile
    var emptyRequested = false
        private set

    /**
     * Fotografiert die leere Scheibe, sobald das Bild ruhig ist (das Antippen bewegt die Kamera kurz).
     * Schlägt das Foto fehl, versucht es das Auto-Foto weiter.
     */
    fun requestEmptyBoard() {
        if (awaitingFreshBoard) return // Kalibrierung liefert das Leerbild ohnehin neu
        emptyRequested = true
        if (_state.value.isAutoCaptureOn) return
        scope.launch {
            delay(config.timing.autoCaptureStillMs)
            thumbnail?.let { captureEmptyBoard(it) }
            emptyRequested = false
        }
    }

    private suspend fun captureEmptyBoard(current: de.dartsiq.dartvision.vision.monitor.LumaThumbnail): Boolean {
        val extra = mapOf<String, Any>("boardEmpty" to true, "emptyRequested" to true)
        if (!captureOne(MODE_AUTO, extra, stillAtNs = System.nanoTime(), trigger = current)) return false
        // Während der Aufnahme unterbrochen: Das Bild ist schon wieder veraltet
        if (awaitingFreshBoard) return false
        lastCaptured = current
        emptyReference = current
        sessionHasEmpty = true
        emptyRequested = false
        setPulling(false)
        beeper.double()
        return true
    }

    /** In dieser Sitzung wurde schon eine leere Scheibe fotografiert (Auto-Foto oder Kalibrierung). */
    @Volatile
    private var sessionHasEmpty = false

    /**
     * Zeigt die Vorschau [current] die leere Scheibe? Vergleich mit dem letzten Leerbild (verschiebungstolerant).
     * Ohne Leerbild in dieser Sitzung gilt die Scheibe als leer (Start: Kalibrierung mit leerer Scheibe).
     */
    fun looksEmpty(current: de.dartsiq.dartvision.vision.monitor.LumaThumbnail?): Boolean {
        val ref = emptyReference
        if (!sessionHasEmpty || ref == null || current == null) return true
        return de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(ref, current) <=
            de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.MAX_CHANGED_PIXELS
    }

    @Volatile
    private var lastResult: TotalCaptureResult? = null

    @Volatile
    private var seriesActive = false

    private val captureCallback = object : CameraCaptureSession.CaptureCallback() {
        override fun onCaptureCompleted(
            session: CameraCaptureSession,
            request: CaptureRequest,
            result: TotalCaptureResult,
        ) {
            lastResult = result
        }
    }

    /** Stellt die Verbindung wieder her (nach einem Ausfall), sobald [bind] einmal aufgerufen wurde. */
    private var connectAgain: (() -> Unit)? = null

    /** Laut CameraX belegt eine andere App die Kamera. */
    @Volatile
    private var usedByOtherApp = false

    private fun reconnect() {
        connectAgain?.invoke()
    }

    fun bind(owner: LifecycleOwner, previewView: PreviewView) {
        connectAgain = { connect(owner, previewView) }
        reconnect()
        startWatch { owner.lifecycle.currentState.isAtLeast(Lifecycle.State.STARTED) }
    }

    private fun onCameraState(state: androidx.camera.core.CameraState) {
        val code = state.error?.code
        usedByOtherApp = code == androidx.camera.core.CameraState.ERROR_CAMERA_IN_USE ||
            code == androidx.camera.core.CameraState.ERROR_MAX_CAMERAS_IN_USE
        if (code == null) AppLog.i("Kamera: ${state.type}")
        else AppLog.w("Kamera: ${state.type}, CameraX-Fehler $code", state.error?.cause)
    }

    private fun connect(owner: LifecycleOwner, previewView: PreviewView) {
        val future = ProcessCameraProvider.getInstance(context)
        future.addListener({
            try {
                val provider = future.get()

                val previewBuilder = Preview.Builder()
                Camera2Interop.Extender(previewBuilder)
                    .setSessionCaptureCallback(captureCallback)
                    .setCaptureRequestOption(
                        CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE,
                        CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE_OFF,
                    )
                val preview = previewBuilder.build()
                preview.setSurfaceProvider(previewView.surfaceProvider)

                val highest = ResolutionSelector.Builder()
                    .setResolutionStrategy(ResolutionStrategy.HIGHEST_AVAILABLE_STRATEGY)
                    .build()
                val capture = ImageCapture.Builder()
                    .setCaptureMode(
                        if (config.capture.skipConvergenceWait) ImageCapture.CAPTURE_MODE_MINIMIZE_LATENCY
                        else ImageCapture.CAPTURE_MODE_MAXIMIZE_QUALITY,
                    )
                    .setJpegQuality(100)
                    .setResolutionSelector(highest)
                    .setTargetRotation(Surface.ROTATION_0)
                    .build()

                val small = ResolutionSelector.Builder()
                    .setResolutionStrategy(
                        ResolutionStrategy(
                            Size(640, 480),
                            ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER,
                        ),
                    )
                    .build()
                val analysis = ImageAnalysis.Builder()
                    .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                    .setResolutionSelector(small)
                    .build()
                analysis.setAnalyzer(analysisExecutor, ::analyze)

                provider.unbindAll()
                val cam = provider.bindToLifecycle(
                    owner,
                    CameraSelector.DEFAULT_BACK_CAMERA,
                    preview,
                    capture,
                    analysis,
                )
                camera = cam
                imageCapture = capture
                sensorRotationDegrees = cam.cameraInfo.sensorRotationDegrees
                cam.cameraInfo.cameraState.removeObservers(owner)
                cam.cameraInfo.cameraState.observe(owner) { onCameraState(it) }

                val zoom = cam.cameraInfo.zoomState.value
                // Nur Hauptkamera: nicht unter 1× (Ultraweitwinkel), höchstens leichter Zoom
                val min = maxOf(zoom?.minZoomRatio ?: 1f, MIN_ZOOM)
                val max = minOf(zoom?.maxZoomRatio ?: 1f, MAX_ZOOM).coerceAtLeast(min)
                // Gespeicherter Zoom (z. B. 1,5× aus einer früheren Version) wird auf die Grenzen zurückgesetzt
                val target = settings.zoomRatio.coerceIn(min, max)
                settings.zoomRatio = target
                cam.cameraControl.setZoomRatio(target)
                _state.update {
                    it.copy(
                        isReady = true,
                        zoomRatio = target,
                        minZoomRatio = min,
                        maxZoomRatio = max,
                        isLocked = false,
                    )
                }
            } catch (e: Exception) {
                // Ohne Frames meldet die Überwachung den Ausfall und versucht es erneut
                AppLog.e("Kamera konnte nicht gestartet werden", e)
                _state.update { it.copy(error = "Kamera konnte nicht gestartet werden: ${e.message}") }
            }
        }, context.mainExecutor)
    }

    private fun analyze(image: ImageProxy) {
        try {
            val plane = image.planes[0]
            val buffer = plane.buffer
            val size = buffer.remaining()
            if (lumaBuffer.size != size) lumaBuffer = ByteArray(size)
            buffer.get(lumaBuffer)
            onLuma?.invoke(lumaBuffer, image.width, image.height, plane.rowStride)
            val result = metrics.update(lumaBuffer, image.width, image.height, plane.rowStride)
            if (frameCounter++ % THUMBNAIL_EVERY_FRAMES == 0 &&
                image.width >= de.dartsiq.dartvision.vision.monitor.LumaThumbnail.WIDTH &&
                image.height >= de.dartsiq.dartvision.vision.monitor.LumaThumbnail.HEIGHT
            ) {
                thumbnail = de.dartsiq.dartvision.vision.monitor.LumaThumbnail.fromLuma(
                    lumaBuffer, image.width, image.height, plane.rowStride,
                )
            }
            val capture = lastResult
            _frame.update {
                it.copy(
                    brightness = result.brightness,
                    motion = result.motion,
                    motionAverage = if (it.motionAverage == 0f) result.motion
                    else it.motionAverage + (result.motion - it.motionAverage) * MOTION_AVERAGE_WEIGHT,
                    exposureTimeNs = capture?.get(CaptureResult.SENSOR_EXPOSURE_TIME),
                    iso = capture?.get(CaptureResult.SENSOR_SENSITIVITY),
                    focusDistanceDiopter = capture?.get(CaptureResult.LENS_FOCUS_DISTANCE),
                )
            }
        } finally {
            image.close()
        }
    }

    fun setZoom(ratio: Float) {
        val cam = camera ?: return
        val value = ratio.coerceIn(_state.value.minZoomRatio, _state.value.maxZoomRatio)
        cam.cameraControl.setZoomRatio(value)
        settings.zoomRatio = value
        _state.update { it.copy(zoomRatio = value) }
    }

    /** Sperrt Belichtung, Weißabgleich und Fokus auf die aktuellen Werte (bzw. hebt die Sperre auf). */
    fun setLocked(locked: Boolean) {
        val cam = camera ?: return
        if (locked) {
            applyLock(exposure = true)
        } else {
            Camera2CameraControl.from(cam.cameraControl).clearCaptureRequestOptions()
            exposure++
        }
        _state.update { it.copy(isLocked = locked) }
    }

    /** Sperrt den Fokus, mit [exposure] auch Belichtung und Weißabgleich. */
    private fun applyLock(exposure: Boolean) {
        val cam = camera ?: return
        val builder = CaptureRequestOptions.Builder()
            .setCaptureRequestOption(CaptureRequest.CONTROL_AE_LOCK, exposure)
            .setCaptureRequestOption(CaptureRequest.CONTROL_AWB_LOCK, exposure)
            .setCaptureRequestOption(
                CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE,
                CaptureRequest.CONTROL_VIDEO_STABILIZATION_MODE_OFF,
            )
        val focus = lastResult?.get(CaptureResult.LENS_FOCUS_DISTANCE)
        if (focus != null) {
            builder.setCaptureRequestOption(CaptureRequest.CONTROL_AF_MODE, CaptureRequest.CONTROL_AF_MODE_OFF)
            builder.setCaptureRequestOption(CaptureRequest.LENS_FOCUS_DISTANCE, focus)
        }
        Camera2CameraControl.from(cam.cameraControl).setCaptureRequestOptions(builder.build())
    }

    private val exposureWatch = ExposureWatch()

    /** Nummer der aktuellen Belichtung. */
    @Volatile
    private var exposure = 0

    /**
     * Passt Belichtung und Weißabgleich an geändertes Licht an. Fokus und Kalibrierung bleiben, es dauert etwa eine Sekunde.
     * Nur auf leerer Scheibe, weil sich danach alle Fotos von den bisherigen unterscheiden.
     */
    private suspend fun renewExposure() {
        AppLog.i("Licht hat sich geändert (Helligkeit %.0f), Belichtung wird angepasst".format(java.util.Locale.ROOT, _frame.value.brightness))
        try {
            applyLock(exposure = false)
            withTimeoutOrNull(EXPOSURE_TIMEOUT_MS) {
                delay(EXPOSURE_MIN_MS) // bis die Automatik den neuen Auftrag übernommen hat
                while (lastResult?.get(CaptureResult.CONTROL_AE_STATE) !in AE_DONE) delay(50)
            }
        } finally {
            exposure++
            // Wurde inzwischen neu kalibriert, gehört die Sperre der Kalibrierung
            if (_state.value.isLocked) applyLock(exposure = true)
        }
        delay(EXPOSURE_LOCK_MS)
        exposureWatch.reset()
    }

    fun captureSingle() {
        scope.launch { captureOne(MODE_SINGLE) }
    }

    /** Startet bzw. stoppt die Serienaufnahme (z. B. für Bildfolgen beim Ziehen der Darts). */
    fun toggleSeries(intervalMs: Long = SERIES_INTERVAL_MS) {
        if (seriesActive) {
            seriesActive = false
            return
        }
        seriesActive = true
        scope.launch {
            _state.update { it.copy(isSeriesRunning = true) }
            while (seriesActive) {
                val start = System.currentTimeMillis()
                if (!captureOne(MODE_SERIES)) break
                val wait = intervalMs - (System.currentTimeMillis() - start)
                if (wait > 0) delay(wait)
            }
            seriesActive = false
            _state.update { it.copy(isSeriesRunning = false) }
        }
    }

    /** Foto für die Kalibrierung: wird gespeichert und als JPEG-Bytes mit der Richtung „oben“ zurückgegeben. */
    data class CalibrationShot(
        val jpeg: ByteArray,
        val upInImage: Pair<Double, Double>?,
        val name: String,
        /** Scheibe beim Kalibrierfoto leer (nur dann taugt es als Leerbild). */
        val boardEmpty: Boolean,
    )

    suspend fun captureForCalibration(): CalibrationShot? = captureMutex.withLock {
        val capture = imageCapture ?: return@withLock null
        val index = _state.value.savedCount + 1
        val name = "calib_%04d".format(index)
        val before = snapshot()
        _state.update { it.copy(isCapturing = true) }
        try {
            val bytes = photo(capture)
            val up = gravitySensor.gravity?.let { GravitySensor.upInImage(it, sensorRotationDegrees) }
            if (storesSession) saveShot(name, bytes, metadata(name, index, MODE_CALIBRATION, before, snapshot()))
            _state.update { it.copy(isCapturing = false, savedCount = index, lastSaved = "${store.sessionName}/$name.jpg") }
            val empty = looksEmpty(thumbnail)
            if (empty) sessionHasEmpty = true
            _shots.tryEmit(CapturedShot(name, bytes, boardEmpty = empty, isCalibration = true, exposure = exposure))
            CalibrationShot(bytes, up, name, empty)
        } catch (e: CancellationException) {
            _state.update { it.copy(isCapturing = false) }
            throw e
        } catch (e: Exception) {
            captureFailed(name, e)
            null
        }
    }

    private var autoJob: kotlinx.coroutines.Job? = null

    /**
     * Auto-Foto: ein Foto, sobald sich das Bild gegenüber dem letzten Foto dauerhaft verändert hat
     * (neuer Dart, Darts gezogen) und die Ruhezeit aus der Konfiguration lang stabil ist. Vergleich verschiebungstolerant auf der
     * Vorschau des Analyse-Streams – reagiert auch auf einen einzelnen Dart, der im Bildmittel kaum Bewegung erzeugt.
     */
    fun setAutoCapture(on: Boolean) {
        _state.update { it.copy(isAutoCaptureOn = on) }
        autoJob?.cancel()
        autoJob = null
        emptyRequested = false
        if (!on) return
        autoJob = scope.launch {
            lastCaptured = emptyReference ?: thumbnail
            var requestSeen = false
            var previous: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null
            var stableMs = 0L
            var handPreviews = 0
            var resolveAfterMs = PULL_RESOLVE_MS
            var exposureRenewed = false
            // Letztes Paar aus Vergleichsbild und Vorschau ohne Veränderung: nicht noch einmal rechnen
            var unchangedReference: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null
            var unchangedPreview: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null
            while (true) {
                delay(AUTO_TICK_MS)
                awaitForeground()
                val s = _state.value
                val current = thumbnail ?: continue
                exposureWatch.update(_frame.value.brightness, s.isLocked, AUTO_TICK_MS)
                if (!s.isReady || s.isSeriesRunning || s.isCapturing) continue
                if (awaitingFreshBoard) {
                    exposureRenewed = false
                    previous = null
                    stableMs = 0
                    handPreviews = 0
                    continue
                }
                if (emptyRequested != requestSeen) {
                    // Ruhe ab dem Antippen neu messen
                    requestSeen = emptyRequested
                    previous = null
                    stableMs = 0
                }
                if (lastCaptured == null) {
                    lastCaptured = current
                    continue
                }
                if (current === previous) {
                    // Noch keine neue Vorschau – Stabilität fortschreiben
                    if (stableMs > 0) stableMs += AUTO_TICK_MS
                } else {
                    val prev = previous
                    previous = current
                    val moving = prev == null || withContext(Dispatchers.Default) {
                        de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(prev, current)
                    } > AUTO_STABLE_MAX_CHANGED
                    stableMs = if (moving || !_frame.value.isStill) 0L else stableMs + AUTO_TICK_MS
                    if (moving) resolveAfterMs = PULL_RESOLVE_MS
                    // Hand an der Scheibe: viel größere Veränderung als durch einen Dart, in zwei Vorschauen nacheinander
                    val before = lastCaptured
                    val hand = moving && prev != null && before != null && !s.isPulling && withContext(Dispatchers.Default) {
                        de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(before, current)
                    } > de.dartsiq.dartvision.vision.monitor.PhotoCheck.HAND_MIN_CHANGED
                    handPreviews = if (hand) handPreviews + 1 else 0
                    if (handPreviews >= 2) {
                        beforePull = before
                        setPulling(true)
                        handPreviews = 0
                    }
                }
                if (stableMs < config.timing.autoCaptureStillMs) continue
                if (emptyRequested) {
                    captureEmptyBoard(current)
                    stableMs = 0
                    continue
                }

                if (exposureRenewed) {
                    // Leerbild mit der neuen Belichtung; steckt schon ein Dart, erkennt das die Auswertung
                    val extra = mapOf<String, Any>("boardEmpty" to false, "exposureRenewed" to true)
                    if (captureOne(MODE_AUTO, extra, stillAtNs = System.nanoTime(), trigger = current)) {
                        lastCaptured = current
                        exposureRenewed = false
                    }
                    stableMs = 0
                    continue
                }

                if (_state.value.isPulling && stableMs >= resolveAfterMs) {
                    // Niemand mehr an der Scheibe, aber nicht als leer erkannt: Das Foto entscheidet, sonst zählte kein Dart mehr
                    val extra = mapOf<String, Any>("boardEmpty" to false, "duringPull" to true, "resolvePull" to true)
                    if (captureOne(MODE_AUTO, extra, stillAtNs = System.nanoTime(), trigger = current)) lastCaptured = current
                    resolveAfterMs = PULL_RESOLVE_AGAIN_MS
                    stableMs = 0
                    continue
                }

                val reference = lastCaptured ?: continue
                if (reference === unchangedReference && current === unchangedPreview) continue
                val changedSinceLast = withContext(Dispatchers.Default) {
                    de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(reference, current)
                }
                // Früh auslösen (dunkle Darts auf dunklen Feldern verändern wenig); ob es ein Wurf ist, entscheidet das Foto
                if (changedSinceLast <= de.dartsiq.dartvision.vision.monitor.PhotoCheck.UNCHANGED_MAX) {
                    // Hand an der leeren Scheibe oder nur im Bild, ohne zu ziehen: Es geht normal weiter
                    if (reference === emptyReference || reference === beforePull) setPulling(false)
                    if (reference === emptyReference && exposureWatch.isStale) {
                        renewExposure()
                        exposureRenewed = true
                        previous = null
                        stableMs = 0
                        continue
                    }
                    unchangedReference = reference
                    unchangedPreview = current
                    continue
                }

                // Leere Scheibe? Vergleich mit dem letzten Leerbild (verschiebungstolerant)
                val emptyRef = emptyReference
                val changedVsEmpty = emptyRef?.let {
                    withContext(Dispatchers.Default) { de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(it, current) }
                }
                // War die Scheibe schon leer, ist jede Veränderung ein möglicher Dart – nie wieder „leer“
                val empty = changedVsEmpty != null && reference !== emptyRef &&
                    changedVsEmpty <= de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.MAX_CHANGED_PIXELS
                val extra = buildMap<String, Any> {
                    put("boardEmpty", empty)
                    put("changedPixelsVsLastCapture", changedSinceLast)
                    if (changedVsEmpty != null) put("changedPixelsVsEmpty", changedVsEmpty)
                    if (_state.value.isPulling) put("duringPull", true)
                }
                val pulling = _state.value.isPulling
                if (captureOne(MODE_AUTO, extra, stillAtNs = System.nanoTime(), trigger = current)) {
                    lastCaptured = current
                    val shot = "img_%04d.jpg".format(_state.value.savedCount)
                    val stillFor = stableMs
                    scope.launch { recordStability(shot, current, stillFor) }
                    if (empty) {
                        beeper.double()
                        emptyReference = current
                        sessionHasEmpty = true
                        setPulling(false)
                    } else if (!pulling) {
                        beeper.single()
                    }
                }
                stableMs = 0
            }
        }
    }

    /** Nachkontrolle je Auto-Foto: Zeilen für stability.csv. */
    private val stabilityRows = ArrayList<String>()

    /**
     * Prüft nach der Aufnahme, ob sich die Vorschau gegenüber dem Zeitpunkt der Auslösung noch verändert hat
     * (Dart schlug gerade ein, Hand im Bild). Solche Fotos merkt sich [wasUnsettled]; dazu eine Zeile in stability.csv.
     */
    private suspend fun recordStability(
        shot: String,
        atTrigger: de.dartsiq.dartvision.vision.monitor.LumaThumbnail,
        stableMs: Long,
    ) {
        val start = thumbnail
        var waited = 0L
        while (thumbnail === start && waited < 2000) {
            delay(20)
            waited += 20
        }
        val next = thumbnail ?: return
        if (next === start) return
        val changed = withContext(Dispatchers.Default) {
            de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck.changedPixels(atTrigger, next)
        }
        if (changed > AUTO_STABLE_MAX_CHANGED) unsettledShot = shot
        if (!storesSession) return
        val text = synchronized(stabilityRows) {
            stabilityRows += listOf(shot, config.timing.autoCaptureStillMs, THUMBNAIL_EVERY_FRAMES, stableMs, changed,
                if (changed <= AUTO_STABLE_MAX_CHANGED) "ruhig" else "VERAENDERT").joinToString(";")
            "# Nachkontrolle Auto-Foto: Vorschau bei Auslösung gegen die erste Vorschau nach der Aufnahme " +
                "(changed_px > $AUTO_STABLE_MAX_CHANGED = Bild hat sich noch bewegt)\r\n" +
                "# image;still_ms;thumbnail_every_frames;stable_ms;changed_px;bewertung\r\n" +
                stabilityRows.joinToString("") { it + "\r\n" }
        }
        withContext(Dispatchers.IO) {
            try {
                store.replaceText("stability.csv", "text/csv", text)
            } catch (e: Exception) {
                AppLog.e("stability.csv konnte nicht geschrieben werden", e)
            }
        }
    }

    private val watch = CameraWatch()
    private var watchJob: kotlinx.coroutines.Job? = null

    /** Überwacht, ob die Kamera Bilder liefert, und verbindet sie bei einem Ausfall neu. */
    private fun startWatch(isForeground: () -> Boolean) {
        if (watchJob != null) return
        watchJob = scope.launch {
            while (true) {
                delay(WATCH_TICK_MS)
                val visible = isForeground()
                val reconnect = watch.update(System.nanoTime() / 1_000_000, frameCounter, _frame.value.brightness, visible)
                if (!visible) awaitForeground()
                updateCameraProblem(
                    when (watch.failure) {
                        CameraWatch.Failure.NO_FRAMES -> if (usedByOtherApp) Problem.CAMERA_IN_USE else Problem.CAMERA_LOST
                        CameraWatch.Failure.DARK -> Problem.CAMERA_DARK
                        null -> null
                    },
                )
                if (reconnect) {
                    AppLog.w("Kamera wird neu verbunden")
                    reconnect()
                }
            }
        }
    }

    private fun updateCameraProblem(problem: Problem?) {
        val old = _state.value.problem
        if (problem == old || (problem == null && old?.blocksCamera != true)) return
        if (problem != null) AppLog.w("Kamera gestört: $problem") else AppLog.i("Kamera liefert wieder Bilder")
        _state.update { it.copy(problem = problem) }
    }

    /** Meldet eine Störung; ein Kameraausfall geht vor. */
    private fun raise(problem: Problem) = _state.update { if (it.problem?.blocksCamera == true) it else it.copy(problem = problem) }

    private fun clear(problem: Problem) = _state.update { if (it.problem == problem) it.copy(problem = null) else it }

    private fun captureFailed(name: String, e: Exception) {
        if (awaitingFreshBoard) {
            // App ging in den Hintergrund oder es wird neu kalibriert: Das Foto wird nicht mehr gebraucht
            AppLog.w("Aufnahme $name abgebrochen: ${e.message}")
            _state.update { it.copy(isCapturing = false) }
            return
        }
        AppLog.e("Aufnahme $name fehlgeschlagen", e)
        raise(Problem.CAPTURE_FAILED)
        _state.update { it.copy(isCapturing = false, error = "Aufnahme fehlgeschlagen: ${e.message}") }
    }

    /** Foto mit Zeitgrenze: Antwortet die Kamera nicht, darf das die Aufnahme nicht für immer blockieren. */
    private suspend fun photo(capture: ImageCapture): ByteArray {
        val bytes = withTimeoutOrNull(CAPTURE_TIMEOUT_MS) { takeJpeg(capture) } ?: throw IOException("Kamera antwortet nicht")
        clear(Problem.CAPTURE_FAILED)
        return bytes
    }

    fun clearError() {
        _state.update { it.copy(error = null) }
    }

    private suspend fun captureOne(
        mode: String,
        extra: Map<String, Any> = emptyMap(),
        /** Zeitpunkt, zu dem die Ruhe erkannt wurde (Start der Zeitmessung, nur Auto-Foto). */
        stillAtNs: Long? = null,
        /** Vorschau bei der Auslösung (nur Auto-Foto). */
        trigger: de.dartsiq.dartvision.vision.monitor.LumaThumbnail? = null,
    ): Boolean = captureMutex.withLock {
        val capture = imageCapture ?: return@withLock false
        val index = _state.value.savedCount + 1
        val name = "img_%04d".format(index)
        val before = snapshot()
        _state.update { it.copy(isCapturing = true) }
        try {
            val bytes = photo(capture)
            val jpegAt = System.nanoTime()
            if (storesSession) {
                val meta = metadata(name, index, mode, before, snapshot()).apply { extra.forEach { (k, v) -> put(k, v) } }
                // Nebenher speichern: Die Auswertung braucht nur das Bild im Speicher
                scope.launch { saveShot(name, bytes, meta) }
            }
            _state.update {
                it.copy(isCapturing = false, savedCount = index, lastSaved = "${store.sessionName}/$name.jpg")
            }
            if (mode == MODE_AUTO) {
                val timing = de.dartsiq.dartvision.detection.ThrowTiming("$name.jpg").apply {
                    stillAtNs?.let { mark(de.dartsiq.dartvision.detection.ThrowTiming.T_STILL, it) }
                    mark(de.dartsiq.dartvision.detection.ThrowTiming.T_JPEG, jpegAt)
                    mark(de.dartsiq.dartvision.detection.ThrowTiming.T_SAVED)
                    framesAnalysed = frameCounter.toLong()
                    mark(de.dartsiq.dartvision.detection.ThrowTiming.T_EMITTED)
                }
                _shots.tryEmit(
                    CapturedShot(
                        name, bytes, boardEmpty = extra["boardEmpty"] as? Boolean, isCalibration = false, timing = timing,
                        preview = trigger,
                        upInImage = gravitySensor.gravity?.let { GravitySensor.upInImage(it, sensorRotationDegrees) },
                        duringPull = extra["duringPull"] == true,
                        resolvePull = extra["resolvePull"] == true,
                        exposure = exposure,
                        exposureRenewed = extra["exposureRenewed"] == true,
                        emptyRequested = extra["emptyRequested"] == true,
                    ),
                )
            }
            true
        } catch (e: CancellationException) {
            // Auto-Foto während der Aufnahme beendet (z. B. Pause): kein Fehler
            _state.update { it.copy(isCapturing = false) }
            throw e
        } catch (e: Exception) {
            captureFailed(name, e)
            false
        }
    }

    private suspend fun saveShot(name: String, jpeg: ByteArray, meta: JSONObject) = withContext(Dispatchers.IO) {
        try {
            if (store.freeBytes < MIN_FREE_BYTES) {
                // Ein voller Speicher stört das ganze Handy; gezählt wird auch ohne gespeicherte Fotos
                if (_state.value.problem != Problem.STORAGE_LOW) AppLog.w("Speicher fast voll, Fotos werden nicht mehr gespeichert")
                raise(Problem.STORAGE_LOW)
                return@withContext
            }
            store.saveImage("$name.jpg", jpeg)
            store.writeText("$name.json", "application/json", meta.toString(2))
            clear(Problem.STORAGE_FAILED)
            clear(Problem.STORAGE_LOW)
        } catch (e: Exception) {
            AppLog.e("$name konnte nicht gespeichert werden", e)
            raise(Problem.STORAGE_FAILED)
            _state.update { it.copy(error = "Foto konnte nicht gespeichert werden: ${e.message}") }
        }
    }

    /** Foto in voller Auflösung als JPEG im Speicher (mit EXIF). */
    private suspend fun takeJpeg(capture: ImageCapture): ByteArray = suspendCancellableCoroutine { cont ->
        capture.takePicture(
            captureExecutor,
            object : ImageCapture.OnImageCapturedCallback() {
                override fun onCaptureSuccess(image: ImageProxy) {
                    try {
                        val buffer = image.planes[0].buffer
                        val data = ByteArray(buffer.remaining())
                        buffer.get(data)
                        cont.resume(data)
                    } catch (e: Exception) {
                        cont.resumeWithException(e)
                    } catch (e: OutOfMemoryError) {
                        cont.resumeWithException(IOException("Zu wenig Speicher für das Foto", e))
                    } finally {
                        image.close()
                    }
                }

                override fun onError(exception: ImageCaptureException) {
                    cont.resumeWithException(exception)
                }
            },
        )
    }

    private data class Snapshot(
        val exposureTimeNs: Long?,
        val iso: Int?,
        val focusDistanceDiopter: Float?,
        val aeState: Int?,
        val afState: Int?,
        val awbState: Int?,
    )

    private fun snapshot(): Snapshot {
        val r = lastResult
        return Snapshot(
            exposureTimeNs = r?.get(CaptureResult.SENSOR_EXPOSURE_TIME),
            iso = r?.get(CaptureResult.SENSOR_SENSITIVITY),
            focusDistanceDiopter = r?.get(CaptureResult.LENS_FOCUS_DISTANCE),
            aeState = r?.get(CaptureResult.CONTROL_AE_STATE),
            afState = r?.get(CaptureResult.CONTROL_AF_STATE),
            awbState = r?.get(CaptureResult.CONTROL_AWB_STATE),
        )
    }

    private fun Snapshot.toJson() = JSONObject().apply {
        put("exposureTimeNs", exposureTimeNs ?: JSONObject.NULL)
        put("iso", iso ?: JSONObject.NULL)
        put("focusDistanceDiopter", focusDistanceDiopter?.toDouble() ?: JSONObject.NULL)
        put("aeState", aeState ?: JSONObject.NULL)
        put("afState", afState ?: JSONObject.NULL)
        put("awbState", awbState ?: JSONObject.NULL)
    }

    private fun metadata(name: String, index: Int, mode: String, before: Snapshot, after: Snapshot): JSONObject {
        val s = _state.value
        return JSONObject().apply {
            put("file", "$name.jpg")
            put("session", store.sessionName)
            put("index", index)
            put("mode", mode)
            put("timestampUtc", Instant.now().toString())
            put("device", "${Build.MANUFACTURER} ${Build.MODEL}")
            put("zoomRatio", s.zoomRatio.toDouble())
            put("locked", s.isLocked)
            put("brightness", _frame.value.brightness.toDouble())
            put("motion", _frame.value.motion.toDouble())
            // Werte aus dem Vorschau-Stream unmittelbar vor bzw. nach der Aufnahme (nicht aus dem Foto selbst)
            put("streamBefore", before.toJson())
            put("streamAfter", after.toJson())
            val g = gravitySensor.gravity
            if (g != null) {
                put("gravity", org.json.JSONArray(listOf(g[0].toDouble(), g[1].toDouble(), g[2].toDouble())))
                GravitySensor.upInImage(g, sensorRotationDegrees)?.let { (x, y) ->
                    // Richtung „oben“ (Lage der 20) im Rohbild, x rechts, y unten
                    put("upInImage", org.json.JSONArray(listOf(x, y)))
                }
            }
            put("sensorRotationDegrees", sensorRotationDegrees)
            put("captureMode", if (config.capture.skipConvergenceWait) "minimize_latency" else "maximize_quality")
            put("note", "Orientierung im EXIF-Tag ist fest (Hochformat) und nicht verlässlich; Lage über upInImage.")
        }
    }

    fun release() {
        connectAgain = null
        autoJob?.cancel()
        beeper.release()
        seriesActive = false
        gravitySensor.stop()
        scope.cancel()
        analysisExecutor.shutdown()
        captureExecutor.shutdown()
    }

    private companion object {
        const val MODE_SINGLE = "single"
        const val MODE_SERIES = "series"
        const val MODE_CALIBRATION = "calibration"
        const val MODE_AUTO = "auto"
        const val AUTO_TICK_MS = 100L

        /** So lange muss das Bild beim Ziehen ruhig sein, bis ein Foto über das Ende entscheidet; danach seltener. */
        const val PULL_RESOLVE_MS = 4_000L
        const val PULL_RESOLVE_AGAIN_MS = 15_000L

        /** Neue Belichtung: Mindestzeit, Obergrenze und Zeit, bis die Sperre wirkt. */
        const val EXPOSURE_MIN_MS = 400L
        const val EXPOSURE_TIMEOUT_MS = 2_000L
        const val EXPOSURE_LOCK_MS = 300L

        /** Automatik eingeschwungen; bei wenig Licht meldet sie stattdessen „Blitz nötig“. */
        val AE_DONE = setOf(CaptureResult.CONTROL_AE_STATE_CONVERGED, CaptureResult.CONTROL_AE_STATE_FLASH_REQUIRED)

        /** Darunter werden keine Fotos mehr gespeichert (ein Foto hat rund 9 MB). */
        const val MIN_FREE_BYTES = 3L * 1024 * 1024 * 1024
        const val WATCH_TICK_MS = 500L

        /** Ein Foto dauert 0,5 bis 1,7 s. */
        const val CAPTURE_TIMEOUT_MS = 10_000L

        /** Gewicht eines Frames im gleitenden Mittel der Bewegung (bei 30 Bildern/s rund 1 s). */
        const val MOTION_AVERAGE_WEIGHT = 0.03f


        /** Zwei aufeinanderfolgende Vorschauen gelten als stabil, wenn höchstens so viele Pixel abweichen. */
        const val AUTO_STABLE_MAX_CHANGED = 5
        const val THUMBNAIL_EVERY_FRAMES = 5
        const val SERIES_INTERVAL_MS = 700L

        /** Zoom-Grenzen: 1× Hauptkamera; mehr als leichter Zoom ist reiner Bildausschnitt bzw. Linsenwechsel. */
        const val MIN_ZOOM = 1.0f
        /**
         * Kein Zoom (17.12.): zwischen 1× und 2× ist der Zoom nur ein digitaler Ausschnitt ohne zusätzliche Details,
         * und das Spitzen-Modell kennt nur ungezoomte Bilder. Eine kleinere Scheibe im Bild ist erlaubt.
         */
        const val MAX_ZOOM = 1.0f
    }
}
