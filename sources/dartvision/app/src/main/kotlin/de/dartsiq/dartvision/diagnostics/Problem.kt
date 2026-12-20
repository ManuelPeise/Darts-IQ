package de.dartsiq.dartvision.diagnostics

/** Störungen mit festem Text für Spieler. Technische Einzelheiten stehen nur im Protokoll ([AppLog]). */
enum class Problem(
    val playerText: String,
    /** Ohne Kamerabild geht nichts: Es wird nicht gezählt, danach muss neu kalibriert werden. */
    val blocksCamera: Boolean = false,
) {
    CAMERA_LOST("Die Kamera liefert kein Bild. Die App verbindet sie von selbst neu.", blocksCamera = true),
    CAMERA_IN_USE("Eine andere App benutzt gerade die Kamera. Bitte dort schließen, dann geht es von selbst weiter.", blocksCamera = true),
    CAMERA_DARK("Das Kamerabild ist dunkel. Ist das Licht aus oder der Kamerazugriff gesperrt?", blocksCamera = true),
    CAPTURE_FAILED("Das Foto hat nicht geklappt. Die App versucht es gleich noch einmal."),
    STORAGE_FAILED("Fotos konnten nicht gespeichert werden. Ist der Speicher voll?"),
    STORAGE_LOW("Der Speicher ist fast voll: Fotos werden nicht mehr gesichert. Gezählt wird normal weiter."),
    MODEL_MISSING("Das Erkennungsmodell fehlt. Alle Würfe sind nur geschätzt, bitte prüfen."),
    OUT_OF_MEMORY("Zu wenig Arbeitsspeicher: Der letzte Dart zählt nicht. Bitte andere Apps schließen."),
    THROW_FAILED("Der letzte Dart konnte nicht ausgewertet werden und zählt nicht."),
}
