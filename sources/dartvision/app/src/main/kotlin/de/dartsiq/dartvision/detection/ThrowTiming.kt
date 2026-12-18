package de.dartsiq.dartvision.detection

import de.dartsiq.dartvision.vision.detection.StageTimer

/**
 * Zeitmessung eines Auto-Fotos vom Erkennen der Ruhe bis zur sichtbaren Anzeige (Protokoll timing.csv).
 * Zeitpunkte in System.nanoTime(); Ausgabe in ms relativ zu [T_STILL] bzw. als Dauer der Erkennungsschritte.
 */
class ThrowTiming(val image: String) {
    val stamps = LinkedHashMap<String, Long>()
    var stages: Map<String, Double> = emptyMap()
    var outcome: String = ""
    var framesAnalysed: Long = 0
    var heapMb: Double = 0.0

    fun mark(name: String, t: Long = System.nanoTime()) {
        stamps[name] = t
    }

    private fun rel(name: String): Double? {
        val t0 = stamps[T_STILL] ?: stamps[T_RECEIVED] ?: return null
        return stamps[name]?.let { (it - t0) / 1e6 }
    }

    fun row(): String {
        fun f(v: Double?) = v?.let { "%.1f".format(java.util.Locale.ROOT, it) } ?: ""
        val cells = ArrayList<String>()
        cells += image
        cells += outcome
        for (s in STAMPS) cells += f(rel(s))
        for (s in StageTimer.STAGES) cells += f(stages[s])
        cells += framesAnalysed.toString()
        cells += "%.0f".format(java.util.Locale.ROOT, heapMb)
        return cells.joinToString(";")
    }

    companion object {
        const val FILE_NAME = "timing.csv"

        /** Ruhe erkannt, Aufnahme wird ausgelöst (Start der Messung). */
        const val T_STILL = "ruhe"
        const val T_JPEG = "jpeg_da"
        const val T_SAVED = "gespeichert"
        const val T_EMITTED = "uebergeben"
        const val T_RECEIVED = "empfangen"
        const val T_DECODED = "dekodiert"
        const val T_EVALUATED = "erkannt"
        const val T_PUBLISHED = "ui_status"
        const val T_DISPLAYED = "angezeigt"
        val STAMPS = listOf(T_JPEG, T_SAVED, T_EMITTED, T_RECEIVED, T_DECODED, T_EVALUATED, T_PUBLISHED, T_DISPLAYED)

        fun header(): String =
            (listOf("image", "outcome") + STAMPS.map { "${it}_ms" } + StageTimer.STAGES.map { "${it}_ms" } +
                listOf("frames_analysed", "heap_mb")).joinToString(";")

        fun format(rows: List<ThrowTiming>): String = buildString {
            append("# DartVision Zeitmessung je Auto-Foto; *_ms der Zeitpunkte relativ zu \"ruhe\" (Ruhe erkannt, ")
            append("Aufnahme ausgelöst), Erkennungsschritte als Dauer; angezeigt = erster Frame nach der Aktualisierung\r\n")
            append("# ").append(header()).append("\r\n")
            for (r in rows) append(r.row()).append("\r\n")
        }
    }
}
