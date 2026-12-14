# DartVision (Android)

Automatische Dart-Erkennung mit einer Smartphone-Kamera, klassische Bildverarbeitung, alles lokal.
Unabhängig von der Darts-IQ-Web-Anwendung. Branch: `experimental/#02-throw-detection-android`.
Der Vorgänger-Prototyp ist unter dem Tag `archive/throw-detection-v10` archiviert.

## Stand: Phase 1 – Kamera-Grundlage

- CameraX: Vorschau, Analyse-Stream (640×480, Helligkeit und Bewegung), Aufnahme in höchster verfügbarer Auflösung
- Belichtung, Weißabgleich und Fokus sperrbar (Camera2-Interop), Videostabilisierung aus
- Zoom fest auf 1× (Hauptkamera), höchstens 1,3× einstellbar, wird gespeichert
- Einzel- und Serienaufnahme (alle 700 ms) mit Metadaten als JSON neben dem Bild
- Ablage: `Documents/DartVision/<Sitzung>/img_0001.jpg` + `img_0001.json`

## Stand: Phase 2 – Kalibrierung (in Arbeit)

- Module: `:geometry` (Maße, Homographie, robuste Anpassung), `:vision` (Kalibrierung in reinem Kotlin), App (Grobsuche mit OpenCV, Knopf „Kalibrieren“)
- Ablauf: Grobsuche der Ringe → Bandmitten Triple/Double, Outer Bull und Drähte messen → robuste Anpassung →
  Triple-Lage der Scheibe mitmessen (Maßstab = Double-Bandmitte 166 mm) → Lage der 20 über Farbreihenfolge und Lagesensor (`upInImage`)
- Python-Referenz: `tools/calibrate_reference.py <bild.jpg> --out <ordner>` (zeichnet das Ergebnis ein); Kotlin stimmt auf echten Bildern auf < 0,1 mm überein
- Testen auf dem Gerät: Scheibe ins Bild, **Sperren**, **Kalibrieren** → Vorschau mit eingezeichneten Ringen/Drähten und Fehlerwerten; Foto + JSON als `calib_xxxx`

Noch nicht enthalten: Speichern/Laden der Kalibrierung, Erkennung, Scoring (Phasen 2–4).

## Voraussetzungen

- Android Studio (aktuelle Version mit Unterstützung für AGP 9.3), JDK 17 oder neuer (in Android Studio enthalten)
- Android SDK Platform 36
- Samsung Galaxy S24 mit aktiviertem Entwicklermodus und USB- oder Wireless-Debugging

## Öffnen und starten

1. Android Studio → **File → Open** → Ordner `sources/dartvision` wählen (nicht das Repo-Wurzelverzeichnis).
2. Gradle-Sync abwarten. `local.properties` mit dem SDK-Pfad legt Android Studio selbst an.
3. Smartphone verbinden: Einstellungen → Entwickleroptionen → Wireless-Debugging → „Gerät mit Kopplungscode koppeln“,
   in Android Studio unter **Device Manager → Pair Devices Using Wi-Fi** koppeln.
4. Oben das S24 als Gerät wählen, Konfiguration `app`, **Run** (▶).
5. Beim ersten Start die Kameraberechtigung erteilen.

Kommandozeile (aus `sources/dartvision`):

```powershell
.\gradlew.bat assembleDebug          # APK bauen
.\gradlew.bat installDebug           # auf das verbundene Gerät installieren
.\gradlew.bat testDebugUnitTest :geometry:test :vision:test   # Unit-Tests
```

## Testen

1. Stativ aufstellen und so ausrichten, dass die ganze Scheibe bei 1× im Bild ist. Zoom nur wenn nötig leicht erhöhen.
2. Warten, bis „Bild ruhig“ angezeigt wird, dann **Sperren**. Die Anzeige wechselt auf „Gesperrt“, der Zoom-Regler ist gesperrt.
3. **Foto** auslösen. Unten erscheint der Dateiname, der Bildzähler steigt.
4. Licht an der Scheibe ändern (z. B. Hand vor die Leuchte): Bei gesperrter Kamera dürfen Belichtungszeit und ISO in der Statuszeile gleich bleiben.
5. **Serie starten** und eine Hand durchs Bild bewegen: Status wechselt auf „Bewegung“, alle 700 ms entsteht ein Bild. **Serie stoppen**.
6. Bilder holen: Smartphone per USB verbinden (Dateiübertragung), Ordner `Interner Speicher/Documents/DartVision/`.
   Oder: `adb pull /sdcard/Documents/DartVision .`

Zu prüfen und zurückzumelden:
- Auflösung der gespeicherten Bilder (erwartet ca. 4000×3000)
- ob Belichtung/ISO im JSON (`streamBefore`/`streamAfter`) bei gesperrter Kamera über eine Serie konstant bleiben
- Bewegungswerte im Status bei ruhigem Bild und bei Bewegung (für die spätere Schwelle)

## Bekannte Einschränkungen

- Code wurde nicht in dieser Umgebung kompiliert oder auf dem Gerät getestet.
- Die Metadaten (Belichtung, ISO, Fokus) stammen aus dem Vorschau-Stream direkt vor und nach der Aufnahme, nicht aus dem Foto selbst.
- Ob die Camera2-Sperre auch für die Fotoaufnahme greift, hängt von CameraX und dem Gerät ab – mit Schritt 4 prüfen.
- Zoom ist auf 1×–1,3× begrenzt: unter 1× wäre Ultraweitwinkel, ab 2×/3× Sensor-Ausschnitt bzw. Telekamera (andere Optik, eigene Kalibrierung).
- Hochformat fest eingestellt; die Bildorientierung steht im EXIF-Tag des JPEG.
- `HIGHEST_AVAILABLE` liefert auf dem S24 voraussichtlich 12 MP (Pixel-Binning), nicht 50 MP.
