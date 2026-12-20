# DartMetrics-Vision (Android)

Name der App; Package (`de.dartsiq.dartvision`), Ordner und Ablage heißen weiter DartVision.

| Build | Installieren | Zweck | Fotos und Protokolle |
|---|---|---|---|
| `internal` | `.\gradlew.bat installInternal` | Messen, Trainingsbilder sammeln (schnell wie Release) | ja |
| `release` | `.\gradlew.bat installRelease` | Spielbetrieb | nein |
| `debug` | `.\gradlew.bat installDebug` | Entwickeln, deutlich langsamer | ja |

`internal` hat eine eigene App-Kennung und liegt neben den anderen; `debug` und `release` ersetzen sich gegenseitig.
Was ein Build kann, steht zentral in `config/AppConfig.kt`.

Automatische Dart-Erkennung mit einer Smartphone-Kamera, klassische Bildverarbeitung, alles lokal.
Eigenständig lauffähig, optional mit einem Board in Darts-IQ gekoppelt. Branch: `experimental/#02-throw-detection-android`.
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

Kalibrierung läuft inzwischen automatisch (Sperren, Kalibrieren, bei Kameraversatz neu) und wird gespeichert.

## Stand: Phase 3 – Wurferkennung in der App

- Nach jedem **Auto-Foto** wertet die App den Wurf aus (`ThrowController`): Bild vorher → nachher, dazu das Leerbild der Runde
  (Kalibrierfoto bzw. letztes als leer erkanntes Foto).
- Kette in `:vision` (`ThrowEvaluator`, Umsetzung von `tools/detect_reference.py`): Dart mit zwei Verfahren suchen
  („größte Veränderung“ und „nur Neues gegenüber dem Leerbild“), Achse aus Kameralage + schlankem Ende (PCA),
  Spitze per **Modell** (`assets/tip_net.onnx`, ONNX Runtime) und Gegenprüfung mit der klassischen Spitzenverfolgung,
  Drähte im Bild vorher messen, Feld und Status. **BESTÄTIGT** nur, wenn alles zusammenpasst, sonst **GESCHÄTZT** mit Auswahl.
- Anzeige oben: Würfe der Runde, Feld groß. GESCHÄTZT → richtiges Feld antippen. Jedes Feld lässt sich über
  „Anderes Feld …“ (oder Tippen auf das große Feld) korrigieren. Darunter das verwendete Dart-Set wählen.
- Alles landet in `Documents/DartVision/<Sitzung>/throws.csv` (erkanntes Feld, Status, Auswahl, Korrektur, Spitze, Achse).
- Kotlin und Python stimmen überein (Vergleich `tools/parity/`, Stand 15.12.2026): 111/111 Würfe mit gleichem Feld,
  Status und Auswahl; Spitzen im Median 0,01 px gleich (Ausnahme: 6 Würfe mit unsicherem Modell, dort ohnehin GESCHÄTZT).

Nach einer Sitzung (Bilder mit `adb pull` holen):

```powershell
python tools\import_app_session.py DartVision\<Sitzung>
# -> tools\groundtruth\<Sitzung>.csv (Prüfdatei) und tools\groundtruth\cvat\<Sitzung>_vorlage.zip
```

Die Vorlage in CVAT beim neuen Task über **Actions → Upload annotations → CVAT 1.1** einspielen: Spitzen und Achsen sind
vorgesetzt, nur Fehler verschieben, verdeckte Darts markieren und exportieren wie gewohnt.

Neues Modell in die App übernehmen: `tools\ml\.venv\Scripts\python.exe tools\ml\export_app_model.py` (neuestes Modell),
danach App neu bauen.

## Leistungsmessung

Jede Sitzung enthält neben `timing.csv` (Zeiten je Wurf) zwei weitere Protokolle:

- `perf_events.csv`: App-Version, Build-Art, Modell, Meilensteine des App-Starts, Dauer jeder Kalibrierung
- `perf_samples.csv`: alle 10 s CPU, Speicher, Temperatur, Akku, Analyse-Frames und UI-Reaktion

```powershell
python tools\reference\timing_report.py DartVision\<Sitzung>
python tools\reference\perf_report.py DartVision\<Sitzung>
```

Zum Messen den Build `internal` verwenden: Release misst nicht, Debug-Builds rechnen deutlich langsamer.
Für einen Kaltstart die App vorher ganz schließen; die Abfrage der Kameraberechtigung verfälscht die Startzeit.

## Störungen und Diagnose

- Meldungen für Spieler stehen mit festem Text in `diagnostics/Problem.kt`, technische Einzelheiten nur im Protokoll.
- Liefert die Kamera 5 s kein Bild, verbindet die App sie neu (Abstände 5, 10, 20, dann 30 s). Danach wird neu kalibriert.
- Weicht die Helligkeit 5 s lang um mehr als 20 % vom Stand beim Sperren ab (`ExposureWatch`), passt die App Belichtung und Weißabgleich an,
  sobald die Scheibe leer ist. Das dauert rund 2 s, Fokus und Kalibrierung bleiben (`photo_check.csv`: „belichtung“). Fotos verschiedener
  Belichtung gleicht `ExposureMatch` vor dem Vergleich an.
- Unter 3 GB freiem Speicher speichert die App keine Fotos mehr und weist darauf hin, gezählt wird weiter. Fotos früherer Sitzungen lassen
  sich unter „Einrichten“ löschen (nach Rückfrage, Protokolle bleiben).
- Protokoll in jedem Build: `log/app.log` und `log/app.1.log` im App-Speicher, zusammen rund 1 MB, ohne Bilder, auch Abstürze.
- **Diagnose teilen** (Startbildschirm, Einrichten, Pause) legt eine ZIP-Datei unter `Download/DartMetrics-Vision` ab.
- Tokens und Verbindungscodes dürfen nie ins Protokoll.

Im laufenden Spiel dunkelt das Display nach 10 s ohne Berührung ab, Antippen macht es wieder hell (`DisplayConfig`).

## Anbindung an Darts-IQ

Ohne Kopplung arbeitet die App rein lokal und baut keine Verbindung auf. Mit „Koppeln“ und dem QR-Code vom Board
(Darts-IQ → Board → „Kamera koppeln“) wird sie zum Sensor: `connection/BoardConnection` meldet alle 5 s den Zustand und sendet
Darts und das Ende der Aufnahme einzeln und der Reihe nach. Gezählt und korrigiert wird nur am Board.
Die App zeigt Spielstand und Scheibe (`Sensor/Game`) und wechselt von selbst dorthin, wenn am Board ein Kamera-Spiel beginnt. Jeder Dart geht mit seiner Lage raus, umgerechnet auf Normmaße (`BoardProfile.toNominal`).
Unsichere Würfe und „Miss“ prüft `BoardChange` nach: Ist das Bild nur gewandert, ist es kein Wurf (`photo_check.csv`: „versatz“).
Schlägt ein Dart während der Aufnahme ein, folgt ein zweites Foto desselben Darts; es zählt nicht („nachgeschwungen“).

Stecken in einem Foto zwei neue Darts, meldet die App beide, den zweiten immer als geschätzt (`ThrowEvaluator.second`, in
`throws.csv` zwei Zeilen mit demselben Bild). Im Zweifel bleibt es bei einem, das Board fragt dann nach.
Bewegt sich die Kamera mitten in der Aufnahme, rechnet `FrameAlign` die älteren Fotos um; das Kalibrierfoto holt einen
verpassten Dart nach (`ThrowController.catchUp`). Bei einer kleinen Scheibe im Bild (unter 3,6 px/mm) schrumpfen die
Pixelgrenzen mit (`BoardScale`).

„Darts werden gezogen“ endet, sobald die Scheibe leer ist; das prüft auch das ganze Foto gegen das Leerbild („leer_foto“). Wurde
nichts gezogen oder fiel nur ein Dart heraus, geht es nach 4 s Ruhe weiter, solange noch Würfe fehlen. Dauert es länger als 7 s,
meldet die App `WaitingForEmpty` und das Board bietet „Scheibe ist leer“ an (`Sensor/EmptyBoard`).

Die Ansagen kommen
als fertiger Text aus dem Backend (`audio/ScoreCaller`), der Browser schweigt dann; Korrekturen kommen
zurück und landen in `throws.csv`. Netzausfälle halten die Erkennung nicht auf, offene Darts werden nachgesendet.
Unverschlüsselte Server (`http://`) erlauben nur `debug` und `internal`.
Jeder Wurf hat schon eine feste Kennung (`throw_id` in `throws.csv`), die auch bei Korrekturen gleich bleibt.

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

- Die App wurde nicht in dieser Umgebung gebaut; `:geometry` und `:vision` sind mit kotlinc übersetzt und gegen Python geprüft.
- Auswertung je Wurf auf dem PC ca. 1 s (ganzes Bild); auf dem S24 noch zu messen (Anzeige in Sekunden je Wurf).
- Die Metadaten (Belichtung, ISO, Fokus) stammen aus dem Vorschau-Stream direkt vor und nach der Aufnahme, nicht aus dem Foto selbst.
- Ob die Camera2-Sperre auch für die Fotoaufnahme greift, hängt von CameraX und dem Gerät ab – mit Schritt 4 prüfen.
- Zoom ist auf 1×–1,3× begrenzt: unter 1× wäre Ultraweitwinkel, ab 2×/3× Sensor-Ausschnitt bzw. Telekamera (andere Optik, eigene Kalibrierung).
- Hochformat fest eingestellt; die Bildorientierung steht im EXIF-Tag des JPEG.
- `HIGHEST_AVAILABLE` liefert auf dem S24 voraussichtlich 12 MP (Pixel-Binning), nicht 50 MP.
