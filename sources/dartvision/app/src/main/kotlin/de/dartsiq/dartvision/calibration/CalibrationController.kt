package de.dartsiq.dartvision.calibration

import de.dartsiq.dartvision.diagnostics.AppLog
import de.dartsiq.dartvision.vision.calibration.AutoZoom
import android.content.Context
import android.graphics.Bitmap
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.CapturedShot
import de.dartsiq.dartvision.config.AppConfig
import de.dartsiq.dartvision.diagnostics.CalibrationTiming
import de.dartsiq.dartvision.geometry.Point2
import de.dartsiq.dartvision.vision.calibration.BoardCalibration
import de.dartsiq.dartvision.vision.calibration.BoardVisibility
import de.dartsiq.dartvision.vision.calibration.CalibrationException
import de.dartsiq.dartvision.vision.calibration.VisibilityReport
import de.dartsiq.dartvision.vision.monitor.ImageShiftEstimator
import de.dartsiq.dartvision.vision.monitor.LumaThumbnail
import de.dartsiq.dartvision.vision.monitor.SettleDetector
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.time.Instant
import java.util.Locale
import kotlin.math.abs

/** Ablauf einer von Hand gestarteten Kalibrierung (Dialog). */
sealed interface CalibrationUiState {
    data object Idle : CalibrationUiState
    data class Running(val step: String) : CalibrationUiState
    data class Done(
        val calibration: BoardCalibration,
        val visibility: VisibilityReport,
        val preview: Bitmap,
        val durationMs: Long,
        val shotName: String,
        val saved: Boolean,
    ) : CalibrationUiState
    data class Failed(val message: String) : CalibrationUiState
}

/** Zustand der automatischen Kalibrierung für die Statuszeile. */
sealed interface CalibrationStatus {
    data object None : CalibrationStatus
    /** Wartet auf ruhiges Bild bzw. Sperre, bevor kalibriert oder geprüft wird. */
    /** [forPlayer]: Aufforderung an den Spieler (z. B. Scheibe leeren), nicht nur ein Zwischenstand. */
    data class Waiting(val message: String, val forPlayer: Boolean = false) : CalibrationStatus
    data class Calibrating(val message: String) : CalibrationStatus
    /** [warnings]: Hinweise zur Sicht auf die Scheibe (Abstand, Bildausschnitt, Winkel, Verdeckung). */
    data class Valid(val stored: StoredCalibration, val shiftPx: Double, val warnings: List<String> = emptyList()) : CalibrationStatus
    /** Kalibrierung vorhanden, aber aktuell nicht prüfbar (z. B. Bild verdeckt). */
    data class Uncertain(val stored: StoredCalibration, val message: String) : CalibrationStatus
    /** [playerMessage]: Grund ohne technische Angaben. */
    data class Failed(val message: String, val playerMessage: String) : CalibrationStatus
}

/**
 * Automatische Sperre und Kalibrierung:
 * - ohne gültige Kalibrierung: Automatik laufen lassen, bei wirklich ruhigem Bild ([SettleDetector]) sperren und kalibrieren
 * - mit Kalibrierung: sperren, laufend auf Kamerabewegung prüfen; bei bestätigter Bewegung oder
 *   Zoomänderung entsperren, auf Ruhe warten und neu kalibrieren
 * Bewegung im Bild (Würfe, Ziehen) löst keine Kalibrierung aus – nur ein Versatz des ganzen Bildes.
 */
class CalibrationController(
    context: Context,
    private val camera: CameraController,
    private val config: AppConfig,
    /** Leistungsmessung: Dauer und Ergebnis jedes Kalibrierlaufs. */
    private val onMeasured: (CalibrationTiming, String) -> Unit = { _, _ -> },
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val runner = CalibrationRunner()
    private val store = CalibrationStore(context, config.storeSessions)
    private val calibrationMutex = Mutex()

    private val _state = MutableStateFlow<CalibrationUiState>(CalibrationUiState.Idle)
    val state: StateFlow<CalibrationUiState> = _state.asStateFlow()

    private val _status = MutableStateFlow<CalibrationStatus>(CalibrationStatus.None)
    val status: StateFlow<CalibrationStatus> = _status.asStateFlow()

    private val settle = SettleDetector()
    private var active: StoredCalibration? = null
    private var activeWarnings: List<String> = emptyList()

    private fun setActive(stored: StoredCalibration?, boardEmpty: Boolean = true) {
        active = stored
        // Zeigt das Kalibrierfoto die leere Scheibe, ist es die Referenz für die Leerbild-Erkennung
        if (boardEmpty) camera.setEmptyReference(stored?.reference)
        activeWarnings = (stored?.let { BoardVisibility.assess(it.toBoardCalibration()).warnings } ?: emptyList()) +
            (if (settle.timedOut) listOf("Bild wurde nicht ganz ruhig – Stativ und Licht prüfen") else emptyList())
    }

    /** App im Hintergrund: Kamera steht, der Automatikablauf ruht. */
    private var paused = false

    /** Nach der Rückkehr: Stand des Frame-Zählers, ab dem die Kamera wieder liefert; sonst null. */
    private var resumeAtFrames: Int? = null

    /** Während der Unterbrechung kann sich alles geändert haben (Belichtung, Kamera, Darts). */
    fun onEnterBackground() {
        paused = true
        camera.expectFreshBoard()
    }

    /** Zurück im Vordergrund: neu sperren und kalibrieren, das Kalibrierfoto liefert auch das neue Leerbild. */
    fun onReturn() {
        if (!paused) return
        paused = false
        renew(RESUME_MESSAGE)
    }

    /** Kamera ausgefallen: Sobald sie wieder Bilder liefert, wie nach einer Unterbrechung neu kalibrieren. */
    fun onCameraLost() = renew(CAMERA_MESSAGE)

    /**
     * Auto-Foto ein/aus. Beim Einschalten wird erst neu kalibriert und das Leerbild erneuert: Seit der letzten
     * Kalibrierung kann das Bild gewandert sein, dann wirkte schon die leere Scheibe wie ein Wurf.
     */
    fun setAutoCapture(on: Boolean) {
        if (on) renew(START_MESSAGE)
        camera.setAutoCapture(on)
    }

    /** Neuer Versuch bzw. neue Kalibrierung auf Wunsch des Spielers. */
    fun recalibrate() = renew(RECALIBRATE_MESSAGE)

    private var renewMessage = RESUME_MESSAGE

    private fun renew(message: String) {
        renewMessage = message
        camera.expectFreshBoard()
        resumeAtFrames = camera.analysedFrames + RESUME_FRAMES
        _status.value = CalibrationStatus.Waiting(message, forPlayer = true)
    }

    /**
     * Frischt die Kalibrierung aus einem Auto-Foto der leeren Scheibe auf, wenn das Bild seit der letzten
     * Kalibrierung gewandert ist. Kein eigenes Foto und keine Unterbrechung: Die bisherige gilt, bis die neue fertig ist.
     */
    fun refreshFrom(shot: CapturedShot) {
        val reference = active?.reference ?: return
        val preview = shot.preview ?: return
        val up = shot.upInImage ?: return
        scope.launch {
            if (!refreshAllowed()) return@launch
            val shift = withContext(Dispatchers.Default) { ImageShiftEstimator.estimate(reference, preview) }
            val shiftPx = shift.length * (active?.imageWidth ?: return@launch) / reference.width
            if (shift.correlation < MIN_CORRELATION || shiftPx < REFRESH_SHIFT_PX) return@launch
            calibrationMutex.withLock {
                if (!refreshAllowed()) return@withLock
                val timing = CalibrationTiming()
                val start = System.nanoTime()
                val result = calibrateFrom(
                    shot.jpeg, up, shot.baseName, preview, camera.state.value.zoomRatio, boardEmpty = false, timing, ::refreshAllowed,
                )
                timing.totalMs = msSince(start)
                onMeasured(timing, if (result is Result.Ok && result.saved) "aufgefrischt" else "auffrischen_verworfen")
            }
        }
    }

    private fun refreshAllowed() = !paused && resumeAtFrames == null &&
        (_status.value is CalibrationStatus.Valid || _status.value is CalibrationStatus.Uncertain)

    private enum class Phase { NEED_CALIBRATION, MONITORING, BACKOFF }

    init {
        scope.launch {
            setActive(withContext(Dispatchers.IO) { store.load() })
            autoLoop()
        }
    }

    /** Kalibrierung von Hand (Knopf); zeigt das Ergebnis im Dialog. */
    fun start() {
        if (_state.value is CalibrationUiState.Running) return
        scope.launch {
            if (!camera.state.value.isLocked) {
                camera.setLocked(true)
                delay(LOCK_SETTLE_MS)
            }
            _state.value = CalibrationUiState.Running("Scheibe wird vermessen …")
            _state.value = when (val r = calibrate()) {
                is Result.Ok -> CalibrationUiState.Done(
                    r.outcome.calibration,
                    BoardVisibility.assess(r.outcome.calibration),
                    r.outcome.preview,
                    r.outcome.durationMs,
                    r.shotName,
                    r.saved,
                )
                is Result.Error -> CalibrationUiState.Failed(r.message)
            }
        }
    }

    fun dismiss() {
        if (_state.value !is CalibrationUiState.Running) _state.value = CalibrationUiState.Idle
    }

    private sealed interface Result {
        data class Ok(val outcome: CalibrationOutcome, val shotName: String, val saved: Boolean) : Result
        data class Error(val message: String, val playerMessage: String = PLAYER_FAILED) : Result
    }

    /** Foto aufnehmen, kalibrieren und bei Erfolg speichern. */
    private suspend fun calibrate(): Result = calibrationMutex.withLock {
        val timing = CalibrationTiming()
        val start = System.nanoTime()
        val result = calibrateLocked(timing)
        timing.totalMs = msSince(start)
        onMeasured(
            timing,
            when (result) {
                is Result.Ok -> if (result.saved) "ok" else "ungenau"
                is Result.Error -> result.message
            },
        )
        result
    }

    private fun msSince(startNs: Long) = (System.nanoTime() - startNs) / 1e6

    private suspend fun calibrateLocked(timing: CalibrationTiming): Result {
        val reference = camera.latestThumbnail()
        val zoom = camera.state.value.zoomRatio
        val captureStart = System.nanoTime()
        val shot = camera.captureForCalibration() ?: return Result.Error("Foto konnte nicht aufgenommen werden.")
        timing.captureMs = msSince(captureStart)
        val up = shot.upInImage
            ?: return Result.Error(
                "Lage des Handys unbekannt (liegt es flach?). Handy aufrecht ins Stativ setzen.",
                "Das Handy liegt zu flach. Bitte aufrecht ins Stativ setzen.",
            )
        return calibrateFrom(shot.jpeg, up, shot.name, reference, zoom, shot.boardEmpty, timing) { !paused && resumeAtFrames == null }
    }

    /** Kalibriert auf einem vorhandenen Foto; [stillWanted] wird vor dem Übernehmen geprüft. */
    private suspend fun calibrateFrom(
        jpeg: ByteArray,
        up: Pair<Double, Double>,
        shotName: String,
        reference: LumaThumbnail?,
        zoom: Float,
        /** true: [reference] wird auch Leerbild-Referenz der Kamera. */
        boardEmpty: Boolean,
        timing: CalibrationTiming,
        stillWanted: () -> Boolean = { true },
    ): Result {
        return try {
            val computeStart = System.nanoTime()
            val outcome = withContext(Dispatchers.Default) { runner.run(jpeg, Point2(up.first, up.second)) }
            timing.computeMs = msSince(computeStart)
            val c = outcome.calibration
            if (!c.isAcceptable) {
                return Result.Ok(outcome, shotName, saved = false)
            }
            val stored = StoredCalibration(
                boardFromImage = c.boardFromImage,
                profile = c.profile,
                rings = c.rings,
                wires = c.wires,
                colorAgreement = c.colorAgreement,
                upAlignment = c.upAlignment,
                imageWidth = c.imageWidth,
                imageHeight = c.imageHeight,
                zoomRatio = zoom,
                createdAtUtc = Instant.now().toString(),
                shotName = shotName,
                reference = reference,
            )
            if (!stillWanted()) return Result.Ok(outcome, shotName, saved = false)
            val saveStart = System.nanoTime()
            // Nur für den nächsten Start nötig; ein voller Speicher darf das Spiel nicht verhindern
            withContext(Dispatchers.IO) { AppLog.guard("Kalibrierung speichern") { store.save(stored, outcome.preview) } }
            timing.saveMs = msSince(saveStart)
            if (!stillWanted()) return Result.Ok(outcome, shotName, saved = false)
            setActive(stored, boardEmpty)
            _status.value = CalibrationStatus.Valid(stored, 0.0, activeWarnings)
            Result.Ok(outcome, shotName, saved = true)
        } catch (e: CalibrationException) {
            Result.Error("Kalibrierung fehlgeschlagen: ${e.message}", PLAYER_NOT_FOUND)
        } catch (e: kotlin.coroutines.cancellation.CancellationException) {
            throw e
        } catch (e: Exception) {
            AppLog.e("Kalibrierung fehlgeschlagen", e)
            Result.Error("Kalibrierung fehlgeschlagen: ${e.message}")
        } catch (e: OutOfMemoryError) {
            Result.Error("Zu wenig Speicher für die Kalibrierung.", "Zu wenig Arbeitsspeicher. Bitte andere Apps schließen.")
        } catch (e: LinkageError) {
            AppLog.e("OpenCV fehlt", e)
            Result.Error("OpenCV fehlt: ${e.message}", "Die App ist unvollständig installiert. Bitte neu installieren.")
        }
    }

    private suspend fun autoLoop() {
        // Beim Start immer einmal neu kalibrieren: die gespeicherte Kalibrierung kann von einer anderen Kameraposition
        // stammen, und das Kalibrierfoto liefert das Leerbild der Sitzung (Scheibe beim Start leer lassen)
        var phase = Phase.NEED_CALIBRATION
        var deferredMs = 0L
        var stillMs = 0L
        var sinceCheckMs = 0L
        var movedCount = 0
        var backoffMs = 0L
        var waitMessage = "Warte auf ruhiges Bild für die Kalibrierung …"

        while (scope.isActive) {
            delay(TICK_MS)
            camera.awaitForeground()
            if (paused || camera.state.value.problem?.blocksCamera == true) continue
            val resumeAt = resumeAtFrames
            if (resumeAt != null) {
                // Erst wenn die Kamera wieder Bilder liefert, greift das Entsperren sicher
                if (camera.analysedFrames < resumeAt) continue
                resumeAtFrames = null
                camera.setLocked(false)
                phase = Phase.NEED_CALIBRATION
                stillMs = 0
                movedCount = 0
                deferredMs = 0
                waitMessage = renewMessage
                settle.reset()
                continue
            }
            val cam = camera.state.value
            val frame = camera.frame.value
            if (!cam.isReady || _state.value is CalibrationUiState.Running || cam.isSeriesRunning) continue
            stillMs = if (frame.isStill) stillMs + TICK_MS else 0L

            when (phase) {
                Phase.NEED_CALIBRATION -> {
                    if (cam.isLocked && stillMs == 0L) {
                        // Automatik freigeben, damit sich Belichtung/Fokus an die neue Lage anpassen
                        camera.setLocked(false)
                    }
                    val preview = camera.latestThumbnail()
                    if (!withContext(Dispatchers.Default) { settle.update(frame.motion, preview, TICK_MS) }) {
                        _status.value = CalibrationStatus.Waiting(waitMessage, forPlayer = waitMessage == renewMessage)
                        continue
                    }
                    _status.value = CalibrationStatus.Calibrating("Kalibriere …")
                    if (!cam.isLocked) {
                        camera.setLocked(true)
                        delay(LOCK_SETTLE_MS)
                    }
                    val r = calibrate()
                    // Während der Kalibrierung unterbrochen: Ergebnis gilt nicht mehr
                    if (paused || resumeAtFrames != null) {
                        camera.expectFreshBoard()
                        _status.value = CalibrationStatus.Waiting(renewMessage, forPlayer = true)
                        continue
                    }
                    settle.reset()
                    when (r) {
                        is Result.Ok -> if (r.saved) {
                            failuresInRow = 0
                            waitMessage = "Warte auf ruhiges Bild für die Kalibrierung …"
                            phase = Phase.MONITORING
                            movedCount = 0
                            sinceCheckMs = 0
                            // Automatischer Zoom (nur wirksam, wenn die Kamera mehr als 1× erlaubt; derzeit aus, MAX_ZOOM = 1)
                            val c = r.outcome.calibration
                            val zoomNow = camera.state.value.zoomRatio.toDouble()
                            val zoomTarget = AutoZoom.suggest(
                                c.boardFromImage, c.profile.doubleOuterMm, c.imageWidth, c.imageHeight,
                                zoomNow, camera.state.value.maxZoomRatio.toDouble(), camera.state.value.minZoomRatio.toDouble(),
                            )
                            if (AutoZoom.shouldChange(zoomNow, zoomTarget)) {
                                _status.value = CalibrationStatus.Calibrating(
                                    "Zoom %.2f× → %.2f× – kalibriere neu …".format(Locale.ROOT, zoomNow, zoomTarget),
                                )
                                camera.setZoom(zoomTarget.toFloat())
                                phase = Phase.NEED_CALIBRATION
                            }
                        } else {
                            resetZoomAfterFailure()
                            _status.value = CalibrationStatus.Failed(
                                "Kalibrierung ungenau: ${r.outcome.calibration.rejectionReason} – neuer Versuch in ${config.timing.calibrationRetryMs / 1000} s",
                                PLAYER_INACCURATE,
                            )
                            phase = Phase.BACKOFF
                            backoffMs = 0
                        }
                        is Result.Error -> {
                            resetZoomAfterFailure()
                            _status.value = CalibrationStatus.Failed(
                                "${r.message} – neuer Versuch in ${config.timing.calibrationRetryMs / 1000} s", r.playerMessage,
                            )
                            phase = Phase.BACKOFF
                            backoffMs = 0
                        }
                    }
                    stillMs = 0
                }

                Phase.BACKOFF -> {
                    backoffMs += TICK_MS
                    if (backoffMs >= config.timing.calibrationRetryMs) phase = Phase.NEED_CALIBRATION
                }

                Phase.MONITORING -> {
                    val stored = active ?: run { phase = Phase.NEED_CALIBRATION; null } ?: continue
                    if (!cam.isLocked) {
                        if (stillMs >= STILL_BEFORE_LOCK_MS) camera.setLocked(true)
                        else _status.value = CalibrationStatus.Waiting("Warte auf ruhiges Bild …")
                        continue
                    }
                    if (abs(cam.zoomRatio - stored.zoomRatio) > 0.01f) {
                        _status.value = CalibrationStatus.Calibrating("Zoom geändert – kalibriere neu …")
                        phase = Phase.NEED_CALIBRATION
                        stillMs = 0
                        continue
                    }
                    sinceCheckMs += TICK_MS
                    if (sinceCheckMs < config.timing.shiftCheckMs || !frame.isStill) continue
                    sinceCheckMs = 0

                    val reference = stored.reference
                    val current = camera.latestThumbnail()
                    if (reference == null || current == null) {
                        if (_status.value !is CalibrationStatus.Valid) _status.value = CalibrationStatus.Valid(stored, 0.0, activeWarnings)
                        continue
                    }
                    val shift = withContext(Dispatchers.Default) { ImageShiftEstimator.estimate(reference, current) }
                    val shiftPx = shift.length * stored.imageWidth / reference.width
                    when {
                        // Kleiner Versatz bei Darts in der Scheibe: oft nur scheinbar (Darts stören die Kantenprüfung);
                        // erst nach dem Ziehen neu kalibrieren, damit das Kalibrierfoto die leere Scheibe zeigt
                        shiftPx > MAX_SHIFT_PX && shiftPx < SURE_SHIFT_PX && shift.correlation >= MIN_CORRELATION_FOR_SHIFT &&
                            !camera.looksEmpty(current) && deferredMs < MAX_DEFER_MS -> {
                            movedCount = 0
                            deferredMs += config.timing.shiftCheckMs
                            _status.value = CalibrationStatus.Uncertain(
                                stored, "Möglicher Versatz %.0f px – Prüfung nach dem Ziehen der Darts".format(Locale.ROOT, shiftPx),
                            )
                        }
                        shiftPx > MAX_SHIFT_PX && shift.correlation >= MIN_CORRELATION_FOR_SHIFT -> {
                            deferredMs = 0
                            movedCount++
                            if (movedCount >= MOVED_CONFIRMATIONS) {
                                _status.value = CalibrationStatus.Calibrating(
                                    "Kamera bewegt (%.0f px) – kalibriere neu …".format(Locale.ROOT, shiftPx),
                                )
                                phase = Phase.NEED_CALIBRATION
                                stillMs = 0
                                movedCount = 0
                            } else {
                                _status.value = CalibrationStatus.Uncertain(stored, "Möglicher Versatz %.0f px – prüfe …".format(Locale.ROOT, shiftPx))
                            }
                        }
                        shift.correlation < MIN_CORRELATION -> {
                            movedCount = 0
                            _status.value = CalibrationStatus.Uncertain(stored, "Bild verdeckt oder stark verändert – Prüfung ausgesetzt")
                        }
                        else -> {
                            movedCount = 0
                            deferredMs = 0
                            _status.value = CalibrationStatus.Valid(stored, shiftPx, activeWarnings)
                        }
                    }
                }
            }
        }
    }

    /** Fehlgeschlagene Kalibrierungen in Folge (für die Rücknahme des Zooms). */
    private var failuresInRow = 0

    /**
     * Schlägt die Kalibrierung mit Zoom zweimal hintereinander fehl (Scheibe evtl. angeschnitten), beim nächsten
     * Versuch ohne Zoom. Ein einzelner Fehlschlag (z. B. jemand steht im Bild) ändert den Zoom nicht.
     */
    private fun resetZoomAfterFailure() {
        failuresInRow++
        val st = camera.state.value
        if (failuresInRow >= 2 && st.zoomRatio > st.minZoomRatio + 0.01f) {
            camera.setZoom(st.minZoomRatio)
            failuresInRow = 0
        }
    }

    fun release() = scope.cancel()

    private companion object {
        const val TICK_MS = 250L
        const val STILL_BEFORE_LOCK_MS = 1000L
        const val LOCK_SETTLE_MS = 700L
        const val MOVED_CONFIRMATIONS = 2

        /** Analyse-Frames nach der Rückkehr, bis die Kamera als laufend gilt (ca. 0,3 s). */
        const val RESUME_FRAMES = 10

        /**
         * Ab diesem geschätzten Versatz wird auf der leeren Scheibe aufgefrischt. Die Schätzung liegt bei kleinen
         * Werten zu niedrig: 1,0 entspricht etwa 1,6 px im Foto (rund 0,5 mm).
         */
        const val REFRESH_SHIFT_PX = 1.0
        const val START_MESSAGE = "Spiel wird vorbereitet – Scheibe leer lassen, zwei Töne = bereit"
        const val RECALIBRATE_MESSAGE = "Bitte Scheibe leeren, es wird neu kalibriert"
        const val PLAYER_FAILED = "Die Kalibrierung hat nicht geklappt."
        const val PLAYER_NOT_FOUND = "Die Scheibe wurde nicht gefunden. Ist sie ganz im Bild, frei und gut beleuchtet?"
        const val PLAYER_INACCURATE = "Die Scheibe wurde nicht genau genug erkannt. Hilft Warten nicht, das Handy leicht versetzen."
        const val CAMERA_MESSAGE = "Kamera war gestört – bitte Scheibe leeren, es wird neu kalibriert"
        const val RESUME_MESSAGE = "App war unterbrochen – bitte Scheibe leeren, es wird neu kalibriert"

        /** ca. 1 mm auf der Scheibe bei ~3,4 px/mm; vorläufige Grenze. */
        const val MAX_SHIFT_PX = 3.0

        /** Ab diesem Versatz ist die Kamera sicher bewegt: sofort neu kalibrieren, auch mit Darts in der Scheibe. */
        const val SURE_SHIFT_PX = 15.0

        /** Höchstens so lange auf eine leere Scheibe warten, dann trotzdem neu kalibrieren (z. B. Licht verändert). */
        const val MAX_DEFER_MS = 60_000L

        /** Unter dieser Korrelation ist das Bild für eine Aussage zu stark verändert (verdeckt). */
        const val MIN_CORRELATION = 0.6

        /** Bei echter Kamerabewegung sinkt die Korrelation (gemessen ~0,3), das Maximum bleibt aber eindeutig. */
        const val MIN_CORRELATION_FOR_SHIFT = 0.15
    }
}
