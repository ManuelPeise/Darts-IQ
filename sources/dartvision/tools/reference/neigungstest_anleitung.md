# Neigungstest – Wiederholungsmessung für die Spitzenkorrektur

Stand 18.12.2026. Gehört zu `corner_darts_tilt2_vorlage.csv` und `corner_eval.py`.
Die App bleibt unverändert, gemessen wird nur.

## Ziel

Bei geraden Darts verringert die Korrektur den Fehler zuverlässig (16 von 16 Darts). Bei geneigten Darts lag sie
teils daneben. Geprüft wird, ob die **Neigung zur Kamera hin oder von ihr weg** die Ursache ist. Aus einem einzelnen
Kamerabild ist diese Neigung nicht messbar.

## Richtungen: was „links/rechts“ hier bedeutet

Die Kamera steht seitlich der Scheibe. Deshalb gilt:

| Kategorie | Kamera rechts: Flight zeigt nach | Kamera links: Flight zeigt nach |
|---|---|---|
| zur Kamera hin | **rechts** | **links** |
| von der Kamera weg | **links** | **rechts** |
| seitlich (quer zur Blickrichtung der Kamera) | **oben** oder **unten** | **oben** oder **unten** |

„Seitlich links/rechts“ fällt bei einer seitlich stehenden Kamera also mit „zur Kamera hin / von ihr weg“ zusammen.
Echt seitlich aus Sicht der Kamera ist **oben/unten**. Deshalb stehen in der Tabelle `seitlich oben` und
`seitlich unten`.

## Stärke der Neigung (keine Gradzahlen)

| Stärke | Anhaltspunkt |
|---|---|
| gerade | Dart steht senkrecht zur Scheibe |
| leicht | Flight steht **1–2 cm** neben der Stelle, an der er bei geradem Dart wäre |
| deutlich | Flight steht **3–5 cm** daneben |

Ein Stück Pappe mit Strichen bei 2 und 4 cm hilft beim Abschätzen. Genauigkeit ist nicht nötig: Die tatsächliche
Neigung wird über das Referenzfoto bestimmt.

## Ecken

Jeder Dart steckt in einer Ecke: Die Spitze berührt **am Sisal** einen Ringdraht und einen Sektordraht (Spalten
`draht_ring`, `ringseite`, `draht_sektor`, Klartext in `hinweis`). Die Ecken sind so gewählt, dass der Flight
**immer vom berührten Draht weg oder parallel dazu** zeigt. Bitte nicht zum Draht hin neigen. Sonst berührt der Stahl den
Draht oberhalb des Sisals, und die Referenz stimmt nicht mehr.

## Vorbereitung (einmal)

1. **Vorhang zu, nur Kunstlicht.** Während der ganzen Messung nichts am Licht ändern.
2. Zweites Handy oder Kamera für die Referenzfotos bereitlegen (nicht das DartVision-Handy).
3. Vorlage kopieren: `corner_darts_tilt2_vorlage.csv` → `corner_darts_tilt2_<datum>.csv`, in Excel öffnen.
4. Bedienung der App nur über die Bildschirmspiegelung, das Stativ-Handy nicht berühren.

## Ablauf je Seite (verbindlich)

1. Kamera aufstellen (zuerst **rechts**). App starten, leere Scheibe abwarten, bis die App kalibriert hat.
   **Ab jetzt Kamera und Stativ nicht mehr bewegen.**
2. Für jede Zeile, **streng in der Reihenfolge 1–15**:
   1. Dart in die Ecke laut `hinweis` stecken, mit Richtung und Stärke laut `flight_zeigt_nach` und `staerke`.
   2. Hände aus dem Bild. **Warten, bis die App ein Foto aufgenommen hat** (Bildzähler in der App erhöht sich).
   3. **Referenzfoto** mit dem zweiten Handy (siehe unten). Den Dart dabei nicht berühren.
   4. In der Tabelle eintragen: `gesteckt_richtung` und `gesteckt_staerke`, wenn es anders wurde als geplant
      (sonst leer lassen), `referenzfoto` = Dateiname oder Nummer des Referenzfotos.
   5. **Dart vollständig ziehen.**
   6. Hände aus dem Bild. **Warten, bis die App ein Foto der leeren Scheibe aufgenommen hat.**
   7. Erst dann zur nächsten Zeile.
3. Nach Zeile 15 noch ein Foto der leeren Scheibe abwarten.
4. Kamera auf die **linke** Seite stellen und Schritt 1–3 mit den Zeilen „links“ wiederholen.
5. `adb pull /sdcard/Documents/DartVision .`, Referenzfotos nach `DartVision\referenz-<datum>\` kopieren,
   Excel als „CSV UTF-8“ speichern und schließen.

Wenn etwas schiefgeht (Dart rutscht, Foto fehlt, Spitze liegt nicht an): in `bemerkung` notieren und die Zeile
**sofort wiederholen** (ziehen, Leerbild, neu stecken). Nicht überspringen.

## Referenzfoto

Das Referenzfoto zeigt die Neigung von der Seite, an der sie sichtbar ist:

| Neigung | Referenzfoto |
|---|---|
| zur Kamera hin / von ihr weg (Flight nach links oder rechts) | **von oben**, Handy über der Scheibe, Blick senkrecht nach unten entlang der Scheibenfläche |
| seitlich oben / unten | **von der Seite**, Handy neben der Scheibe, Blick waagerecht entlang der Scheibenfläche |
| gerade | von oben |

Die Scheibenfläche soll auf dem Foto als Linie erscheinen, der Dart möglichst vollständig sichtbar sein.
Daraus wird der Winkel zwischen Dart und Scheibe bestimmt. Dein Handy darf dabei ins Bild der App ragen.
Ein zusätzliches App-Foto ist kein Problem, solange danach wie beschrieben gezogen und das Leerbild abgewartet wird.

## Auswertung

```powershell
tools\ml\.venv\Scripts\python.exe tools\reference\corner_eval.py --cases tools\reference\corner_darts_tilt2_<datum>.csv --out corner_tilt2
```

Ausgegeben wird, je Dart und zusammengefasst je Seite, je Sektor, je Richtung (mit und ohne Stärke):
- **Fehler vor der Korrektur (roh)** und **nach der Korrektur (korr)**: Median und größter Fehler
- **entlang der Dartachse** und **quer zur Dartachse**, jeweils getrennt
- der aus den Daten geschätzte Spitzenradius (nur protokolliert; die Korrektur rechnet fest mit 1,0 mm)

Das Erfolgskriterium steht unverändert im Skript (festgelegt vor der ersten Neigungsmessung):
je Sektor und Seite mindestens 40 % und 0,3 mm besser; kein Dart mehr als 0,3 mm schlechter;
je Richtung und Seite kein Versatz entlang der Achse über 0,4 mm.

Die Sitzungen bitte vorher in `tools\groundtruth\sessions.csv` als `test` eintragen.
