package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.abs
import kotlin.math.max

/** Erkannter und bewerteter Wurf. */
data class ThrowEvaluation(
    val detection: DartDetection,
    val result: ThrowResult,
    /** Verändert hat sich nur etwas an Stellen, an denen schon Darts stecken (verdeckter oder ausgeschwungener Dart). */
    val nothingNew: Boolean = false,
    /** Zweiter Dart, der seit dem vorigen Foto ebenfalls dazugekommen ist. */
    val second: ThrowEvaluation? = null,
)

/** Ergebnis eines Auto-Fotos: Wurf, kein neuer Dart oder Entnahme (Darts gezogen, kein Wurf). */
sealed interface ThrowOutcome {
    data class Hit(val evaluation: ThrowEvaluation) : ThrowOutcome
    object NoDart : ThrowOutcome
    /** Darts wurden gezogen: kein Wurf, kein Score ([ratio] siehe DetectionParams.removalRatioMax). */
    data class Removal(val ratio: Double) : ThrowOutcome
}

/**
 * Ganze Kette für einen Wurf (Umsetzung von detect_and_classify / apply_model in tools/detect_reference.py):
 * Dart mit zwei Verfahren suchen, Spitze optional per Modell bestimmen und gegen die klassische Geometrie prüfen,
 * Drähte messen, Feld und Status bestimmen. Ein Wurf wird nur bestätigt, wenn alles zusammenpasst.
 */
class ThrowEvaluator(
    boardFromImage: Homography,
    profile: BoardProfile,
    pose: CameraPose,
    private val tipModel: TipModel? = null,
    params: DetectionParams = DetectionParams(),
) {
    private val params = params.forResolution(boardFromImage.pxPerMm())
    private val boardFromImage = boardFromImage
    private val detector = DartDetector(
        boardFromImage, pose, profile.doubleOuterMm + SEARCH_MARGIN_MM, this.params,
    )
    private val classifier = ThrowClassifier(boardFromImage, profile, this.params)
    private var timer: StageTimer? = null

    private inline fun <T> timed(stage: String, block: () -> T): T {
        val t = timer ?: return block()
        return t.time(stage, block)
    }

    /**
     * [empty]: Leerbild der Runde; null, wenn das Bild vorher selbst das Leerbild ist (erster Dart) oder keines vorliegt.
     * Rückgabe null: kein neuer Dart gefunden. [timer]: optionale Zeitmessung der Schritte (ändert nichts am Ergebnis).
     */
    fun evaluate(before: RgbFrame, after: RgbFrame, empty: RgbFrame?, timer: StageTimer? = null): ThrowEvaluation? {
        this.timer = timer
        detector.timer = timer
        return evaluateFound(detector.detect(before, after, empty), before, after, empty)
    }

    /**
     * Wie [evaluate], erkennt aber zusätzlich Entnahmen: „nur Neues“ findet nichts und das Bild ist im veränderten
     * Bereich wieder wie das Leerbild. Dann wird kein Wurf erzeugt (und das Modell nicht gerechnet).
     */
    fun evaluateOutcome(before: RgbFrame, after: RgbFrame, empty: RgbFrame?, timer: StageTimer? = null): ThrowOutcome {
        this.timer = timer
        detector.timer = timer
        val found = detector.detect(before, after, empty)
        val ratio = found.removalRatio
        if (empty != null && found.plain != null && found.fresh == null && ratio != null && ratio < params.removalRatioMax) {
            return ThrowOutcome.Removal(ratio)
        }
        return evaluateFound(found, before, after, empty)?.let { ThrowOutcome.Hit(it) } ?: ThrowOutcome.NoDart
    }

    private fun evaluateFound(found: DartDetector.Pair2, before: RgbFrame, after: RgbFrame, empty: RgbFrame?): ThrowEvaluation? {
        val plain = found.plain?.let { applyModel(it, after) }
        val fresh = found.fresh?.let { applyModel(it, after) }
        val gray = timed(StageTimer.GRAY) { before.gray() }
        val second = (fresh ?: plain)?.let { first -> found.second?.let { second(first, it, after, gray) } }

        if (empty == null) return plain?.let { ThrowEvaluation(it, classify(it, gray), second = second) }
        if (plain == null && fresh == null) return null
        if (plain != null && fresh != null && plain.tip.distanceTo(fresh.tip) <= params.agreePx) {
            return ThrowEvaluation(fresh, classify(fresh, gray), second = second)
        }
        // Uneinig oder nur ein Verfahren: nie bestätigen. Vorrang hat das Ergebnis mit weniger Widersprüchen zwischen
        // Modell und Geometrie, bei Gleichstand „nur Neues“ (schützt vor angestoßenen alten Darts). 21.12.2026, 57 uneinige
        // Würfe: richtig 32 → 43 (immer „nur Neues“ / diese Regel); „nur Neues“ ist bei Überkreuzungen oft nur ein Bruchstück.
        val primary = if (plain != null && fresh != null && params.preferFewerModelProblems &&
            plain.modelProblems.size < fresh.modelProblems.size) plain else fresh ?: plain!!
        val c = classify(primary, gray)
        val other = if (plain != null && fresh != null) (if (primary === fresh) plain else fresh) else null
        val choices = HashSet(c.choices)
        choices += c.field
        if (other != null) choices += classify(other, gray).choices
        val note = if (other != null) "Verfahren uneinig (angestoßener oder verdeckter Dart?)" else "nur ein Verfahren findet den Dart"
        return ThrowEvaluation(
            primary,
            c.copy(status = HitStatus.ESTIMATED, choices = choices.sortedBy { it.label }, notes = c.notes + note),
            nothingNew = fresh == null,
            second = second,
        )
    }

    /**
     * Prüft einen möglichen zweiten Dart im selben Foto. Lieber einen übersehen (das Board fragt nach) als einen erfinden:
     * Schatten sind klein, ein abgetrennter Flight liegt hinter der Spitze des anderen. 20.12.2026: bei 747 Fotos mit
     * einem neuen Dart kein falscher zweiter, bei 492 nachgestellten Paaren knapp ein Drittel gefunden.
     */
    private fun second(first: DartDetection, candidate: DartDetection, after: RgbFrame, gray: GrayFrame): ThrowEvaluation? {
        if (tipModel == null || first.modelProblems.isNotEmpty()) return null
        val resolution = boardFromImage.pxPerMmAt(candidate.barrel)
        if (candidate.areaPx < SECOND_MIN_AREA_MM2 * resolution * resolution) return null
        val det = applyModel(candidate, after)
        if (det.modelProblems.isNotEmpty() || isBehind(first, det) || isBehind(det, first)) return null
        val c = classify(det, gray)
        // Nie als sicher ausgeben: Die Reihenfolge der beiden ist unbekannt
        val choices = if (c.status == HitStatus.ESTIMATED) c.choices else classifier.fieldsAround(c.boardMm, params.uncertaintyCalibrationMm)
        return ThrowEvaluation(det, c.copy(status = HitStatus.ESTIMATED, choices = choices, notes = c.notes + "zweiter Dart im selben Foto"))
    }

    /** Liegt die Spitze von [other] dort, wo Schaft und Flight von [dart] zu sehen sind? */
    private fun isBehind(dart: DartDetection, other: DartDetection): Boolean {
        val d = other.tip - dart.tip
        val u = dart.axis
        val along = d.x * u.x + d.y * u.y
        val across = abs(d.x * u.y - d.y * u.x)
        val resolution = boardFromImage.pxPerMmAt(dart.barrel)
        return along > -15 * resolution && along < 210 * dart.pxPerMm && across < 20 * resolution + 0.35 * max(along, 0.0)
    }

    private fun classify(det: DartDetection, gray: GrayFrame): ThrowResult {
        val c = timed(StageTimer.CLASSIFY) { classifier.classify(det.tip, gray, det) }
        if (det.modelProblems.isEmpty()) return c
        // Modell und klassische Geometrie passen nicht zusammen: nicht bestätigen, Auswahl großzügig
        val choices = HashSet(classifier.fieldsAround(c.boardMm, params.uncertaintyCalibrationMm))
        choices += c.field
        return c.copy(status = HitStatus.ESTIMATED, choices = choices.sortedBy { it.label }, notes = c.notes + det.modelProblems)
    }

    private fun applyModel(det: DartDetection, after: RgbFrame): DartDetection {
        val model = tipModel ?: return det
        val crop = TipCrop(det.barrel, det.axis)
        val input = timed(StageTimer.CROP) { crop.input(after) }
        val pred = timed(StageTimer.ONNX) { model.predict(input) }
        val tip = timed(StageTimer.TIP_COORDS) { crop.toImage(pred.x, pred.y) }
        // Gegenprüfung: Modell-Spitze muss auf der Achse und vor dem Barrel-Ende liegen
        val u = det.axis
        val perp = Point2(-u.y, u.x)
        val v = tip - det.barrel
        val along = -(v.x * u.x + v.y * u.y)
        val lateral = abs(v.x * perp.x + v.y * perp.y)
        val problems = ArrayList<String>()
        if (pred.confidence < params.modelConfidenceMin) problems += "Modell unsicher (%.2f)".format(java.util.Locale.ROOT, pred.confidence)
        if (lateral > params.modelMaxLateralPx) problems += "Modell-Spitze %.0f px neben der Achse".format(java.util.Locale.ROOT, lateral)
        if (along < -10 || along > params.modelMaxAlongMm * det.pxPerMm) {
            problems += "Modell-Spitze %.0f px entlang der Achse".format(java.util.Locale.ROOT, along)
        }
        return det.copy(
            tip = tip, classicTip = det.tip, modelConfidence = pred.confidence, modelProblems = problems,
            extensionPx = null, maxExtensionPx = null, endRidge = null,
        )
    }

    companion object {
        /** mm über den äußeren Doppelring hinaus, in denen nach Darts gesucht wird (wie board_mask in Python). */
        const val SEARCH_MARGIN_MM = 30.0

        /** mm² (auf die Scheibe bezogen), die ein zweiter Dart mindestens verändert. */
        private const val SECOND_MIN_AREA_MM2 = 300.0
    }
}
