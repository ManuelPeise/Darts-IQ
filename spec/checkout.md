# Checkout-Wege

Regelversion: **`checkout/1`** · Testfälle: [`cases/checkout-double-out.json`](cases/checkout-double-out.json), [`cases/checkout-master-out.json`](cases/checkout-master-out.json), [`cases/checkout-straight-out.json`](cases/checkout-straight-out.json)

Der `CheckoutAdvisor` schlägt zu einem Rest den Weg vor, mit dem ein Teilnehmer auschecken sollte. Er rechnet nur auf dem Server; die Oberfläche zeigt den Weg an (Checkout-Hinweis). Für die Wurfkodierung und die Out-Modi gilt [x01.md](x01.md).

Der Advisor ist ein **Hinweis für Menschen**. Er ist nicht die Zielwahl der Bots: Die Bots wählen ihre Ziele per dynamischer Programmierung über ihr eigenes Wurfmodell (`spec/bots.md`).

## 1. Eingabe und Ausgabe

```
BestRoute(rest, outMode, dartsLeft) → Weg | kein Finish
```

| Eingabe | Werte |
| --- | --- |
| `rest` | Rest des Teilnehmers, ≥ 1 |
| `outMode` | `straight`, `double`, `master` |
| `dartsLeft` | Verbleibende Darts der Aufnahme: 1, 2 oder 3 |

Ausgabe ist eine Liste von 1 bis `dartsLeft` Darts in Wurfreihenfolge oder „kein Finish“ (`null` in den Testfällen).

Die Engine fragt den Advisor nach jedem Dart für den Teilnehmer am Wurf ab, mit `dartsLeft = 3 − dartInVisit`. Ist der Teilnehmer nicht „in“ (Double- oder Master-In) oder das Match beendet, gibt es keinen Hinweis.

## 2. Gültiger Weg

Ein Weg ist gültig, wenn

1. er aus 1 bis `dartsLeft` gültigen Darts mit Wert > 0 besteht (kein `MISS`),
2. die Summe der Werte genau `rest` ist,
3. der letzte Dart die Out-Regel erfüllt (Double-Out: Double oder `D25`; Master-Out: Double, Triple oder `D25`; Straight-Out: jeder Dart).

Daraus folgt: Kein Dart vor dem letzten führt zu einem Bust, weil der Rest vor dem letzten Dart mindestens dessen Wert hat (≥ 2 bei Double- und Master-Out).

Gibt es keinen gültigen Weg, lautet das Ergebnis „kein Finish“. Das gilt z. B. für jeden Rest über 170 (Double-Out) bzw. über 180, für die „Bogey-Zahlen“ und für Reste, die mit den verbleibenden Darts nicht erreichbar sind (Abschnitt 5).

## 3. Rangfolge

Unter allen gültigen Wegen gewinnt der Weg nach diesen Regeln, in dieser Reihenfolge:

1. **Wenigste Darts.** Ein Weg mit einem Dart schlägt jeden Weg mit zwei Darts, usw.
2. **Geringste Kosten.** Kosten = Kosten des letzten Darts (Finish-Kosten) + Summe der Kosten aller anderen Darts (Setup-Kosten), nach den Tabellen in Abschnitt 4. Bei Straight-Out gelten für alle Darts die Setup-Kosten.
3. **Gleichstand:** Die Setup-Darts werden nach Abschnitt 4.3 sortiert. Es gewinnt der Weg, dessen Setup-Darts in dieser Reihenfolge paarweise die kleineren Sortierschlüssel haben (lexikografischer Vergleich).

Nach Regel 3 sind zwei verbleibende Wege identisch; das Ergebnis ist damit eindeutig.

Die Kosten bilden ab, was Checkout-Tabellen der Profis gemeinsam haben:

- Am Ende ein gutes Doppel: D20, D16 und D8 zuerst, weil man sie nach einem Fehlwurf ins Single halbieren kann (40 → 20 → 10 → 5 bzw. 32 → 16 → 8 → 4 → 2 → 1). Bull nur, wenn es nicht anders geht.
- Als Vorbereitung große Trebles (T20, T19, T18 …), auf die man ohnehin zielt.
- Für kleine Reste ein Single statt eines kleinen Trebles (37: `S5 D16`, nicht `T7 D8`).
- Ein Doppel als Vorbereitung nur, wenn es keinen anderen Weg gibt.

### 3.1 Rangfolge der Doppel

| Rang | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 | 20 | 21 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Doppel | D20 | D16 | D8 | D18 | D12 | D10 | D4 | D14 | D6 | D2 | D19 | D17 | D15 | D13 | D11 | D9 | D7 | D5 | D3 | D1 | D25 |

Gerade Doppel zuerst (sie lassen sich nach einem Single-Treffer weiter teilen), darunter die beliebten Doppel oben am Board; dann die ungeraden absteigend; Bull zuletzt.

## 4. Kostentabellen

Alle Kosten sind ganze Zahlen; kleiner ist besser. *s* ist das Segment (1–20).

### 4.1 Finish-Kosten (letzter Dart, Double- und Master-Out)

| Letzter Dart | Kosten | Beispiele |
| --- | --- | --- |
| Double (inkl. `D25`) | 30 × (Rang − 1) | D20 = 0, D16 = 30, D8 = 60, D1 = 570, D25 = 600 |
| Triple (nur Master-Out) | 630 + 30 × (20 − *s*) | T20 = 630, T1 = 1200 |

### 4.2 Setup-Kosten (alle anderen Darts; bei Straight-Out alle Darts)

| Dart | Kosten | Beispiele |
| --- | --- | --- |
| Triple `T`*s* | 10 × (20 − *s*) | T20 = 0, T19 = 10, T10 = 100, T1 = 190 |
| Single `S`*s* | 80 + (20 − *s*) | S20 = 80, S1 = 99 |
| Outer Bull `S25` | 220 | |
| Bull `D25` | 240 | |
| Double `D`*s* | 400 + 10 × (20 − *s*) | D20 = 400, D1 = 590 |

### 4.3 Reihenfolge im Weg

- Double- und Master-Out: Die Setup-Darts stehen vorn, sortiert nach (Setup-Kosten aufsteigend, dann Wert absteigend). Der Finish-Dart steht am Ende.
- Straight-Out: Alle Darts werden nach demselben Schlüssel sortiert; der letzte Dart der Liste ist der letzte Wurf.

So steht der Dart mit dem größten Ziel vorn (`T20 T18 D8`, nicht `T18 T20 D8`). Die Reihenfolge ändert nichts an der Gültigkeit, nur an der Anzeige.

## 5. Kein Finish

Reste ohne Weg mit drei Darts:

| Out-Modus | Rest ohne Finish |
| --- | --- |
| Double-Out (2–170) | 159, 162, 163, 165, 166, 168, 169 sowie jeder Rest > 170 und Rest 1 |
| Master-Out (2–180) | 163, 166, 169, 172, 173, 175, 176, 178, 179 sowie jeder Rest > 180 und Rest 1 |
| Straight-Out (1–180) | 163, 166, 169, 172, 173, 175, 176, 178, 179 sowie jeder Rest > 180 |

Mit weniger Darts entfallen weitere Reste, z. B. bei Double-Out mit zwei Darts alles über 110 sowie 99, 102, 103, 105, 106, 108 und 109; mit einem Dart alle Reste außer 2–40 (gerade) und 50. Die vollständigen Listen stehen in den Testfällen.

## 6. Beispiele (Double-Out)

| Rest | 3 Darts | 2 Darts | 1 Dart |
| --- | --- | --- | --- |
| 170 | T20 T20 D25 | – | – |
| 167 | T20 T19 D25 | – | – |
| 160 | T20 T20 D20 | – | – |
| 141 | T20 T19 D12 | – | – |
| 130 | T20 T18 D8 | – | – |
| 120 | T20 S20 D20 | – | – |
| 110 | T20 D25 | T20 D25 | – |
| 101 | T17 D25 | T17 D25 | – |
| 100 | T20 D20 | T20 D20 | – |
| 99 | T19 S2 D20 | – | – |
| 82 | T14 D20 | T14 D20 | – |
| 70 | T18 D8 | T18 D8 | – |
| 61 | T15 D8 | T15 D8 | – |
| 60 | S20 D20 | S20 D20 | – |
| 50 | D25 | D25 | D25 |
| 41 | S1 D20 | S1 D20 | – |
| 40 | D20 | D20 | D20 |
| 17 | S1 D8 | S1 D8 | – |
| 3 | S1 D1 | S1 D1 | – |

Die Tabelle für alle Reste steht in Anhang A. Bei 50 gewinnt `D25` vor `S10 D20`, weil Regel 1 (wenigste Darts) vor den Kosten kommt.

## 7. Testfälle

Je Out-Modus eine Datei mit einem Eintrag je Rest:

```json
{ "rest": 99, "routes": { "1": null, "2": null, "3": ["T19", "S2", "D20"] } }
```

- Double-Out: alle Reste 2–170; Master-Out: 2–180; Straight-Out: 1–180.
- `routes["k"]` ist der erwartete Weg mit höchstens *k* verbleibenden Darts, `null` = kein Finish.
- Zusätzlich zu den festen Erwartungen prüfen eigenschaftsbasierte Tests: Jeder vorgeschlagene Weg ist gültig (Abschnitt 2), hat höchstens `dartsLeft` Darts, und für jeden Rest mit `null` gibt es wirklich keinen gültigen Weg.

Die Dateien erzeugt [`tools/build_cases.py`](tools/build_cases.py) aus der Referenz-Implementierung [`tools/checkout_ref.py`](tools/checkout_ref.py). Wer Kosten oder Rangfolge ändert, erhöht die Regelversion, erzeugt die Dateien neu und prüft die Abweichungen im Diff.

## Anhang A – Double-Out, 3 Darts

| Rest | Weg | Rest | Weg | Rest | Weg | Rest | Weg |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2 | D1 | 45 | S5 D20 | 88 | T16 D20 | 131 | T20 T13 D16 |
| 3 | S1 D1 | 46 | S6 D20 | 89 | T19 D16 | 132 | T20 T16 D12 |
| 4 | D2 | 47 | S7 D20 | 90 | T18 D18 | 133 | T20 T19 D8 |
| 5 | S1 D2 | 48 | S8 D20 | 91 | T17 D20 | 134 | T20 T14 D16 |
| 6 | D3 | 49 | S9 D20 | 92 | T20 D16 | 135 | T20 T17 D12 |
| 7 | S3 D2 | 50 | D25 | 93 | T19 D18 | 136 | T20 T20 D8 |
| 8 | D4 | 51 | S11 D20 | 94 | T18 D20 | 137 | T20 T15 D16 |
| 9 | S1 D4 | 52 | S12 D20 | 95 | T19 D19 | 138 | T20 T18 D12 |
| 10 | D5 | 53 | S13 D20 | 96 | T20 D18 | 139 | T20 T13 D20 |
| 11 | S3 D4 | 54 | S14 D20 | 97 | T19 D20 | 140 | T20 T16 D16 |
| 12 | D6 | 55 | S15 D20 | 98 | T20 D19 | 141 | T20 T19 D12 |
| 13 | S5 D4 | 56 | S16 D20 | 99 | T19 S2 D20 | 142 | T20 T14 D20 |
| 14 | D7 | 57 | S17 D20 | 100 | T20 D20 | 143 | T20 T17 D16 |
| 15 | S7 D4 | 58 | S18 D20 | 101 | T17 D25 | 144 | T20 T20 D12 |
| 16 | D8 | 59 | S19 D20 | 102 | T20 S2 D20 | 145 | T20 T15 D20 |
| 17 | S1 D8 | 60 | S20 D20 | 103 | T20 S3 D20 | 146 | T20 T18 D16 |
| 18 | D9 | 61 | T15 D8 | 104 | T18 D25 | 147 | T20 T17 D18 |
| 19 | S3 D8 | 62 | T10 D16 | 105 | T20 S5 D20 | 148 | T20 T16 D20 |
| 20 | D10 | 63 | T13 D12 | 106 | T20 S6 D20 | 149 | T20 T19 D16 |
| 21 | S5 D8 | 64 | T16 D8 | 107 | T19 D25 | 150 | T20 T18 D18 |
| 22 | D11 | 65 | T11 D16 | 108 | T20 S8 D20 | 151 | T20 T17 D20 |
| 23 | S7 D8 | 66 | T14 D12 | 109 | T20 S9 D20 | 152 | T20 T20 D16 |
| 24 | D12 | 67 | T17 D8 | 110 | T20 D25 | 153 | T20 T19 D18 |
| 25 | S9 D8 | 68 | T12 D16 | 111 | T20 S11 D20 | 154 | T20 T18 D20 |
| 26 | D13 | 69 | T15 D12 | 112 | T20 S12 D20 | 155 | T20 T19 D19 |
| 27 | S11 D8 | 70 | T18 D8 | 113 | T20 S13 D20 | 156 | T20 T20 D18 |
| 28 | D14 | 71 | T13 D16 | 114 | T20 S14 D20 | 157 | T20 T19 D20 |
| 29 | S13 D8 | 72 | T16 D12 | 115 | T20 S15 D20 | 158 | T20 T20 D19 |
| 30 | D15 | 73 | T19 D8 | 116 | T20 S16 D20 | 159 | – |
| 31 | S15 D8 | 74 | T14 D16 | 117 | T20 S17 D20 | 160 | T20 T20 D20 |
| 32 | D16 | 75 | T17 D12 | 118 | T20 S18 D20 | 161 | T20 T17 D25 |
| 33 | S1 D16 | 76 | T20 D8 | 119 | T20 S19 D20 | 162 | – |
| 34 | D17 | 77 | T15 D16 | 120 | T20 S20 D20 | 163 | – |
| 35 | S3 D16 | 78 | T18 D12 | 121 | T20 T15 D8 | 164 | T20 T18 D25 |
| 36 | D18 | 79 | T13 D20 | 122 | T20 T10 D16 | 165 | – |
| 37 | S5 D16 | 80 | T16 D16 | 123 | T20 T13 D12 | 166 | – |
| 38 | D19 | 81 | T19 D12 | 124 | T20 T16 D8 | 167 | T20 T19 D25 |
| 39 | S7 D16 | 82 | T14 D20 | 125 | T20 T11 D16 | 168 | – |
| 40 | D20 | 83 | T17 D16 | 126 | T20 T14 D12 | 169 | – |
| 41 | S1 D20 | 84 | T20 D12 | 127 | T20 T17 D8 | 170 | T20 T20 D25 |
| 42 | S2 D20 | 85 | T15 D20 | 128 | T20 T12 D16 |  |  |
| 43 | S3 D20 | 86 | T18 D16 | 129 | T20 T15 D12 |  |  |
| 44 | S4 D20 | 87 | T17 D18 | 130 | T20 T18 D8 |  |  |
