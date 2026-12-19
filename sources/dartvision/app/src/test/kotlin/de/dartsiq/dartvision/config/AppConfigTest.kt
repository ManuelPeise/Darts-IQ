package de.dartsiq.dartvision.config

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

class AppConfigTest {

    @Test
    fun `Release speichert und misst nichts`() {
        val c = AppConfig.forBuild("release", "0.2.0")
        assertFalse(c.storeSessions)
        assertFalse(c.measurePerformance)
        assertTrue(c.autoStartGame)
        assertFalse(c.developerTools)
        assertEquals("0.2.0", c.versionLabel)
    }

    @Test
    fun `Debug und internal speichern und messen`() {
        for (build in listOf("debug", "internal")) {
            val c = AppConfig.forBuild(build, "0.2.0")
            assertTrue(c.storeSessions)
            assertTrue(c.measurePerformance)
            assertFalse(c.autoStartGame)
            assertTrue(c.developerTools)
            assertEquals("0.2.0 ($build)", c.versionLabel)
        }
    }

    @Test
    fun `unbekannter Build verhaelt sich wie Release`() {
        assertFalse(AppConfig.forBuild("benchmark", "1").storeSessions)
    }

    @Test
    fun `Backend ist in jedem Build aus und unabhaengig vom Build einschaltbar`() {
        for (build in listOf("debug", "internal", "release")) {
            val c = AppConfig.forBuild(build, "1")
            assertFalse(c.backend.enabled)
            assertFalse(c.backend.realtimeEnabled)
            assertTrue(c.copy(backend = BackendConfig(enabled = true, baseUrl = "https://beispiel.test")).backend.enabled)
        }
    }

    @Test
    fun `unvollstaendige Backend-Einstellungen werden abgelehnt`() {
        assertThrows(IllegalArgumentException::class.java) { BackendConfig(enabled = true) }
        assertThrows(IllegalArgumentException::class.java) { BackendConfig(realtimeEnabled = true) }
    }
}
