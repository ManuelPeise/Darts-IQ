package de.dartsiq.dartvision.diagnostics

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class PerfLogTest {

    @Test
    fun `Kennzahlen eines Intervalls und Neubeginn`() {
        val stats = DelayStats()
        for (i in 100 downTo 1) stats.add(i.toDouble())
        val s = stats.take()
        assertEquals(100, s.count)
        assertEquals(50.0, s.medianMs!!, 1e-9)
        assertEquals(95.0, s.p95Ms!!, 1e-9)
        assertEquals(100.0, s.maxMs!!, 1e-9)
        assertEquals(0, stats.take().count)
        assertNull(stats.take().maxMs)
    }

    @Test
    fun `Messpunkt hat so viele Spalten wie die Kopfzeile, fehlende Werte bleiben leer`() {
        val empty = DelayStats().take()
        val row = PerfLog.sample(
            PerfSample(10.0, 10.0, true, 3, null, 123.45, 80.0, 200.0, null, 0, Double.NaN, 31.5, 80, null, empty, empty, 0),
        )
        val cells = row.split(";")
        val header = PerfLog.SAMPLES_HEADER.split(";")
        assertEquals(header.size, cells.size)
        assertEquals("31.5", cells[header.indexOf("akku_grad")])
        assertEquals("", cells[header.indexOf("thermal_headroom")])
        assertEquals("", cells[header.indexOf("pss_mb")])
        assertEquals("", cells[header.indexOf("ui_max_ms")])
    }

    @Test
    fun `Freitext zerstört die Spalten nicht`() {
        val row = PerfLog.event(1.5, "kalibrierung", "gesamt", "2300.0", "ms", "Fehler; zweite\r\nZeile")
        assertEquals(PerfLog.EVENTS_HEADER.split(";").size, row.split(";").size)
        assertEquals(1, row.lines().size)
    }
}
