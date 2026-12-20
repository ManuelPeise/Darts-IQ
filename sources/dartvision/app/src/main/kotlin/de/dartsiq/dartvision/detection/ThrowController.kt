package de.dartsiq.dartvision.detection

import android.content.Context
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.calibration.StoredCalibration
import de.dartsiq.dartvision.connection.BoardCorrection
import de.dartsiq.dartvision.connection.BoardEvent
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.CapturedShot
import de.dartsiq.dartvision.diagnostics.AppLog
import de.dartsiq.dartvision.diagnostics.Problem
import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.BoardRing
import de.dartsiq.dartvision.vision.detection.BoardChange
import de.dartsiq.dartvision.vision.detection.CameraPose
import de.dartsiq.dartvision.vision.detection.DartDetection
import de.dartsiq.dartvision.vision.detection.ExposureMatch
import de.dartsiq.dartvision.vision.detection.FrameAlign
import de.dartsiq.dartvision.vision.detection.HitStatus
import de.dartsiq.dartvision.vision.detection.RgbFrame
import de.dartsiq.dartvision.vision.detection.ThrowEvaluation
import de.dartsiq.dartvision.vision.detection.ThrowEvaluator
import de.dartsiq.dartvision.vision.detection.ThrowResult
import de.dartsiq.dartvision.vision.detection.pxPerMm
import de.dartsiq.dartvision.vision.monitor.EmptyBoardCheck
import de.dartsiq.dartvision.vision.monitor.LumaThumbnail
import de.dartsiq.dartvision.vision.monitor.PhotoCheck
import de.dartsiq.dartvision.vision.monitor.PhotoContent
import de.dartsiq.dartvision.vision.monitor.PullCheck
import de.dartsiq.dartvision.vision.monitor.PullStep
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.withTimeoutOrNull
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.util.UUID

/** Ein ausgewerteter Wurf. */
data class ThrowEntry(
    /** Foto, zugleich eindeutiger Name des Wurfs; ein zweiter Dart im selben Foto hat den Zusatz [SECOND]. */
    val image: String,
    val reference: String,
    /** Leerbild der Runde, null wenn keines vorlag. */
    val empty: String?,
    val dartSet: String,
    val result: ThrowResult?,
    val detection: DartDetection?,
    /** Vom Spieler gewähltes bzw. korrigiertes Feld (Bezeichnung, z. B. „T20“, „Miss“, „kein Dart“), sonst null. */
    val confirmed: String? = null,
    val durationMs: Long = 0,
    /** Hinweis, wenn nicht ausgewertet werden konnte. */
    val message: String? = null,
    /** Ereignis ohne Wurf, z. B. [EVENT_REMOVAL]; null bei Würfen. */
    val event: String? = null,
    /** Vom Spieler auf der Scheibe korrigierte Lage (Scheiben-mm), null = Lage der Erkennung. */
    val correctedMm: de.dartsiq.dartvision.geometry.Point2? = null,
    /** Auswertung gescheitert (technischer Grund in [message]); der Dart zählt nicht. */
    val failed: Problem? = null,
    /** Feste Kennung des Wurfs, bleibt bei Korrekturen gleich; später die ThrowId im Backend. */
    val throwId: UUID = UUID.randomUUID(),
) {
    val isRemoval: Boolean get() = event == EVENT_REMOVAL

    /** Dateiname des Fotos. */
    val photo: String get() = image.removeSuffix(SECOND)

    companion object {
        /** Darts gezogen: kein Wurf, kein Score, Spielstand bleibt. */
        const val EVENT_REMOVAL = "NO_THROW_REMOVAL"
        const val SECOND = "#2"
    }

    /** Feld, das zählt: Korrektur des Spielers, sonst erkanntes Feld. */
    val finalLabel: String? get() = confirmed ?: result?.field?.label

    val needsChoice: Boolean get() = confirmed == null && result?.status == HitStatus.ESTIMATED
}

data class ThrowUiState(
    /** Modell aus den Assets, null = klassische Spitzenverfolgung. */
    val modelName: String? = null,
    val busy: Boolean = false,
    /** Würfe der aktuellen Runde (seit dem letzten Leerbild). */
    val round: List<ThrowEntry> = emptyList(),
    val info: String = "Warte auf Leerbild (Kalibrierung oder leere Scheibe)",
    val dartSet: String = DART_SETS.first(),
    val total: Int = 0,
    /** In dieser Sitzung liegt ein Leerbild vor (Kalibrierfoto oder als leer erkanntes Foto). */
    val hasEmpty: Boolean = false,
    /** Störung der Erkennung für den Spieler; null = alles in Ordnung. */
    val problem: Problem? = null,
) {
    companion object {
        /** Wie die Eigenschaft dart_set in CVAT (docs/annotation-guide.md). */
        val DART_SETS = listOf("rot", "blau-gelb", "silber-rot", "unbekannt")
    }
}

/**
 * Wertet jedes Auto-Foto aus: Bild vorher → nachher (+ Leerbild der Runde), Modell + klassische Gegenprüfung,
 * Drähte, Feld und Status. Alle Würfe und Korrekturen werden in der Sitzung als throws.csv gespeichert
 * (Trainingsdaten, Auswertung mit tools/import_app_session.py).
 */
class ThrowController(
    context: Context,
    private val camera: CameraController,
    private val calibration: CalibrationController,
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val mutex = Mutex()
    private val model: OnnxTipModel? = try {
        AppLog.guard("Laden des Modells") {
            ModelSource(context).load()?.let { file ->
                AppLog.i("Modell ${file.name}, SHA-256 ${file.sha256}")
                OnnxTipModel.create(file)
            }
        }
    } catch (e: LinkageError) {
        AppLog.e("ONNX Runtime fehlt", e)
        null
    }

    /** Dauerhafte Störung, solange kein Wurf gescheitert ist. */
    private val baseProblem: Problem? = if (model == null) Problem.MODEL_MISSING else null

    private val _state = MutableStateFlow(ThrowUiState(modelName = model?.name, problem = baseProblem))
    val state: StateFlow<ThrowUiState> = _state.asStateFlow()

    private val _finishedRounds = MutableSharedFlow<List<ThrowEntry>>(extraBufferCapacity = 4)

    /** Würfe einer Aufnahme, sobald die Darts gezogen sind (für den Caller). */
    val finishedRounds: SharedFlow<List<ThrowEntry>> = _finishedRounds

    private val _boardEvents = MutableSharedFlow<BoardEvent>(extraBufferCapacity = 64)

    /** Darts und Ende der Aufnahme, für ein gekoppeltes Board. */
    val boardEvents: SharedFlow<BoardEvent> = _boardEvents

    /** Gleich für alle Darts zwischen zwei leeren Scheiben. */
    private var roundId = UUID.randomUUID()
    private var roundHasDarts = false

    private fun report(entry: ThrowEntry, profile: BoardProfile, photoAtNs: Long) {
        val result = entry.result ?: return
        roundHasDarts = true
        _boardEvents.tryEmit(
            BoardEvent.Dart(
                throwId = entry.throwId,
                roundId = roundId,
                field = result.field,
                estimated = result.status == HitStatus.ESTIMATED,
                boardMm = profile.toNominal(result.boardMm),
                photoAtNs = photoAtNs,
            ),
        )
    }

    /** Scheibe ist leer. */
    private fun reportRoundEnd() {
        if (!roundHasDarts) return
        _boardEvents.tryEmit(BoardEvent.RoundEnd(roundId))
        roundId = UUID.randomUUID()
        roundHasDarts = false
    }

    private fun finishRound() {
        val round = _state.value.round
        if (round.isNotEmpty()) _finishedRounds.tryEmit(round)
    }

    private class Shot(
        val name: String,
        val jpeg: ByteArray,
        val timing: ThrowTiming? = null,
        val thumbnail: LumaThumbnail? = null,
        /** Siehe [CapturedShot.exposure]. */
        val exposure: Int = 0,
    ) {
        /** Foto liegt vor; Ausgangspunkt für das Alter eines Darts. */
        val atNs: Long = System.nanoTime()

        /** Kalibrierung, die zur Kameralage dieses Fotos gehört; null = unbekannt. */
        var calibration: StoredCalibration? = null
    }

    /** Entscheidung je Auto-Foto (Wurf, Hand, leer) mit Messwerten, Protokoll photo_check.csv. */
    private val photoChecks = ArrayList<String>()

    /** Zeitmessung je Auto-Foto (Protokoll timing.csv). */
    private val timings = ArrayList<ThrowTiming>()

    private var empty: Shot? = null
    private var previous: Shot? = null

    /** Letztes Foto mit bekannter Kameralage, solange neu kalibriert wird. */
    private var beforeCalibration: Shot? = null

    /** Während der Kalibrierung hat sich etwas auf der Scheibe verändert, das noch nicht ausgewertet ist. */
    private var missedDuringCalibration = false
    private val all = ArrayList<ThrowEntry>()

    /** Ausgewertete Bildbereiche (Name → Bild), höchstens drei (Leerbild, vorher, nachher). */
    private val frames = LinkedHashMap<String, RgbFrame>()
    private var evaluatorKey: String? = null
    private var evaluator: ThrowEvaluator? = null

    init {
        scope.launch {
            camera.shots.collect {
                it.timing?.mark(ThrowTiming.T_RECEIVED)
                handle(it)
            }
        }
        scope.launch {
            calibration.status.collect { status ->
                val stored = (status as? CalibrationStatus.Valid)?.stored ?: return@collect
                // Aus diesem Foto stammt die Kalibrierung, auch wenn beim Aufnehmen noch die alte galt
                mutex.withLock { listOfNotNull(empty, previous).filter { it.isFrom(stored) }.forEach { it.calibration = stored } }
            }
        }
    }

    private fun Shot.isFrom(stored: StoredCalibration) = name == "${stored.shotName}.jpg"

    fun setDartSet(set: String) = _state.update { it.copy(dartSet = set) }

    /**
     * Das letzte Foto zeigt die leere Scheibe (z. B. nach dem Start mit gespeicherter Kalibrierung, deren Leerbild
     * veraltet ist): wird Leerbild der neuen Runde und Vergleichsbild für die Leer-Erkennung des Auto-Fotos.
     */
    fun markEmpty() {
        scope.launch {
            mutex.withLock {
                val last = previous ?: return@withLock
                reportRoundEnd()
                empty = last
                frames.clear()
                // Das letzte Foto war kein Wurf, sondern die leere Scheibe (z. B. nach dem Ziehen nicht erkannt)
                for (i in all.indices) {
                    if (all[i].photo == last.name && all[i].confirmed == null) all[i] = all[i].copy(confirmed = FieldLabels.NO_DART)
                }
                writeLog()
                camera.latestThumbnail()?.let { camera.setEmptyReference(it, confirmed = true) }
                _state.update { it.copy(round = emptyList(), hasEmpty = true, info = "${last.name} als Leerbild übernommen – neue Runde") }
            }
        }
    }

    /**
     * „Scheibe leer“ im Spielscreen (Rückfallebene, wenn das Ziehen nicht erkannt wurde): beginnt eine neue Runde und
     * fotografiert die Scheibe sofort neu. Erst nach dem Ziehen antippen. Früher wurde das nächste Auto-Foto zum
     * Leerbild – das war oft schon der erste Dart der neuen Runde, der dadurch verloren ging (19.12.2026).
     */
    fun newRound() {
        scope.launch {
            mutex.withLock {
                finishRound()
                reportRoundEnd()
                _state.update { it.copy(round = emptyList(), problem = baseProblem, info = "Leere Scheibe wird fotografiert – bitte noch nicht werfen") }
                camera.requestEmptyBoard()
                AppLog.i("Neue Runde von Hand (letztes Foto ${previous?.name})")
            }
        }
    }

    /** Feld eines Wurfs festlegen (Auswahl bei GESCHÄTZT oder Korrektur); wird als Trainingsdatum gespeichert. */
    fun confirm(image: String, label: String, boardMm: de.dartsiq.dartvision.geometry.Point2? = null) {
        scope.launch {
            mutex.withLock {
                val i = all.indexOfFirst { it.image == image }
                if (i < 0) return@withLock
                all[i] = all[i].copy(confirmed = label, correctedMm = boardMm)
                publish()
                writeLog()
            }
        }
    }

    /** Korrektur vom Board als Trainingsdatum übernehmen; am Board zählt sie bereits. */
    fun applyCorrection(correction: BoardCorrection) {
        val label = correction.field?.let { FieldLabels.of(it) } ?: FieldLabels.NO_DART
        scope.launch {
            mutex.withLock {
                val i = all.indexOfFirst { it.throwId == correction.throwId }
                if (i < 0) return@withLock
                // Nur eine verschobene Lage ist neu; die gemeldete kommt unverändert zurück
                val mm = correction.boardMm?.let { (currentCalibration()?.profile ?: BoardProfile.NOMINAL).fromNominal(it) }
                    ?.takeIf { moved -> all[i].result?.let { it.boardMm.distanceTo(moved) > MOVED_MM } ?: true }
                if (all[i].confirmed == label && all[i].correctedMm == mm) return@withLock
                all[i] = all[i].copy(confirmed = label, correctedMm = mm)
                AppLog.i("${all[i].image}: am Board geprüft, $label")
                publish()
                writeLog()
            }
        }
    }

    private suspend fun handle(shot: CapturedShot) {
        coroutineScope {
            // Beides braucht jedes Wurffoto: gleichzeitig lesen
            val region = if (shot.isCalibration) null else async(Dispatchers.Default) { decodeRegion(shot.jpeg) }
            val thumbnail = withContext(Dispatchers.Default) {
                AppLog.guard("Lesen der Vorschau von ${shot.name}") { FrameDecoder.thumbnail(shot.jpeg) }
            }
            val decoded = region?.await()
            mutex.withLock {
                val s = Shot(shot.name, shot.jpeg, shot.timing, thumbnail, shot.exposure)
                if (!shot.isCalibration) s.calibration = currentCalibration()
                if (decoded != null && decoded.first == evaluatorKey) frames[s.name] = decoded.second
                if (shot.isCalibration) handleCalibration(s, shot.boardEmpty == true) else handleAuto(s, shot)
                // Verworfene Fotos (Hand, unverändert) nicht im Speicher behalten
                frames.keys.retainAll(setOfNotNull(empty?.name, previous?.name))
            }
        }
    }

    private fun currentCalibration(): StoredCalibration? = when (val st = calibration.status.value) {
        is CalibrationStatus.Valid -> st.stored
        is CalibrationStatus.Uncertain -> st.stored
        else -> null
    }

    private fun keyOf(stored: StoredCalibration) = "${stored.createdAtUtc}/${stored.shotName}"

    private fun regionOf(stored: StoredCalibration) = FrameDecoder.boardRect(
        stored.boardFromImage, stored.profile.doubleOuterMm + ThrowEvaluator.SEARCH_MARGIN_MM,
        stored.imageWidth, stored.imageHeight,
    )

    /** Bildbereich der Scheibe samt Kennung der Kalibrierung, zu der er gehört; null, wenn (noch) nicht möglich. */
    private fun decodeRegion(jpeg: ByteArray): Pair<String, RgbFrame>? {
        val stored = currentCalibration() ?: return null
        return AppLog.guard("Lesen des Bildbereichs") { keyOf(stored) to FrameDecoder.decode(jpeg, regionOf(stored)) }
    }

    /**
     * Bildbereich der Scheibe für die Kalibrierung [stored]. Entstand das Foto vor einer Bewegung der Kamera, wird es so
     * umgerechnet, als hätte sie schon dort gestanden; sonst wirkte die ganze Scheibe verändert.
     */
    private fun decode(s: Shot, stored: StoredCalibration): RgbFrame {
        val old = s.calibration
        val rect = regionOf(stored)
        if (old == null || keyOf(old) == keyOf(stored) ||
            FrameAlign.shiftPx(old.boardFromImage, stored.boardFromImage) < FrameAlign.MIN_SHIFT_PX
        ) return FrameDecoder.decode(s.jpeg, rect)
        return FrameAlign.align(
            FrameDecoder.decode(s.jpeg, regionOf(old)), old.boardFromImage, stored.boardFromImage,
            rect.left, rect.top, rect.width(), rect.height(),
        )
    }

    /** Liest das Leerbild vorab, damit der erste Dart der Runde nicht darauf wartet. */
    private fun prepareEmpty(s: Shot) {
        scope.launch {
            withTimeoutOrNull(PREPARE_TIMEOUT_MS) { calibration.status.first { it is CalibrationStatus.Valid } } ?: return@launch
            mutex.withLock {
                val stored = currentCalibration() ?: return@withLock
                if (empty !== s || s.name in frames) return@withLock
                withContext(Dispatchers.Default) {
                    AppLog.guard("Vorbereiten des Leerbilds") {
                        evaluatorFor(stored, s.jpeg)
                        frames[s.name] = decode(s, stored)
                    }
                }
            }
        }
    }

    private fun handleCalibration(s: Shot, boardEmpty: Boolean) {
        if (boardEmpty) {
            startRound(s, "Leere Scheibe (Kalibrierung) – bereit")
        } else {
            // Neu kalibriert, aber Darts in der Scheibe: Runde läuft weiter, Leerbild bleibt
            if (previous?.calibration != null) beforeCalibration = previous
            previous = s
            frames.clear()
            _state.update { it.copy(info = "Neu kalibriert (Darts in der Scheibe) – Runde läuft weiter") }
            catchUp(s)
        }
    }

    /**
     * Holt nach einer Neukalibrierung mitten in der Runde nach, was währenddessen passiert ist: Die Scheibe ist inzwischen
     * leer, oder ein Dart ist dazugekommen. Grundlage ist das Kalibrierfoto [s].
     */
    private fun catchUp(s: Shot) {
        scope.launch {
            val status = withTimeoutOrNull(CATCH_UP_TIMEOUT_MS) {
                calibration.status.first { it is CalibrationStatus.Valid && s.isFrom(it.stored) }
            } as? CalibrationStatus.Valid ?: return@launch
            mutex.withLock {
                // Inzwischen kam schon das nächste Foto; es wurde gegen dieses oder als leer ausgewertet
                if (previous !== s) return@withLock
                s.calibration = status.stored
                if (showsEmptyBoard(s)) {
                    AppLog.i("${s.name}: Scheibe ist nach der Neukalibrierung leer")
                    camera.setEmptyReference(status.stored.reference, confirmed = true)
                    finishRound()
                    startRound(s, "Leere Scheibe – neue Runde")
                    return@withLock
                }
                val before = beforeCalibration
                if (missedDuringCalibration && before != null && dartsInRound() < 3) evaluate(s, before, catchingUp = true)
                missedDuringCalibration = false
            }
        }
    }

    private suspend fun handleAuto(s: Shot, shot: CapturedShot) {
        val vsPrevious = changed(previous?.thumbnail, s.thumbnail)
        val vsEmpty = changed(empty?.thumbnail, s.thumbnail)
        val content = PhotoCheck.classify(vsPrevious, vsEmpty)
        val decision = when {
            // Dem Spieler glauben: Nach einem Lichtwechsel passt kein früheres Bild mehr
            shot.emptyRequested -> {
                startRound(s, "Leere Scheibe – neue Runde", shot)
                "leer_angefordert"
            }
            shot.exposureRenewed && (content == PhotoContent.EMPTY || showsEmptyBoard(s)) -> {
                camera.setEmptyReference(shot.preview ?: camera.latestThumbnail(), confirmed = true)
                startRound(s, "Belichtung angepasst – bereit", shot)
                "belichtung"
            }
            content == PhotoContent.EMPTY && !shot.duringPull && shot.boardEmpty != true && _state.value.round.isEmpty() -> {
                // Scheibe war und ist leer (nur Licht oder kleiner Versatz): neue Vergleichsvorschau, sonst nichts
                camera.setEmptyReference(shot.preview ?: camera.latestThumbnail(), confirmed = true)
                "unveraendert"
            }
            content == PhotoContent.EMPTY -> {
                if (shot.boardEmpty != true) camera.acceptEmpty(shot.preview)
                startRound(s, "Leere Scheibe – neue Runde", shot)
                "leer"
            }
            shot.boardEmpty == true && content == PhotoContent.HAND && (vsEmpty ?: 0) > PhotoCheck.HAND_MIN_CHANGED -> {
                // Scheibe war leer, aber während der Aufnahme kam eine Hand ins Bild: Leerbild wiederholen
                camera.setPulling(true)
                camera.requestEmptyBoard()
                "hand_im_leerbild"
            }
            shot.boardEmpty == true -> {
                startRound(s, "Leere Scheibe – neue Runde", shot)
                "leer_vorschau"
            }
            // Leerbild passt nicht mehr (Licht, Versatz): Das ganze Foto zeigt trotzdem sicher, dass nichts steckt
            (shot.duringPull || content == PhotoContent.HAND) && (vsEmpty ?: 0) <= PhotoCheck.HAND_MIN_CHANGED && showsEmptyBoard(s) ->
                emptyInPhoto(s, shot)
            // Foto lief noch, als „Scheibe leer“ gemeldet wurde: kein Wurf, das Leerbild folgt
            camera.emptyRequested -> "ignoriert"
            shot.duringPull -> when (PullCheck.next(content, shot.resolvePull && currentCalibration() != null, dartsInRound())) {
                PullStep.KEEP_PULLING -> "ziehen"
                PullStep.NOTHING_PULLED -> {
                    camera.setPulling(false)
                    "nicht_gezogen"
                }
                PullStep.COUNT -> {
                    camera.setPulling(false)
                    count(s, shot)
                }
            }
            content == PhotoContent.HAND -> {
                camera.setPulling(true)
                _state.update { it.copy(info = "Darts werden gezogen – warte auf leere Scheibe") }
                "hand"
            }
            content == PhotoContent.UNCHANGED -> "unveraendert"
            else -> count(s, shot)
        }
        if (!camera.storesSession) return
        photoChecks += listOf(s.name, vsPrevious ?: "", vsEmpty ?: "", decision).joinToString(";")
        val text = "# Entscheidung je Auto-Foto; veränderte Pixel des Fotos gegen das vorige Foto bzw. das Leerbild\r\n" +
            "# image;vs_previous;vs_empty;decision\r\n" + photoChecks.joinToString("") { it + "\r\n" }
        withContext(Dispatchers.IO) {
            try {
                camera.writeSessionText("photo_check.csv", "text/csv", text)
            } catch (e: Exception) {
                AppLog.e("photo_check.csv konnte nicht geschrieben werden", e)
            }
        }
    }

    /** Wertet das Foto als möglichen Wurf aus. Liefert die Entscheidung für photo_check.csv. */
    private suspend fun count(s: Shot, shot: CapturedShot): String = when (evaluate(s)) {
        Evaluated.THROW -> "wurf"
        Evaluated.REMOVAL -> if (showsEmptyBoard(s)) emptyInPhoto(s, shot) else "entnahme"
        Evaluated.SAME_DART -> "nachgeschwungen"
        Evaluated.NOT_CALIBRATED -> "wartet_kalibrierung"
        Evaluated.SHIFTED -> {
            // Das Bild ist nur gewandert. War die Scheibe leer, gilt ab jetzt dieses Foto als Leerbild
            if (_state.value.round.isEmpty()) {
                camera.setEmptyReference(shot.preview ?: camera.latestThumbnail(), confirmed = true)
                startRound(s, "Scheibe unverändert – bereit", shot)
            }
            "versatz"
        }
    }

    private enum class Evaluated { THROW, REMOVAL, SAME_DART, SHIFTED, NOT_CALIBRATED }

    private fun dartsInRound() = _state.value.round.count { it.result != null && it.confirmed != FieldLabels.NO_DART }

    private fun emptyInPhoto(s: Shot, shot: CapturedShot): String {
        camera.acceptEmpty(shot.preview)
        startRound(s, "Leere Scheibe – neue Runde", shot)
        return "leer_foto"
    }

    /**
     * Steckt laut dem ganzen Foto nichts mehr in der Scheibe? Genauer als die kleine Vorschau und unempfindlich gegen
     * kleinen Versatz. 20.12.2026: leere Scheiben höchstens 42 veränderte Pixel, ein einzelner Dart mindestens 667.
     */
    private suspend fun showsEmptyBoard(s: Shot): Boolean {
        val reference = empty ?: return false
        val stored = currentCalibration() ?: return false
        return withContext(Dispatchers.Default) {
            AppLog.guard("Leer-Prüfung von ${s.name}") {
                evaluatorFor(stored, s.jpeg)
                val before = frames.getOrPut(reference.name) { decode(reference, stored) }
                val now = frames.getOrPut(s.name) { decode(s, stored) }
                val limit = BoardChange.minDartPixels(stored.boardFromImage.pxPerMm())
                BoardChange.largest(before, now) < limit || BoardChange.largest(ExposureMatch.match(before, now), now) < limit
            } ?: false
        }
    }

    /**
     * Derselbe Dart noch einmal? Schlägt er während der Aufnahme ein, ist er auf dem Foto schon zu sehen, die Vorschau
     * vom Auslösen kennt ihn aber nicht: Es folgt ein zweites Foto, auf dem er nur ausgeschwungen ist.
     */
    private fun isSameDart(before: Shot, evaluation: ThrowEvaluation): Boolean {
        if (!camera.wasUnsettled(before.name)) return false
        val last = _state.value.round.filter { it.photo == before.name }.mapNotNull { it.result }
        return last.isNotEmpty() &&
            (evaluation.nothingNew || last.any { evaluation.result.boardMm.distanceTo(it.boardMm) < SAME_DART_MM })
    }

    /** Nach einer Kamerabewegung stehen steckende Darts leicht versetzt im umgerechneten Bild; das ist kein neuer Dart. */
    private fun isLeftOver(evaluation: ThrowEvaluation): Boolean =
        evaluation.nothingNew || evaluation.result.field.ring == BoardRing.MISS ||
            _state.value.round.mapNotNull { it.result }.any { evaluation.result.boardMm.distanceTo(it.boardMm) < LEFT_OVER_MM }

    private suspend fun changed(reference: LumaThumbnail?, current: LumaThumbnail?): Int? =
        if (reference == null || current == null) null
        else withContext(Dispatchers.Default) { EmptyBoardCheck.changedPixels(reference, current) }

    /** [s] zeigt die leere Scheibe. Auto-Fotos ([shot]) frischen dabei die Kalibrierung auf, falls das Bild gewandert ist. */
    private fun startRound(s: Shot, info: String, shot: CapturedShot? = null) {
        empty = s
        previous = s
        beforeCalibration = null
        missedDuringCalibration = false
        frames.keys.retainAll(setOf(s.name))
        // Kalibrierfoto (Start, Fortsetzen, nach dem Hintergrund): abgebrochene Runde, nichts ansagen
        if (shot != null) finishRound()
        reportRoundEnd()
        _state.update { it.copy(round = emptyList(), hasEmpty = true, info = info, problem = baseProblem) }
        prepareEmpty(s)
        if (shot != null) calibration.refreshFrom(shot)
    }

    /** [catchingUp]: nachträglich nach einer Neukalibrierung; das Vergleichsbild ist umgerechnet und daher ungenauer. */
    private suspend fun evaluate(current: Shot, before: Shot? = previous, catchingUp: Boolean = false): Evaluated {
        val dartSet = _state.value.dartSet
        if (before == null) {
            previous = current
            add(ThrowEntry(current.name, "", null, dartSet, null, null, message = "Kein Leerbild – ist die Scheibe leer? Dann „Scheibe ist leer“ tippen"))
            return Evaluated.THROW
        }
        // Auch bei „Möglicher Versatz“ auswerten (Kalibrierung gilt bis zur Prüfung weiter)
        val stored = currentCalibration()
        if (stored == null) {
            // Das Vergleichsbild bleibt: Das Kalibrierfoto holt den Dart nach ([catchUp])
            missedDuringCalibration = true
            AppLog.i("${current.name}: wird gerade neu kalibriert, Auswertung folgt")
            return Evaluated.NOT_CALIBRATED
        }
        previous = current
        _state.update { it.copy(busy = true) }
        val start = System.currentTimeMillis()
        var onlyShifted = false
        var sameDart = false
        var second: ThrowEntry? = null
        val entry = try {
            withContext(Dispatchers.Default) {
                val ev = evaluatorFor(stored, current.jpeg)
                fun frame(s: Shot): RgbFrame = frames.getOrPut(s.name) { decode(s, stored) }
                val emptyShot = empty
                val fCurrent = frame(current)
                // Andere Belichtung: angleichen, sonst wirkte alles verändert
                fun comparable(s: Shot) = frame(s).let { if (s.exposure == current.exposure) it else ExposureMatch.match(it, fCurrent) }
                val emptyFrame = if (emptyShot != null && emptyShot.name != before.name) comparable(emptyShot) else null
                val fBefore = comparable(before)
                val decoded = System.currentTimeMillis()
                current.timing?.mark(ThrowTiming.T_DECODED)
                timedModel?.totalMs = 0
                val stageTimer = de.dartsiq.dartvision.vision.detection.StageTimer()
                val outcome = ev.evaluateOutcome(fBefore, fCurrent, emptyFrame, stageTimer)
                val result = (outcome as? de.dartsiq.dartvision.vision.detection.ThrowOutcome.Hit)?.evaluation
                val removal = outcome as? de.dartsiq.dartvision.vision.detection.ThrowOutcome.Removal
                if (removal != null) {
                    AppLog.i("${current.name}: Entnahme erkannt (Verhältnis %.2f) – kein Wurf".format(java.util.Locale.ROOT, removal.ratio))
                }
                // Nur unsichere Ergebnisse und „Miss“ nachprüfen: Alle bisherigen Phantom-Würfe waren darunter
                val hit = result?.result
                if (result != null && isSameDart(before, result)) {
                    sameDart = true
                    AppLog.i("${current.name}: ${result.result.field.label} verworfen, Dart aus ${before.name} ist nur ausgeschwungen")
                } else if (catchingUp && result != null && isLeftOver(result)) {
                    onlyShifted = true
                    AppLog.i("${current.name}: ${result.result.field.label} verworfen, nur steckende Darts nach der Kamerabewegung")
                } else if (hit != null && (catchingUp || hit.status == HitStatus.ESTIMATED || hit.field.ring == BoardRing.MISS)) {
                    val pixels = BoardChange.largest(fBefore, fCurrent)
                    onlyShifted = pixels < BoardChange.minDartPixels(stored.boardFromImage.pxPerMm())
                    if (onlyShifted) AppLog.i("${current.name}: ${hit.field.label} verworfen, nichts Neues auf der Scheibe ($pixels px)")
                }
                current.timing?.apply {
                    mark(ThrowTiming.T_EVALUATED)
                    stages = stageTimer.millis()
                    this.outcome = if (removal != null) ThrowEntry.EVENT_REMOVAL else result?.result?.field?.label ?: "kein Dart"
                }
                timing = "Lesen %.1f s · Erkennung %.1f s · Modell %.2f s".format(
                    java.util.Locale.ROOT, (decoded - start) / 1000.0,
                    (System.currentTimeMillis() - decoded - (timedModel?.totalMs ?: 0)) / 1000.0, (timedModel?.totalMs ?: 0) / 1000.0,
                )
                // Nur Leerbild, vorher und nachher behalten
                val keep = setOfNotNull(emptyShot?.name, current.name)
                frames.keys.retainAll(keep)
                // Mehr als drei Darts hat keine Aufnahme
                second = result?.second?.takeIf { dartsInRound() < 2 }?.let {
                    ThrowEntry(current.name + ThrowEntry.SECOND, before.name, emptyShot?.name, dartSet, it.result, it.detection)
                }
                ThrowEntry(
                    current.name, before.name, emptyShot?.name, dartSet,
                    result?.result?.withoutModelEstimated()?.let { if (catchingUp) it.copy(status = HitStatus.ESTIMATED, notes = it.notes + "bei Neukalibrierung") else it },
                    result?.detection,
                    durationMs = System.currentTimeMillis() - start,
                    message = when {
                        removal != null -> "Darts gezogen – kein Wurf"
                        result == null -> "Kein neuer Dart gefunden"
                        else -> null
                    },
                    event = if (removal != null) ThrowEntry.EVENT_REMOVAL else null,
                )
            }
        } catch (e: kotlin.coroutines.cancellation.CancellationException) {
            throw e
        } catch (e: Exception) {
            AppLog.e("Auswertung von ${current.name} fehlgeschlagen", e)
            ThrowEntry(
                current.name, before.name, empty?.name, dartSet, null, null,
                message = "Auswertung fehlgeschlagen: ${e.message}", failed = Problem.THROW_FAILED,
            )
        } catch (e: OutOfMemoryError) {
            // Bilder freigeben, der nächste Wurf liest sie neu
            frames.clear()
            AppLog.e("Auswertung von ${current.name}: zu wenig Speicher", e)
            ThrowEntry(
                current.name, before.name, empty?.name, dartSet, null, null,
                message = "Zu wenig Speicher für die Auswertung", failed = Problem.OUT_OF_MEMORY,
            )
        }
        _state.update { it.copy(busy = false) }
        if (onlyShifted) return Evaluated.SHIFTED
        if (sameDart) return Evaluated.SAME_DART
        add(entry)
        report(entry, stored.profile, current.atNs)
        second?.let {
            add(it)
            report(it, stored.profile, current.atNs)
        }
        current.timing?.let {
            it.mark(ThrowTiming.T_PUBLISHED)
            if (camera.storesSession) {
                timings += it
                writeTiming()
            }
        }
        return if (entry.isRemoval) Evaluated.REMOVAL else Evaluated.THROW
    }

    /** Ohne Modell ist die Spitze deutlich ungenauer (Median 3,3 statt 0,4 mm): nie als bestätigt ausgeben. */
    private fun ThrowResult.withoutModelEstimated(): ThrowResult =
        if (model != null || status != HitStatus.CONFIRMED) this
        else copy(status = HitStatus.ESTIMATED, notes = notes + "ohne Modell")

    /**
     * Ergebnis eines Wurfs ist auf dem Bildschirm sichtbar (erster Frame nach der Aktualisierung).
     * Zeitpunkt wird sofort genommen, gespeichert wird im Hintergrund.
     */
    fun markDisplayed(image: String) {
        val photo = image.removeSuffix(ThrowEntry.SECOND)
        val now = System.nanoTime()
        scope.launch {
            mutex.withLock {
                val t = timings.lastOrNull { it.image == photo } ?: return@withLock
                if (ThrowTiming.T_DISPLAYED in t.stamps) return@withLock
                t.mark(ThrowTiming.T_DISPLAYED, now)
                val rt = Runtime.getRuntime()
                t.heapMb = (rt.totalMemory() - rt.freeMemory()) / 1048576.0
                android.util.Log.i("DartVision-Timing", t.row())
                writeTiming()
            }
        }
    }

    private suspend fun writeTiming() {
        val text = ThrowTiming.format(timings)
        withContext(Dispatchers.IO) {
            try {
                camera.writeSessionText(ThrowTiming.FILE_NAME, "text/csv", text)
            } catch (e: Exception) {
                AppLog.e("timing.csv konnte nicht geschrieben werden", e)
            }
        }
    }

    /** Misst die Rechenzeit des Modells (Summe je Wurf). */
    private class TimedModel(private val inner: OnnxTipModel) : de.dartsiq.dartvision.vision.detection.TipModel {
        @Volatile var totalMs = 0L
        override fun predict(input: FloatArray): de.dartsiq.dartvision.vision.detection.TipPrediction {
            val t = System.nanoTime()
            return inner.predict(input).also { totalMs += (System.nanoTime() - t) / 1_000_000 }
        }
    }

    private val timedModel = model?.let { TimedModel(it) }

    private fun evaluatorFor(stored: StoredCalibration, jpeg: ByteArray): ThrowEvaluator {
        val (w, h) = FrameDecoder.size(jpeg)
        require(w == stored.imageWidth && h == stored.imageHeight) {
            "Bildgröße $w×$h passt nicht zur Kalibrierung ${stored.imageWidth}×${stored.imageHeight}"
        }
        val key = keyOf(stored)
        evaluator?.takeIf { evaluatorKey == key }?.let { return it }
        val pose = CameraPose(stored.boardFromImage, w, h, FrameDecoder.effectiveFocal35(jpeg, stored.zoomRatio.toDouble()))
        // Neue Kalibrierung: anderer Bildausschnitt, zwischengespeicherte Bilder passen nicht mehr
        frames.clear()
        return ThrowEvaluator(stored.boardFromImage, stored.profile, pose, timedModel).also {
            evaluator = it
            evaluatorKey = key
        }
    }

    /** Zeitaufteilung des letzten Wurfs, für die Anzeige. */
    @Volatile private var timing: String? = null

    private suspend fun add(entry: ThrowEntry) {
        all += entry
        AppLog.i("${entry.image}: ${entry.result?.let { "${it.field.label} ${it.status}" } ?: entry.message} (${entry.durationMs} ms)")
        if (entry.isRemoval) {
            camera.setPulling(true)
            // Kein Wurf: Runde und Spielstand bleiben, nur Hinweis und Protokoll
            _state.update { it.copy(total = all.size, info = entry.message ?: "Darts gezogen") }
            writeLog()
            return
        }
        _state.update {
            it.copy(
                round = it.round + entry,
                total = all.size,
                problem = entry.failed ?: baseProblem,
                info = entry.failed?.playerText ?: entry.message ?: "Wurf ${it.round.size + 1}: %.1f s (%s)".format(java.util.Locale.ROOT, entry.durationMs / 1000.0, timing ?: ""),
            )
        }
        writeLog()
    }

    private fun publish() {
        val byImage = all.associateBy { it.image }
        _state.update { s -> s.copy(round = s.round.map { byImage[it.image] ?: it }) }
    }

    private suspend fun writeLog() {
        if (!camera.storesSession) return
        val text = ThrowLog.format(all, model?.name)
        withContext(Dispatchers.IO) {
            try {
                camera.writeSessionText(ThrowLog.FILE_NAME, "text/csv", text)
            } catch (e: Exception) {
                AppLog.e("throws.csv konnte nicht geschrieben werden", e)
            }
        }
    }

    fun release() {
        scope.cancel()
        model?.close()
    }
}

private const val PREPARE_TIMEOUT_MS = 10_000L

/** Ab hier hat der Spieler den Punkt am Board verschoben (sonst nur Rundung). */
private const val MOVED_MM = 0.5

/** Näher am vorigen Treffer ist es nach einem unruhigen Foto derselbe Dart. */
private const val SAME_DART_MM = 3.0

/** Näher an einem steckenden Dart ist es nach einer Kamerabewegung wahrscheinlich dieser. */
private const val LEFT_OVER_MM = 12.0

/** Spätestens dann muss die Kalibrierung zum Kalibrierfoto fertig sein. */
private const val CATCH_UP_TIMEOUT_MS = 15_000L

/** Protokoll der Würfe einer Sitzung (CSV mit Semikolon, UTF-8). */
object ThrowLog {
    const val FILE_NAME = "throws.csv"
    const val HEADER = "image;reference;empty;dart_set;field;status;choices;confirmed;tip_x;tip_y;barrel_x;barrel_y;" +
        "axis_x;axis_y;board_x;board_y;model_conf;ms;notes;corrected_x;corrected_y;throw_id"

    fun format(entries: List<ThrowEntry>, modelName: String?): String = buildString {
        append("# DartVision Würfe, Modell ${modelName ?: "klassisch"}; confirmed = vom Spieler gewählt/korrigiert\r\n")
        append("# ").append(HEADER).append("\r\n")
        for (e in entries) {
            val r = e.result
            val d = e.detection
            fun f(v: Double?) = v?.let { "%.2f".format(java.util.Locale.ROOT, it) } ?: ""
            val status = e.event ?: when (r?.status) {
                HitStatus.CONFIRMED -> "BESTÄTIGT"
                HitStatus.ESTIMATED -> "GESCHÄTZT"
                null -> ""
            }
            val notes = (r?.notes.orEmpty() + listOfNotNull(e.message)).joinToString(" | ").replace(";", ",")
            append(
                listOf(
                    e.photo, e.reference, e.empty.orEmpty(), e.dartSet, r?.field?.label.orEmpty(), status,
                    r?.choices?.joinToString("/") { it.label }.orEmpty(), e.confirmed.orEmpty(),
                    f(d?.tip?.x), f(d?.tip?.y), f(d?.barrel?.x), f(d?.barrel?.y),
                    d?.axis?.x?.let { "%.4f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    d?.axis?.y?.let { "%.4f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    f(r?.boardMm?.x), f(r?.boardMm?.y),
                    d?.modelConfidence?.let { "%.3f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    e.durationMs.toString(), notes, f(e.correctedMm?.x), f(e.correctedMm?.y), e.throwId.toString(),
                ).joinToString(";"),
            ).append("\r\n")
        }
    }
}

/** Gültige Feldbezeichnungen für die Korrektur von Hand (z. B. „t20“ → „T20“). */
object FieldLabels {
    const val NO_DART = "kein Dart"

    fun normalize(text: String): String? {
        val t = text.trim().uppercase()
        if (t.isEmpty()) return null
        if (t == "MISS" || t == "M" || t == "0") return "Miss"
        if (t == "SB" || t == "25") return "SB"
        if (t == "DB" || t == "BULL" || t == "50") return "DB"
        val m = Regex("^([SDT]?)(\\d{1,2})$").find(t) ?: return null
        val n = m.groupValues[2].toInt()
        if (n !in 1..20) return null
        return (m.groupValues[1].ifEmpty { "S" }) + n
    }

    fun of(field: BoardField) = field.label
}
