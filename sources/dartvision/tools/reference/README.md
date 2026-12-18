# Referenzmessungen (Schritt A2)

Ziel: die Genauigkeit der **gesamten Messkette** unabhängig von der Spitzen-KI prüfen.
`tools/compare_pipeline.py` vergleicht Erkennung und Markierung über *dieselbe* Kalibrierung. Kalibrierfehler und
systematische Fehler der Markierung sind dort unsichtbar. Die drei Messungen hier schließen diese Lücke.

| Messung | prüft | Werkzeug |
|---|---|---|
| 1. Zweitmarkierung | Genauigkeit der CVAT-Markierungen (Untergrenze jedes messbaren Fehlers) | `relabel.py` |
| 2. Drahtkreuzungen | lokale Restfehler der Kalibrierung (Verzeichnung, verzogene Scheibe) | `wire_crossings.py` |
| 3. Messschieber | absoluter Maßstab der Scheibe und echte Lage von Darts | Vorlagen `caliper_*.csv` |

## Sichtbares Ende der Spitze ≠ Eintrittspunkt

Stand des Codes (17.12.2026): Beide Punkte werden **gleich behandelt**.
- CVAT-Label `tip` ist ein Klick auf das sichtbare Ende der Stahlspitze. Eine Unterscheidung gibt es nicht.
- `build_dataset.py` zentriert den Trainingsausschnitt auf diesen Klick, das Modell lernt also das sichtbare Ende.
- `ThrowClassifier.classify` (Kotlin) und `classify` (Python) bilden die Spitze direkt über die Homographie auf
  die Scheibe ab. Ein Durchmesser der Spitze kommt nirgends vor.

Geometrie: Die Stahlspitze ist ein Zylinder mit Durchmesser d (typisch 2–2,4 mm), der fast senkrecht im Sisal
steckt. Bei schräger Kamera endet ihr Umriss im Bild an einer **Kante** des Zylinders, nicht
in seiner Mitte. Das sichtbare Ende liegt daher um etwa **d/2 ≈ 1 mm** vom Eintrittsmittelpunkt entfernt, und zwar
in Achsrichtung vom Dartkörper weg (gemessen 18.12.: -1,1 mm, siehe corner_eval.py). Für die linke und die rechte Kamera zeigt dieser Versatz in **entgegengesetzte Richtungen**.
Er ist systematisch und taucht in `compare_pipeline.py` nicht auf, weil Markierung und Modell denselben Punkt
verwenden.

Prüfung: mit der Messschieber-Messung (unten). Bestätigt sie den Versatz, lässt er sich geometrisch korrigieren:
über die Kameralage (`CameraPose`) und den gemessenen Spitzendurchmesser, je Seite. Das wäre ein eigener,
abschaltbarer Schritt mit Vorher/Nachher.

## 1. Zweitmarkierung (30 Spitzen)

```powershell
tools\ml\.venv\Scripts\python.exe tools\reference\relabel.py select
```
Kopiert 30 Bilder (15 rechts, 15 links, fester Zufall, nur `sichtbar`) nach `DartVision\relabel-<datum>\` und
schreibt `relabel_list.csv` dazu (Bild, Seite, Feld des neuen Darts).

In CVAT:
1. **Neue** Aufgabe anlegen, Bilder aus dem Share-Ordner `relabel-<datum>`. **Keine Vormarkierung einspielen.**
2. Label `tip` wie bisher (Attribute egal).
3. Je Bild nur den **neuen** Dart markieren (Feld laut Liste). Stark vergrößern (mindestens 800 %) und auf die
   **Mitte des Endes der sichtbaren Stahlspitze** klicken, also dort, wo der Stahl im Sisal verschwindet.
4. Möglichst nicht am selben Tag wie die Erstmarkierung und ohne die alten Markierungen anzusehen.
5. Export als **CVAT for images 1.1**.

```powershell
tools\ml\.venv\Scripts\python.exe tools\reference\relabel.py compare <export.zip>
```
Ergebnis in `prev\reference\relabel_compare.txt`:
- Abstand je Spitze in px und mm, zerlegt entlang und quer zur Dartachse, getrennt nach Seite.
- Lesart: Zwei unabhängige Markierungen streuen etwa √2-mal so stark wie eine einzelne. Liegt der Median des
  Abstands z. B. bei 0,4 mm, ist eine einzelne Markierung auf etwa 0,3 mm genau. Ein Modellfehler unterhalb davon ist
  nicht mehr messbar.
- Ein deutlicher Versatz *entlang* der Achse heißt: Die Erstmarkierung hatte ein anderes Ziel (z. B. vermutete
  Eintrittsstelle statt sichtbares Ende).

## 2. Drahtkreuzungen (Kalibrierung)

```powershell
tools\ml\.venv\Scripts\python.exe tools\reference\wire_crossings.py --tests
```
Misst im Kalibrierfoto jeder Prüfsitzung 80 Kreuzungen (20 Sektordrähte × Triple/Double innen/außen). Der Ringdraht
und der Sektordraht werden jeweils 2–6 mm neben der Kreuzung gemessen. Ausgegeben werden die Abweichung zur
Kalibrierung radial und tangential, je Ring, und der Zusammenhang mit dem Abstand zur Bildmitte (Hinweis auf
Linsenverzeichnung). Die Einzelwerte stehen in `prev\reference\wire_crossings\`.

Grenze: Die Kalibrierung hat dieselben Drähte zum Anpassen benutzt. Die Werte zeigen also, wo die Homographie die
Scheibe lokal schlecht beschreibt. Den absoluten Maßstab (Double-Bandmitte als 166 mm angenommen) zeigen sie nicht.

## 3. Messschieber

Benötigt: Messschieber (150 mm reicht), Maßband. Gemessen wird immer **Mitte zu Mitte**. Bei Drähten geht das am
einfachsten, indem man **von der gleichen Kante zur gleichen Kante** misst (z. B. Innenkante zu Innenkante).
Jeden Wert zweimal messen und beide eintragen.

### 3a. Maße der Scheibe (Maßstab), ohne Kamera

Vorlage `caliper_board_template.csv`. Je Maß **4 Richtungen**: entlang der Drähte 20|3, 6|11, 1-18|17-3 und
5-20|19-7 bzw. in den genannten Sektoren.

| Maß | Sollwert (Norm) | Wie |
|---|---|---|
| Breite Double-Band (Draht zu Draht) | ca. 8 mm | Innenkante zu Innenkante beider Ringdrähte, radial |
| Breite Triple-Band | ca. 8 mm | wie oben |
| Abstand Triple außen → Double innen | ca. 55 mm | gleiche Kante zu gleicher Kante, radial |
| Durchmesser Outer Bull (Draht) | 31,8 mm | quer über das Bull, gleiche Kanten |
| Durchmesser Inner Bull | 12,7 mm | wie oben |
| Durchmesser Double außen (Maßband) | 340 mm | quer über die Scheibe, 2 Richtungen |
| Drahtdicke | ca. 1–1,5 mm | einmal an 3 Stellen |
| Durchmesser der Stahlspitze am Sisal | ca. 2–2,4 mm | je Dart-Set einmal, kurz über dem Ende der Spitze |

Zusammen etwa 30 Werte. Daraus folgt, ob die Annahme „Double-Bandmitte = 166 mm“ und die gemessene
Triple-Bandmitte von 101,6 mm zu dieser Scheibe passen.

### 3b. Lage einzelner Darts (Messkette ganz)

Vorlage `caliper_darts_template.csv`. Ablauf **je Seite** (zuerst rechts, dann links), je **15 Darts**:

1. Kamera aufstellen, kalibrieren lassen, das Handy ab dann nicht mehr berühren (Bedienung über die Spiegelung).
2. Einen Dart **von Hand** an eine geplante Stelle stecken (Verteilung unten), Hand weg, Auto-Foto abwarten.
   Den Bildnamen notieren.
3. Mit dem Messschieber vom Dart zu den **zwei nächsten Drähten** messen: dem nächsten Sektordraht und dem nächsten
   Ringdraht (beim Bull: zum Bull-Ring). Gemessen wird jeweils das **Außenmaß über Stahlspitze (direkt am Sisal) und Draht**
   mit den äußeren Messschenkeln. Abzüglich halber Drahtdicke und halbem Spitzendurchmesser berechnet das Auswerteskript
   den Abstand Mitte zu Mitte. Jedes Maß zweimal messen.
4. Notieren, auf welcher Seite des Drahts der Dart steckt (z. B. „im 20, Draht 20|1“, „innerhalb Triple“).
5. Dart drinlassen oder ziehen, beides geht. Beim Ziehen gibt es ein Foto ohne Dart, das ist sogar gut.

Verteilung der 15 Darts je Seite:
- 5 nah an Ringdrähten (Triple und Double, 0,5–3 mm Abstand)
- 5 nah an Sektordrähten (0,5–3 mm)
- 3 frei im Single-Feld (Kontrolle)
- 2 nah am Bull
- verteilt über die ganze Scheibe, **auch auf der kamerafernen Seite**

Das sind 2 × 15 Darts × 2 Abstände × 2 Wiederholungen = 120 Werte, etwa 1–1,5 Stunden. Mit einem Messschieber
sind etwa 0,1–0,2 mm erreichbar, deutlich besser als der heutige Fehler von 0,5 mm.

Auswertung (nächster Schritt, nach den Messungen): Das Skript rechnet die gemessenen Abstände zusammen mit der
Sollgeometrie der Drähte in eine echte Lage in mm um und vergleicht sie mit (a) der Erkennung und (b) der
CVAT-Markierung desselben Bildes. Getrennt nach Seite und zerlegt entlang/quer zur Achse. Damit wird der
Versatz „sichtbares Ende ↔ Eintrittspunkt“ direkt sichtbar.
