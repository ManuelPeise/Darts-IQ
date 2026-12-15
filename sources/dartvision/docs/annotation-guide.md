# Anleitung: Dartspitzen in CVAT markieren

Ziel: Für jedes Testbild die genaue Lage **jeder Dartspitze** festhalten. Daraus entsteht eine Ground Truth in
Millimetern, mit der die Erkennung vermessen wird (und später ggf. ein Modell trainiert).

Gilt für CVAT v2.86 (lokal, `scripts/cvat/cvat.ps1`). Bezeichnungen in CVAT sind englisch.

---

## 1. Das Wichtigste in drei Sätzen

1. Markiert wird der **Eintrittspunkt**: die Stelle, an der die **Stahlspitze die Scheibenoberfläche berührt** –
   nicht das Ende des Barrels, nicht der Schatten.
2. **Jede** sichtbare Spitze in **jedem** Bild bekommt einen Punkt (auch Darts aus früheren Würfen der Runde).
3. Leerbilder bleiben leer.

---

## 2. Einmalig: Projekt und Aufgabe anlegen

### Projekt

1. *Projects* → **+** → *Create a new project*, Name: `DartVision`.
2. Bei *Labels* auf **Raw** umschalten, Inhalt ersetzen durch:

```json
[
  {
    "name": "tip",
    "type": "points",
    "attributes": [
      {"name": "visibility", "mutable": true, "input_type": "select",
       "default_value": "sichtbar", "values": ["sichtbar", "teilweise", "verdeckt"]},
      {"name": "dart_set", "mutable": false, "input_type": "select",
       "default_value": "rot", "values": ["rot", "blau-gelb", "silber-rot", "unbekannt"]}
    ]
  },
  {
    "name": "axis",
    "type": "polyline",
    "attributes": []
  }
]
```

3. *Done* → *Submit & Open*.

### Aufgabe (eine pro Sitzung)

1. Im Projekt: **+** → *Create a new task*, Name = Sitzungsname, z. B. `20261214-140322`.
2. *Select files* → Reiter **Connected file share** → Sitzungsordner öffnen.
3. **Nur die `img_*.jpg`** ankreuzen. Nicht die `.json`, nicht die `calib_*.jpg`.
4. *Advanced configuration*: **Sort by: Lexicographical** (Reihenfolge nach Bildnummer ist wichtig).
5. *Submit & Open* → Job öffnen.

---

## 3. Bedienung in Kürze

| Aktion | So geht's |
|---|---|
| Zoomen | Mausrad (an der Mausposition) |
| Verschieben | Mittlere Maustaste ziehen, oder Leertaste + linke Maustaste |
| Nächstes / vorheriges Bild | **F** / **D** |
| Punkt setzen | linke Werkzeugleiste: **Draw new points** → Label `tip`, *Number of points* `1` → **Track** (empfohlen) oder **Shape** → Klick auf die Spitze |
| Gleiches Werkzeug nochmal | **N** |
| Punkt verschieben | Punkt anklicken und ziehen |
| Attribute ändern | rechte Seitenleiste *Objects* → Objekt aufklappen |
| Track ab diesem Bild ausblenden (Dart gezogen) | Objekt auswählen → **O** (*outside*) |
| Speichern | **Strg + S** (regelmäßig!) |

**Track oder Shape?** Ein *Track* läuft automatisch in die folgenden Bilder mit. Ein steckender Dart muss dann nur
einmal markiert werden – in jedem weiteren Bild nur kurz prüfen. Nach dem Ziehen den Track auf *outside* (**O**)
stellen. *Shape* gilt nur für ein Bild (einfacher, aber mehr Klicks).

---

## 4. Ablauf pro Runde

Eine Runde = Leerbild → Wurf 1 → Wurf 2 → Wurf 3 → (Ziehen) → nächstes Leerbild.

1. **Leerbild:** nichts markieren. Prüfen, dass kein Track mehr sichtbar ist (sonst *outside*, **O**).
2. **Wurf 1:** neuen Track `tip` auf die Spitze setzen, `dart_set` wählen, `visibility` prüfen.
3. **Wurf 2:** Track von Wurf 1 prüfen (sitzt er noch genau? Der neue Dart kann ihn angestoßen haben – dann
   Punkt nachziehen, das legt automatisch ein neues Schlüsselbild an). Neuen Track für Dart 2 setzen.
4. **Wurf 3:** wie Wurf 2.
5. **Nächstes Leerbild:** alle drei Tracks auf *outside* stellen.
6. **Strg + S**.

---

## 5. Wohin genau mit dem Punkt?

**Immer stark vergrößern** (mindestens so, dass die Stahlspitze mehrere Bildschirm-Millimeter breit ist).

| Situation | Punkt |
|---|---|
| Spitze gut sichtbar | auf die **Mitte der Spitze, genau am Ende**, wo sie die Scheibe berührt |
| Spitze wirft einen Schatten | ans Ende der **Spitze**, nicht des Schattens (Schatten ist weicher, breiter, meist seitlich versetzt) |
| Spitze kreuzt im Bild einen Draht oder Ring | weiter bis zum tatsächlichen Ende verfolgen – im Bild überquert die Spitze oft Felder, in denen sie nicht steckt |
| Spitze endet direkt an einem Draht | so genau wie möglich auf das Ende; das Feld entscheidet sich später aus der Lage, nicht aus deinem Eindruck |
| Dunkle Spitze auf schwarzem Segment | Kontrast suchen (Kanten, Glanzlicht); im Zweifel `visibility = teilweise` |
| Ende hinter einem anderen Dart / Flight, Lage aber gut abschätzbar | geschätzte Stelle, `visibility = teilweise` |
| Spitze komplett verdeckt, Lage nur grob vermutbar | geschätzte Stelle, `visibility = verdeckt` |
| Dart steckt, Spitze überhaupt nicht einschätzbar | **keinen Punkt** setzen |
| Dart steckt im Surround (außerhalb der Scheibe) | normal markieren (wird als Miss gewertet) |
| Abpraller / Dart liegt am Boden | **keinen Punkt** |
| Dart wurde angestoßen und hat sich bewegt | Punkt in diesem Bild an die **neue** Lage ziehen |

**Nicht** markieren: Barrel-Ende, Flight, Schaft, Spiegelungen, alte Einstichlöcher.

---

## 6. Attribute

**`visibility`** – wie sicher ist die Lage?

- `sichtbar`: Ende der Spitze klar zu sehen, Punkt auf ±1 Pixel genau
- `teilweise`: Ende schwer zu sehen oder knapp verdeckt, Lage auf wenige Pixel abschätzbar
- `verdeckt`: Ende nicht zu sehen, Lage nur aus Dart-Lage geschätzt

**`dart_set`** – welcher Dart-Satz (bleibt für den Track gleich):

- `rot` – rote Flights, rotes Barrel, dunkle Spitze
- `blau-gelb` – blau-gelbe Flights, angeschliffene helle Spitze
- `silber-rot` – silbernes Barrel mit rotem Ring
- `unbekannt` – nicht zuordenbar

Kommen weitere Dart-Sätze dazu, im Projekt unter *Labels* einen Wert ergänzen (nicht umbenennen).

---

## 7. Optional: Achse (`axis`)

Linie mit **zwei Punkten** über den ganzen Dart, Werkzeug *Draw new polyline*, *Number of points* `2`:

1. **erster Punkt = Spitze** (dieselbe Stelle wie der `tip`-Punkt)
2. **zweiter Punkt = hinteres Ende des Flights**

Die Reihenfolge ist wichtig (CVAT zeigt sie als Pfeil in der Linie: er zeigt von der Spitze weg).
Die lange Linie über den ganzen Dart ergibt eine genauere Richtung als nur das Stück bis zum Barrel.

---

## 8. Kontrolle vor dem Export

- [ ] Jedes Bild mit Darts: Anzahl Punkte = Anzahl steckender Darts (abzüglich nicht einschätzbarer)
- [ ] Leerbilder ohne Punkte
- [ ] Nach angestoßenen Darts die Punkte nachgezogen
- [ ] `dart_set` bei allen Tracks gesetzt
- [ ] **Strg + S**

## 9. Export

*Tasks* → Aufgabe → *Actions* → **Export task dataset** → Format **CVAT for images 1.1**, *Save images* **aus** →
Zip-Datei ablegen unter `sources/dartvision/tools/groundtruth/cvat/<sitzung>.zip`.

---

## 10. Zeitbedarf

Mit Tracks grob 20–40 Sekunden pro Wurfbild. Probelauf (23 Bilder): ca. 10–15 Minuten.
