package de.dartsiq.dartvision.vision.detection

/**
 * Zeitmessung der Erkennungsschritte eines Wurfs (nur Messung, verändert keine Ergebnisse).
 * Gleiche Schritte werden aufsummiert (z. B. Dartdetektion für „größte Veränderung“ und „nur Neues“).
 */
class StageTimer {
    private val totals = LinkedHashMap<String, Long>()

    fun add(stage: String, nanos: Long) {
        totals[stage] = (totals[stage] ?: 0L) + nanos
    }

    inline fun <T> time(stage: String, block: () -> T): T {
        val t = System.nanoTime()
        try {
            return block()
        } finally {
            add(stage, System.nanoTime() - t)
        }
    }

    /** Summen je Schritt in Millisekunden, in der Reihenfolge des ersten Auftretens. */
    fun millis(): Map<String, Double> = totals.mapValues { it.value / 1e6 }

    companion object {
        const val BLUR = "glaetten"
        const val DIFF = "differenz"
        const val MASK = "maske"
        const val COMPONENTS = "dartdetektion"
        const val AXIS = "achse"
        const val TRACK = "spurverfolgung"
        const val CROP = "crop"
        const val ONNX = "onnx"
        const val TIP_COORDS = "spitze_koordinaten"
        const val GRAY = "graubild"
        const val CLASSIFY = "board_score"

        /** Feste Spaltenfolge für das Protokoll. */
        val STAGES = listOf(BLUR, DIFF, MASK, COMPONENTS, AXIS, TRACK, CROP, ONNX, TIP_COORDS, GRAY, CLASSIFY)
    }
}
