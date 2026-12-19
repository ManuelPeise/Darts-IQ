package de.dartsiq.dartvision.diagnostics

import java.util.Locale

/** Dauer eines Kalibrierlaufs (ohne Wartezeit auf ein ruhiges Bild und ohne die Pause nach dem Sperren). */
class CalibrationTiming {
    var captureMs: Double? = null
    var computeMs: Double? = null
    var saveMs: Double? = null
    var totalMs: Double = 0.0
}

/** Sammelt Verzögerungen eines Messintervalls; [take] liefert die Kennzahlen und beginnt von vorn. */
class DelayStats {
    data class Summary(val count: Int, val medianMs: Double?, val p95Ms: Double?, val maxMs: Double?)

    private val values = ArrayList<Double>()

    @Synchronized
    fun add(ms: Double) {
        values += ms
    }

    @Synchronized
    fun take(): Summary {
        if (values.isEmpty()) return Summary(0, null, null, null)
        val v = values.sorted()
        values.clear()
        return Summary(v.size, v[(v.size - 1) / 2], v[((v.size - 1) * 0.95).toInt()], v.last())
    }
}

/** Ein Messpunkt der Systemwerte (Protokoll perf_samples.csv). */
data class PerfSample(
    val uptimeS: Double,
    val intervalS: Double,
    val foreground: Boolean,
    /** Bilder der Sitzung bisher (Zuordnung zu timing.csv). */
    val images: Int,
    val analysisFps: Double?,
    /** Rechenzeit der App in Prozent eines Kerns (200 = zwei Kerne voll belegt). */
    val cpuPercent: Double,
    val javaHeapMb: Double,
    val nativeHeapMb: Double,
    /** Gesamtspeicher der App (PSS), nur etwa einmal je Minute gemessen. */
    val pssMb: Double?,
    /** PowerManager: 0 = keine Drosselung … 6 = Abschaltung. */
    val thermalStatus: Int,
    /** 1,0 = starke Drosselung erreicht; leer, wenn das Gerät keinen Wert liefert. */
    val thermalHeadroom: Double?,
    val batteryTempC: Double?,
    val batteryPercent: Int?,
    val charging: Boolean?,
    val uiDelay: DelayStats.Summary,
    val frames: DelayStats.Summary,
    /** Frames, die ihren Anzeigetermin verpasst haben. */
    val lateFrames: Int,
)

/** Textformat der Messprotokolle (CSV mit Semikolon, UTF-8, Kommentarzeilen mit „#“ wie timing.csv). */
object PerfLog {
    const val EVENTS_FILE = "perf_events.csv"
    const val SAMPLES_FILE = "perf_samples.csv"

    const val EVENTS_HEADER = "uptime_s;kategorie;name;wert;einheit;hinweis"
    const val SAMPLES_HEADER = "uptime_s;intervall_s;vordergrund;bilder;analyse_fps;cpu_prozent;java_heap_mb;native_heap_mb;" +
        "pss_mb;thermal_status;thermal_headroom;akku_grad;akku_prozent;laedt;ui_proben;ui_median_ms;ui_p95_ms;ui_max_ms;" +
        "frames;frame_median_ms;frame_p95_ms;frame_max_ms;frames_spaet"

    fun num(v: Double?, digits: Int = 1): String =
        if (v == null || v.isNaN() || v.isInfinite()) "" else "%.${digits}f".format(Locale.ROOT, v)

    private fun flag(v: Boolean?) = when (v) {
        null -> ""
        true -> "1"
        false -> "0"
    }

    /** Freitext darf die Spalten nicht zerstören. */
    private fun clean(text: String) = text.replace(';', ',').replace('\r', ' ').replace('\n', ' ')

    fun event(uptimeS: Double, category: String, name: String, value: String, unit: String = "", note: String = ""): String =
        listOf(num(uptimeS, 3), category, name, clean(value), unit, clean(note)).joinToString(";")

    fun sample(s: PerfSample): String = listOf(
        num(s.uptimeS), num(s.intervalS), flag(s.foreground), s.images.toString(), num(s.analysisFps), num(s.cpuPercent),
        num(s.javaHeapMb), num(s.nativeHeapMb), num(s.pssMb), s.thermalStatus.toString(), num(s.thermalHeadroom, 2),
        num(s.batteryTempC), s.batteryPercent?.toString().orEmpty(), flag(s.charging),
        s.uiDelay.count.toString(), num(s.uiDelay.medianMs), num(s.uiDelay.p95Ms), num(s.uiDelay.maxMs),
        s.frames.count.toString(), num(s.frames.medianMs), num(s.frames.p95Ms), num(s.frames.maxMs), s.lateFrames.toString(),
    ).joinToString(";")

    fun file(comment: String, header: String, rows: List<String>): String = buildString {
        append("# ").append(comment).append("\r\n# ").append(header).append("\r\n")
        for (r in rows) append(r).append("\r\n")
    }
}
