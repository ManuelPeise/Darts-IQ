package de.dartsiq.dartvision.detection

import android.content.Context
import de.dartsiq.dartvision.calibration.CalibrationController
import de.dartsiq.dartvision.calibration.CalibrationStatus
import de.dartsiq.dartvision.calibration.StoredCalibration
import de.dartsiq.dartvision.camera.CameraController
import de.dartsiq.dartvision.camera.CapturedShot
import de.dartsiq.dartvision.geometry.BoardField
import de.dartsiq.dartvision.vision.detection.CameraPose
import de.dartsiq.dartvision.vision.detection.DartDetection
import de.dartsiq.dartvision.vision.detection.HitStatus
import de.dartsiq.dartvision.vision.detection.RgbFrame
import de.dartsiq.dartvision.vision.detection.ThrowEvaluator
import de.dartsiq.dartvision.vision.detection.ThrowResult
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext

/** Ein ausgewerteter Wurf. */
data class ThrowEntry(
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
) {
    val isRemoval: Boolean get() = event == EVENT_REMOVAL

    companion object {
        /** Darts gezogen: kein Wurf, kein Score, Spielstand bleibt. */
        const val EVENT_REMOVAL = "NO_THROW_REMOVAL"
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
        OnnxTipModel.load(context)
    } catch (e: Exception) {
        android.util.Log.e("DartVision", "Spitzen-Modell konnte nicht geladen werden", e)
        null
    }

    private val _state = MutableStateFlow(ThrowUiState(modelName = model?.name))
    val state: StateFlow<ThrowUiState> = _state.asStateFlow()

    private class Shot(val name: String, val jpeg: ByteArray, val timing: ThrowTiming? = null)

    /** Zeitmessung je Auto-Foto (Protokoll timing.csv). */
    private val timings = ArrayList<ThrowTiming>()

    private var empty: Shot? = null
    private var previous: Shot? = null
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
    }

    fun setDartSet(set: String) = _state.update { it.copy(dartSet = set) }

    /**
     * Das letzte Foto zeigt die leere Scheibe (z. B. nach dem Start mit gespeicherter Kalibrierung, deren Leerbild
     * veraltet ist): wird Leerbild der neuen Runde und Vergleichsbild für die Leer-Erkennung des Auto-Fotos.
     */
    fun markEmpty() {
        scope.launch {
            mutex.withLock {
                val last = previous ?: return@withLock
                empty = last
                frames.clear()
                // Das letzte Foto war kein Wurf, sondern die leere Scheibe (z. B. nach dem Ziehen nicht erkannt)
                val i = all.indexOfFirst { it.image == last.name }
                if (i >= 0 && all[i].confirmed == null) all[i] = all[i].copy(confirmed = FieldLabels.NO_DART)
                writeLog()
                camera.latestThumbnail()?.let { camera.setEmptyReference(it, confirmed = true) }
                _state.update { it.copy(round = emptyList(), hasEmpty = true, info = "${last.name} als Leerbild übernommen – neue Runde") }
            }
        }
    }

    /** Neue Runde angefordert, aber das letzte Foto zeigt noch Darts: das nächste Auto-Foto wird Leerbild. */
    private var pendingEmpty = false

    /**
     * „Neue Runde“ im Spielscreen (Rückfallebene, wenn das Ziehen nicht als leere Scheibe erkannt wurde).
     * War das letzte Foto kein Wurf (Entnahme, kein neuer Dart), zeigt es die gezogene Scheibe und wird Leerbild.
     * War es ein Wurf, ist das Ziehen noch nicht fotografiert: dann wird das nächste Auto-Foto Leerbild.
     * Würfe werden dabei nie als „kein Dart“ markiert.
     */
    fun newRound() {
        scope.launch {
            mutex.withLock {
                val last = previous
                val entry = last?.let { l -> all.lastOrNull { it.image == l.name } }
                val lastIsThrow = entry != null && entry.result != null && !entry.isRemoval && entry.confirmed != FieldLabels.NO_DART
                if (last != null && !lastIsThrow) {
                    empty = last
                    pendingEmpty = false
                    frames.clear()
                    camera.latestThumbnail()?.let { camera.setEmptyReference(it, confirmed = true) }
                    _state.update { it.copy(round = emptyList(), hasEmpty = true, info = "Neue Runde – ${last.name} ist Leerbild") }
                } else {
                    pendingEmpty = true
                    _state.update { it.copy(round = emptyList(), info = "Neue Runde – nächstes Foto wird Leerbild (Darts ziehen)") }
                }
                android.util.Log.i("DartVision", "Neue Runde von Hand (letztes Foto ${last?.name}, Wurf: $lastIsThrow)")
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

    private suspend fun handle(shot: CapturedShot) = mutex.withLock {
        val s = Shot(shot.name, shot.jpeg, shot.timing)
        when {
            pendingEmpty && !shot.isCalibration -> {
                // Neue Runde von Hand: dieses Foto zeigt die gezogene Scheibe
                pendingEmpty = false
                empty = s
                previous = s
                frames.clear()
                camera.latestThumbnail()?.let { camera.setEmptyReference(it, confirmed = true) }
                _state.update { it.copy(round = emptyList(), hasEmpty = true, info = "${s.name} als Leerbild übernommen – neue Runde") }
            }
            shot.isCalibration && shot.boardEmpty != true -> {
                // Neu kalibriert, aber Darts in der Scheibe: Runde läuft weiter, Leerbild bleibt
                previous = s
                frames.clear()
                _state.update { it.copy(info = "Neu kalibriert (Darts in der Scheibe) – Runde läuft weiter") }
            }
            shot.isCalibration || shot.boardEmpty == true -> {
                empty = s
                previous = s
                _state.update {
                    it.copy(round = emptyList(), hasEmpty = true, info = if (shot.isCalibration) "Leere Scheibe (Kalibrierung) – bereit" else "Leere Scheibe – neue Runde")
                }
                frames.clear()
            }
            else -> evaluate(s)
        }
    }

    private suspend fun evaluate(current: Shot) {
        val before = previous
        previous = current
        val dartSet = _state.value.dartSet
        if (before == null) {
            add(ThrowEntry(current.name, "", null, dartSet, null, null, message = "Kein Leerbild – ist die Scheibe leer? Dann „Scheibe ist leer“ tippen"))
            return
        }
        // Auch bei „Möglicher Versatz“ auswerten (Kalibrierung gilt bis zur Prüfung weiter)
        val stored = when (val st = calibration.status.value) {
            is CalibrationStatus.Valid -> st.stored
            is CalibrationStatus.Uncertain -> st.stored
            else -> null
        }
        if (stored == null) {
            add(ThrowEntry(current.name, before.name, empty?.name, dartSet, null, null, message = "Keine gültige Kalibrierung"))
            return
        }
        _state.update { it.copy(busy = true) }
        val start = System.currentTimeMillis()
        val entry = try {
            withContext(Dispatchers.Default) {
                val ev = evaluatorFor(stored, current.jpeg)
                val rect = FrameDecoder.boardRect(
                    stored.boardFromImage, stored.profile.doubleOuterMm + ThrowEvaluator.SEARCH_MARGIN_MM,
                    stored.imageWidth, stored.imageHeight,
                )
                fun frame(s: Shot): RgbFrame = frames.getOrPut(s.name) { FrameDecoder.decode(s.jpeg, rect) }
                val emptyShot = empty
                val emptyFrame = if (emptyShot != null && emptyShot.name != before.name) frame(emptyShot) else null
                val fBefore = frame(before)
                val fCurrent = frame(current)
                val decoded = System.currentTimeMillis()
                current.timing?.mark(ThrowTiming.T_DECODED)
                timedModel?.totalMs = 0
                val stageTimer = de.dartsiq.dartvision.vision.detection.StageTimer()
                val outcome = ev.evaluateOutcome(fBefore, fCurrent, emptyFrame, stageTimer)
                val result = (outcome as? de.dartsiq.dartvision.vision.detection.ThrowOutcome.Hit)?.evaluation
                val removal = outcome as? de.dartsiq.dartvision.vision.detection.ThrowOutcome.Removal
                if (removal != null) {
                    android.util.Log.i("DartVision", "${current.name}: Entnahme erkannt (Verhältnis %.2f) – kein Wurf".format(java.util.Locale.ROOT, removal.ratio))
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
                ThrowEntry(
                    current.name, before.name, emptyShot?.name, dartSet, result?.result, result?.detection,
                    durationMs = System.currentTimeMillis() - start,
                    message = when {
                        removal != null -> "Darts gezogen – kein Wurf"
                        result == null -> "Kein neuer Dart gefunden"
                        else -> null
                    },
                    event = if (removal != null) ThrowEntry.EVENT_REMOVAL else null,
                )
            }
        } catch (e: Exception) {
            android.util.Log.e("DartVision", "Auswertung fehlgeschlagen", e)
            ThrowEntry(current.name, before.name, empty?.name, dartSet, null, null, message = "Auswertung fehlgeschlagen: ${e.message}")
        }
        _state.update { it.copy(busy = false) }
        add(entry)
        current.timing?.let {
            it.mark(ThrowTiming.T_PUBLISHED)
            timings += it
            writeTiming()
        }
    }

    /**
     * Ergebnis eines Wurfs ist auf dem Bildschirm sichtbar (erster Frame nach der Aktualisierung).
     * Zeitpunkt wird sofort genommen, gespeichert wird im Hintergrund.
     */
    fun markDisplayed(image: String) {
        val now = System.nanoTime()
        scope.launch {
            mutex.withLock {
                val t = timings.lastOrNull { it.image == image } ?: return@withLock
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
                android.util.Log.e("DartVision", "timing.csv konnte nicht geschrieben werden", e)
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
        val key = "${stored.createdAtUtc}/${stored.shotName}"
        evaluator?.takeIf { evaluatorKey == key }?.let { return it }
        val pose = CameraPose(stored.boardFromImage, w, h, FrameDecoder.effectiveFocal35(jpeg, stored.zoomRatio.toDouble()))
        return ThrowEvaluator(stored.boardFromImage, stored.profile, pose, timedModel).also {
            evaluator = it
            evaluatorKey = key
        }
    }

    /** Zeitaufteilung des letzten Wurfs, für die Anzeige. */
    @Volatile private var timing: String? = null

    private suspend fun add(entry: ThrowEntry) {
        all += entry
        if (entry.isRemoval) {
            // Kein Wurf: Runde und Spielstand bleiben, nur Hinweis und Protokoll
            _state.update { it.copy(total = all.size, info = entry.message ?: "Darts gezogen") }
            writeLog()
            return
        }
        _state.update {
            it.copy(
                round = it.round + entry,
                total = all.size,
                info = entry.message ?: "Wurf ${it.round.size + 1}: %.1f s (%s)".format(java.util.Locale.ROOT, entry.durationMs / 1000.0, timing ?: ""),
            )
        }
        writeLog()
    }

    private fun publish() {
        val byImage = all.associateBy { it.image }
        _state.update { s -> s.copy(round = s.round.map { byImage[it.image] ?: it }) }
    }

    private suspend fun writeLog() {
        val text = ThrowLog.format(all, model?.name)
        withContext(Dispatchers.IO) {
            try {
                camera.writeSessionText(ThrowLog.FILE_NAME, "text/csv", text)
            } catch (e: Exception) {
                android.util.Log.e("DartVision", "throws.csv konnte nicht geschrieben werden", e)
            }
        }
    }

    fun release() {
        scope.cancel()
        model?.close()
    }
}

/** Protokoll der Würfe einer Sitzung (CSV mit Semikolon, UTF-8). */
object ThrowLog {
    const val FILE_NAME = "throws.csv"
    const val HEADER = "image;reference;empty;dart_set;field;status;choices;confirmed;tip_x;tip_y;barrel_x;barrel_y;" +
        "axis_x;axis_y;board_x;board_y;model_conf;ms;notes;corrected_x;corrected_y"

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
                    e.image, e.reference, e.empty.orEmpty(), e.dartSet, r?.field?.label.orEmpty(), status,
                    r?.choices?.joinToString("/") { it.label }.orEmpty(), e.confirmed.orEmpty(),
                    f(d?.tip?.x), f(d?.tip?.y), f(d?.barrel?.x), f(d?.barrel?.y),
                    d?.axis?.x?.let { "%.4f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    d?.axis?.y?.let { "%.4f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    f(r?.boardMm?.x), f(r?.boardMm?.y),
                    d?.modelConfidence?.let { "%.3f".format(java.util.Locale.ROOT, it) }.orEmpty(),
                    e.durationMs.toString(), notes, f(e.correctedMm?.x), f(e.correctedMm?.y),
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
