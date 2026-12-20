package de.dartsiq.dartvision.config

/**
 * Einzige Stelle, die den Build-Typ kennt. Alle anderen Klassen bekommen nur die Einstellungen.
 */
data class AppConfig(
    /** Build-Typ und Version, nur für Anzeige und Protokoll. */
    val buildName: String,
    val versionName: String,
    /** Nach gültiger Kalibrierung ohne Antippen ins Spiel. */
    val autoStartGame: Boolean,
    /** Einrichten-Bildschirm mit Messwerten und Steuerung der Kamera. */
    val developerTools: Boolean,
    /** Fotos, Metadaten und Protokolle je Sitzung unter Documents/DartVision speichern (Trainingsdaten). */
    val storeSessions: Boolean,
    /** CPU, Speicher, Temperatur und UI-Reaktion laufend messen; die Werte landen in der Sitzung. */
    val measurePerformance: Boolean,
    /**
     * Unverschlüsselte Verbindung zum Board erlauben (Heimnetz ohne HTTPS). Android sperrt sie zusätzlich im Manifest
     * (allowHttp in app/build.gradle.kts).
     */
    val allowHttp: Boolean,
    val capture: CaptureConfig = CaptureConfig(),
    val timing: TimingConfig = TimingConfig(),
    val display: DisplayConfig = DisplayConfig(),
) {
    init {
        require(!measurePerformance || storeSessions) { "Messwerte brauchen eine gespeicherte Sitzung" }
    }

    /** Für die Anzeige, z. B. „0.2.0 (internal)“; im Release nur die Version. */
    val versionLabel: String get() = if (buildName == RELEASE) versionName else "$versionName ($buildName)"

    companion object {
        const val RELEASE = "release"
        private val DEVELOPER_BUILDS = setOf("debug", "internal")

        /** Unbekannte Build-Typen verhalten sich wie Release: lieber nichts speichern. */
        fun forBuild(buildType: String, versionName: String): AppConfig {
            val developer = buildType in DEVELOPER_BUILDS
            return AppConfig(
                buildName = buildType,
                versionName = versionName,
                autoStartGame = !developer,
                developerTools = developer,
                storeSessions = developer,
                measurePerformance = developer,
                allowHttp = developer,
            )
        }
    }
}

/** Kamera-Einstellungen, die sich zum Vergleich umschalten lassen. */
data class CaptureConfig(
    /**
     * false: CAPTURE_MODE_MAXIMIZE_QUALITY. Damit wartet CameraX vor jedem Foto bis zu 1 s auf Belichtung, Fokus und
     * Weißabgleich; gesperrte Werte (LOCKED) zählen dort nicht als eingeschwungen. Wir sperren sie immer, das Warten
     * bringt also nichts. true: MINIMIZE_LATENCY ohne dieses Warten, JPEG-Qualität weiterhin 100.
     */
    val skipConvergenceWait: Boolean = true,
)

/** Zeiten des Ablaufs. Grenzwerte der Erkennung bleiben in DetectionParams (mit der Python-Referenz abgeglichen). */
data class TimingConfig(
    /** Ruhezeit vor dem Auto-Foto. 18.12.: 1200 → 600 ms, Nachkontrolle in stability.csv. */
    val autoCaptureStillMs: Long = 600,
    /** Pause nach einer fehlgeschlagenen Kalibrierung bis zum nächsten Versuch. */
    val calibrationRetryMs: Long = 10_000,
    /** Abstand der Prüfungen, ob sich die Kamera bewegt hat. */
    val shiftCheckMs: Long = 2000,
)

/** Abdunkeln des Displays im laufenden Spiel. */
data class DisplayConfig(
    /** Anteil der am Gerät eingestellten Helligkeit. */
    val dimFactor: Float = 0.3f,
    /** Untergrenze (0–1), damit die Anzeige lesbar bleibt. */
    val minBrightness: Float = 0.01f,
    /** Zeit ohne Berührung bis zum Abdunkeln. */
    val dimAfterMs: Long = 10_000,
)
