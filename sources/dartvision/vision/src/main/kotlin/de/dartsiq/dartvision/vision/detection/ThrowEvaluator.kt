package de.dartsiq.dartvision.vision.detection

import de.dartsiq.dartvision.geometry.BoardProfile
import de.dartsiq.dartvision.geometry.Homography
import de.dartsiq.dartvision.geometry.Point2
import kotlin.math.abs

/** Erkannter und bewerteter Wurf. */
data class ThrowEvaluation(val detection: DartDetection, val result: ThrowResult)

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
    private val params: DetectionParams = DetectionParams(),
) {
    private val detector = DartDetector(
        boardFromImage, pose, profile.doubleOuterMm + SEARCH_MARGIN_MM, params,
    )
    private val classifier = ThrowClassifier(boardFromImage, profile, params)

    /**
     * [empty]: Leerbild der Runde; null, wenn das Bild vorher selbst das Leerbild ist (erster Dart) oder keines vorliegt.
     * Rückgabe null: kein neuer Dart gefunden.
     */
    fun evaluate(before: RgbFrame, after: RgbFrame, empty: RgbFrame?): ThrowEvaluation? {
        val found = detector.detect(before, after, empty)
        val plain = found.plain?.let { applyModel(it, after) }
        val fresh = found.fresh?.let { applyModel(it, after) }
        val gray = before.gray()

        if (empty == null) return plain?.let { ThrowEvaluation(it, classify(it, gray)) }
        if (plain == null && fresh == null) return null
        if (plain != null && fresh != null && plain.tip.distanceTo(fresh.tip) <= params.agreePx) {
            return ThrowEvaluation(fresh, classify(fresh, gray))
        }
        // Uneinig oder nur ein Verfahren: Vorrang für „nur Neues“, aber nicht bestätigen
        val primary = fresh ?: plain!!
        val c = classify(primary, gray)
        val other = if (primary === fresh) plain else null
        val choices = HashSet(c.choices)
        choices += c.field
        if (other != null) choices += classify(other, gray).choices
        val note = if (other != null) "Verfahren uneinig (angestoßener oder verdeckter Dart?)" else "nur ein Verfahren findet den Dart"
        return ThrowEvaluation(
            primary,
            c.copy(status = HitStatus.ESTIMATED, choices = choices.sortedBy { it.label }, notes = c.notes + note),
        )
    }

    private fun classify(det: DartDetection, gray: GrayFrame): ThrowResult {
        val c = classifier.classify(det.tip, gray, det)
        if (det.modelProblems.isEmpty()) return c
        // Modell und klassische Geometrie passen nicht zusammen: nicht bestätigen, Auswahl großzügig
        val choices = HashSet(classifier.fieldsAround(c.boardMm, params.uncertaintyCalibrationMm))
        choices += c.field
        return c.copy(status = HitStatus.ESTIMATED, choices = choices.sortedBy { it.label }, notes = c.notes + det.modelProblems)
    }

    private fun applyModel(det: DartDetection, after: RgbFrame): DartDetection {
        val model = tipModel ?: return det
        val crop = TipCrop(det.barrel, det.axis)
        val pred = model.predict(crop.input(after))
        val tip = crop.toImage(pred.x, pred.y)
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
    }
}
