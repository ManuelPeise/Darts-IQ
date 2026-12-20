package de.dartsiq.dartvision.diagnostics

import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import java.time.Instant
import java.time.ZoneOffset

class LogFileTest {
    private val t = Instant.parse("2026-12-20T09:00:00Z")

    private fun withDir(block: (File) -> Unit) {
        val dir = File.createTempFile("log", "").apply { delete() }
        try {
            block(dir)
        } finally {
            dir.deleteRecursively()
        }
    }

    @Test
    fun `schreibt Zeit Stufe Text und Ursache`() = withDir { dir ->
        val log = LogFile(dir, zone = ZoneOffset.UTC)
        log.write(t, 'E', "Foto fehlgeschlagen", IllegalStateException("Grund"))
        val text = log.files().single().readText()
        assertTrue(text.startsWith("2026-12-20 09:00:00.000 E Foto fehlgeschlagen\n"))
        assertTrue("IllegalStateException: Grund" in text)
    }

    @Test
    fun `gleiche Meldungen werden gezaehlt`() = withDir { dir ->
        val log = LogFile(dir, zone = ZoneOffset.UTC)
        repeat(100) { log.write(t.plusSeconds(it.toLong()), 'W', "A") }
        log.write(t.plusSeconds(200), 'I', "B")
        assertEquals(
            listOf(
                "2026-12-20 09:00:00.000 W A",
                "2026-12-20 09:01:39.000 I … Meldung davor 99× wiederholt",
                "2026-12-20 09:03:20.000 I B",
            ),
            log.files().single().readLines(),
        )
    }

    @Test
    fun `Groesse bleibt begrenzt und die neuesten Zeilen bleiben`() = withDir { dir ->
        val log = LogFile(dir, maxBytes = 1000)
        repeat(1000) { log.write(t, 'I', "Zeile $it") }
        val files = log.files()
        assertEquals(listOf("app.1.log", "app.log"), files.map { it.name })
        assertTrue(files.sumOf { it.length() } < 2200)
        assertTrue(files.last().readLines().last().endsWith("Zeile 999"))
    }
}
