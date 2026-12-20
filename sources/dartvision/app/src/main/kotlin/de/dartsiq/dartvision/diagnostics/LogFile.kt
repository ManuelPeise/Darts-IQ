package de.dartsiq.dartvision.diagnostics

import java.io.File
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter

/**
 * Protokolldatei mit begrenzter Größe: Ist [maxBytes] erreicht, wird sie zu app.1.log und eine neue beginnt.
 * Gleiche Meldungen direkt nacheinander werden nur gezählt, damit ein Dauerfehler nichts Wichtiges verdrängt.
 */
class LogFile(private val dir: File, private val maxBytes: Long = 512 * 1024, private val zone: ZoneId = ZoneId.systemDefault()) {
    private val current = File(dir, "app.log")
    private val old = File(dir, "app.1.log")

    private var lastKey: String? = null
    private var repeats = 0
    private var lastRepeat: Instant = Instant.EPOCH

    @Synchronized
    fun write(at: Instant, level: Char, text: String, error: Throwable? = null) {
        val key = "$level$text$error"
        if (key == lastKey) {
            repeats++
            lastRepeat = at
            return
        }
        flushRepeats()
        lastKey = key
        append(line(at, level, text) + (error?.let { it.stackTraceToString().take(MAX_STACK_CHARS).trimEnd() + "\n" } ?: ""))
    }

    /** Vorhandene Dateien, älteste zuerst. */
    @Synchronized
    fun files(): List<File> {
        flushRepeats()
        return listOf(old, current).filter { it.exists() }
    }

    private fun flushRepeats() {
        if (repeats > 0) append(line(lastRepeat, 'I', "… Meldung davor $repeats× wiederholt"))
        repeats = 0
    }

    private fun line(at: Instant, level: Char, text: String) = "${TIME.format(at.atZone(zone))} $level $text\n"

    /** Ein volles oder gesperrtes Dateisystem darf die App nicht stören. */
    private fun append(text: String) {
        try {
            dir.mkdirs()
            if (current.length() > maxBytes) {
                old.delete()
                current.renameTo(old)
            }
            current.appendText(text)
        } catch (_: java.io.IOException) {
        }
    }

    private companion object {
        val TIME: DateTimeFormatter = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss.SSS")
        const val MAX_STACK_CHARS = 4000
    }
}
