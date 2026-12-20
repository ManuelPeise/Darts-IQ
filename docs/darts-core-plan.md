# Darts-IQ – Konzept Darts-Kernfunktionen

Stand: 09.12.2026 · Grundlage für die Etappen ab `feature/#09`.

## Grundprinzipien

- **Jeder Dart wird einzeln erfasst** (Segment + Faktor). Der Dart ist die Quelle der Wahrheit.
- **Spielstand wird berechnet**, nicht gespeichert: Eine Engine spielt die Darts der Reihe nach ab
  (Rest, Bust, Leg-/Match-Gewinner, nächster Spieler). Rückgängig = letzten Dart entfernen und neu abspielen.
- **Server ist maßgeblich**: Lokal, Online und Bot nutzen dieselbe Engine. Clients senden Darts und zeigen nur an.
- **Engine ohne Datenbank** (`Logic.Game`) – reine Logik, vollständig per Unit-Tests abgesichert.

## Spielarten

| Art | Beschreibung | Etappe |
|---|---|---|
| Solo / Training | Ein Spieler | 2 |
| Lokal | Mehrere Spieler an einem Gerät, auch Gäste ohne Konto (ohne dauerhafte Statistik) | 2 |
| Bot (einfach) | Statische Stärkestufen, siehe unten | 2 |
| Online | Jeder an seinem Gerät, Echtzeit über SignalR | 5 |
| Bot (intelligent) | Scheiben-Geometrie, Streuung, Zielwahl nach Erwartungswert | 6 |

## Spielmodi und Regeln

### Gemeinsame Begriffe

- **Dart:** Segment `0` (daneben), `1–20`, `25` (Bull) und Faktor `1` (Single), `2` (Double), `3` (Triple).
  Bull: `25×1` = Outer Bull (25), `25×2` = Bullseye (50, zählt als Double). `25×3` ist ungültig.
- **Aufnahme (Turn):** bis zu 3 Darts eines Spielers. Endet früher bei Bust, Leg-Gewinn oder Spielende.
- **Match-Format (X01, Cricket):** *First to* 3, 5, 7 oder 13 Legs. Keine Sets.
- **Anwurf:** Das erste Leg beginnt ein frei gewählter Spieler oder der Gewinner des Ausbullens
  (wird am Board geworfen, in der App nur der Gewinner ausgewählt). Danach wechselt der Anwurf pro Leg reihum.

### X01

- Startwert: **501, 301 oder 701**.
- Checkout: **Double-Out** (Standard) oder **Straight-Out** (wählbar, z. B. fürs Training). Kein Double-In.
- **Bust** (Aufnahme zählt nicht, Rest wie vor der Aufnahme, nächster Spieler):
  - Rest < 0
  - Double-Out: Rest = 1, oder Rest = 0 ohne Double/Bullseye als letzten Dart
- Leg gewonnen bei Rest = 0 (gültig). Match gewonnen, wer zuerst die geforderten Legs hat.
- **Checkout-Vorschläge** für Rest ≤ 170 (Double-Out) bzw. alle erreichbaren Reste (Straight-Out),
  abhängig von den verbleibenden Darts der Aufnahme.

### Cricket (Standard)

- Ziele: **15–20 und Bull**. Treffer: Single = 1, Double = 2, Triple = 3 Marks; Outer Bull = 1, Bullseye = 2.
- 3 Marks **schließen** ein Ziel. Weitere Treffer auf ein eigenes geschlossenes Ziel bringen Punkte
  (Segmentwert × Marks), solange mindestens ein Gegner es noch nicht geschlossen hat.
- Treffer auf andere Segmente zählen nicht.
- Leg gewonnen, wer alle Ziele geschlossen hat **und** mindestens so viele Punkte hat wie jeder Gegner.
- Match-Format wie X01 (First to x Legs).

### Trainingsmodi (Around the Clock, Bob's 27, Segment-Training) – gemeinsam

- Genau **ein Durchgang** (intern ein Leg, `LegsToWin = 1`). Mehrere Spieler wechseln sich pro Aufnahme ab.
- Wer fertig ist (`IsParticipantFinished`), wird übersprungen. Sind alle fertig, bestimmt der Modus den Gewinner.
- Around the Clock ist ein Rennen: wer zuerst Bull trifft, gewinnt sofort.

### Around the Clock

- Ziele der Reihe nach **1 → 20 → Bull**. Single, Double und Triple des aktuellen Ziels zählen gleichermaßen
  (ein Treffer = nächstes Ziel). Für Bull zählen Outer Bull und Bullseye.
- Gewonnen, wer zuerst Bull trifft. Mehrere Spieler wechseln sich pro Aufnahme ab.
- Statistik: benötigte Darts, Trefferquote pro Ziel.

### Bob's 27

- Start mit **27 Punkten**. Ziele der Reihe nach **D1 → D20 → Bull (Bullseye)**, je **3 Darts**.
- Jeder Treffer auf das Ziel-Double: **+ Wert des Doubles** (D1 = 2 … D20 = 40, Bullseye = 50).
- Kein Treffer in den 3 Darts: **− Wert des Doubles**.
- Fällt der Stand **unter 0**, ist der Spieler fertig. Gewinner: wer alle Ziele geschafft hat, dann höchster Stand,
  dann weitestes Ziel (bei Gleichstand der Erste in der Wurfreihenfolge).

### Segment-Training

- **Ein Ziel** (z. B. `D16`, `T20`, `S5`, Outer Bull, Bullseye) und **feste Anzahl Darts** (Vielfaches von 3).
- Treffer = exakt das Ziel (Segment **und** Faktor).
- Ergebnis: Trefferquote, Verlauf über die Darts. Gewinner bei mehreren Spielern: meiste Treffer.

## Einfacher Bot

- Stärkestufen 1–5 mit **festen Wahrscheinlichkeiten** je Zielart (Single/Double/Triple/Bull), z. B.:
  Zielfeld getroffen · Single desselben Segments · Nachbarsegment · daneben.
- Zielwahl: X01 → T20, bei möglichem Checkout gemäß Checkout-Tabelle; andere Modi → aktuelles Pflichtziel.
- Zufall über injizierbaren Generator (feste Seeds in Tests → reproduzierbar).
- Bot ist ein normaler Teilnehmer (`ParticipantType.Bot`) und läuft durch dieselbe Engine.

## Datenmodell (Entwurf)

```
Game            Mode, Settings (JSON je Modus), Status, Kind (Solo/Local/Online), Version, StartedAt, FinishedAt
 ├─ Participant Order, Type (User/Guest/Bot), UserId?, GuestName?, BotLevel?
 └─ Leg         LegNo, StarterParticipantId, WinnerParticipantId?
     └─ Turn    ParticipantId, TurnNo, IsBust
         └─ Dart    ThrowId, Sequence, ParticipantId, Segment (0–20, 25), Multiplier (1–3), StartsTurn, RevokedAtVersion?, RevokedBy?
PlayerLegStats  je registriertem Spieler und Leg: Darts, Punkte, First-9, Checkout-Versuche/-Treffer,
                180 / 140+ / 100+, höchstes Finish – beim Leg-Ende geschrieben (schnelle Auswertungen)
```

Trefferkoordinaten: Darts der Kamera haben ihre Lage in `dart_detections` (mm in Normmaßen, Bullseye = 0/0, y nach oben), verknüpft über `BookedThrowId`. Die Heatmap zeigt sie als Dichte; Darts ohne Lage verteilt sie über ihr Feld.

## Throw-Engine (Erfassung der Würfe)

Eigene Schicht **unter** den Spielmodi. Sie nimmt Würfe entgegen, prüft und ordnet sie und übergibt nur gültige
Darts an den Spielmodus. Spielmodi enthalten ausschließlich Regeln.

```
Client / Bot ──► Throw-Engine ──► Spielmodus (X01, Cricket, …) ──► Spielstand
                 Validierung, Reihenfolge,     Punkte, Bust,
                 Idempotenz, Undo/Redo,        Leg/Match-Gewinner
                 Konflikterkennung
```

### Anforderungen

1. **Validierung**
   - Nur gültige Darts: Segment `0–20` oder `25`, Faktor `1–3`; `25×3` ungültig; daneben = `0×1` (kein eigenes Bounce-out-Kennzeichen).
   - Nur der Spieler am Zug; höchstens 3 Darts pro Aufnahme; keine Würfe nach Spielende.
   - Kein vorzeitiges Beenden einer Aufnahme („Rest daneben“ gibt es nicht) – jeder Dart wird einzeln erfasst.
     Eine Aufnahme endet nur nach 3 Darts, Bust oder Leg-/Spielende.
2. **Idempotenz** – jeder Wurf trägt eine vom Client erzeugte `ThrowId` (GUID). Wiederholte Übertragung derselben
   `ThrowId` liefert das ursprüngliche Ergebnis, der Dart wird nicht doppelt gezählt.
3. **Reihenfolge & Konflikte** – fortlaufende `Sequence` pro Dart; `Version` pro Spiel (erhöht bei jedem Wurf,
   Undo und Redo). Der Client sendet `ExpectedVersion`; weicht sie ab (z. B. zwei Geräte gleichzeitig), wird mit `Conflict` + aktuellem Stand geantwortet (API: 409).
   DB: eindeutiger Index auf `(GameId, Sequence)` und `(GameId, ThrowId)`.
4. **Append-only + Undo/Redo**
   - Darts werden nie geändert oder gelöscht. Undo markiert den letzten gültigen Dart als zurückgenommen
     (`RevokedAt`, `RevokedBy`); Redo stellt ihn wieder her, solange danach kein neuer Dart geworfen wurde.
   - **Korrekturen nur in der laufenden Aufnahme.** Eine Aufnahme gilt als abgeschlossen und gesperrt,
     sobald der nächste Dart im Spiel geworfen wird. Bis dahin ist auch der letzte Dart einer vollen Aufnahme
     bzw. der leg-entscheidende Dart noch korrigierbar.
   - Frühere Aufnahmen können nicht korrigiert werden.
5. **Deterministisches Nachspielen** – der Spielstand ergibt sich immer aus Einstellungen + gültigen Darts in
   `Sequence`-Reihenfolge. Undo/Redo spielt neu ab. Tests sichern ab: schrittweise Anwendung ≡ kompletter Neuaufbau.
6. **Atomarität** – Dart speichern, Leg-/Spielende erkennen und `PlayerLegStats` schreiben in einer Transaktion.
   Bei Undo eines leg-entscheidenden Darts werden die zugehörigen `PlayerLegStats` wieder entfernt.
7. **Bot über denselben Weg** – Bot-Würfe laufen mit `ThrowId` und `Sequence` durch dieselbe Throw-Engine.

### Aufnahmen der Kamera

Mit einer Kamera am Board gilt zusätzlich (`DetectionLogic`, `ThrowEngine.SetTurn`):

- Alle Darts zwischen zwei leeren Scheiben bilden eine **Aufnahme**. Der erste Dart bindet sie an den Spieler am Zug; überzählige Darts zählen nie für den Nächsten.
- Solange die Darts stecken, zählen sie vorläufig und **jeder** Dart ist korrigierbar. Eine Korrektur nimmt die betroffenen Darts zurück und hängt neue an (weiterhin append-only).
- **Ziehen bestätigt:** `games.ConfirmedThroughSequence` sperrt die Aufnahme, auch gegen Undo/Redo.
- Erkennt die Kamera die leere Scheibe nicht, hilft „Scheibe ist leer“ am Board; das beendet die Aufnahme wie das Ziehen.
- Fehlen beim Ziehen Darts, fragt das Board nach; Darts des Nächsten warten so lange.
- Ein Dart, der das **Spiel** beendet, wird erst beim Ziehen gebucht (sonst wären Ergebnis und Bot-Lernen vor der Korrektur geschrieben).
- Während einer offenen Aufnahme sind Handeingabe, Undo/Redo und Bot-Würfe gesperrt (409).

### Ansagen (Caller)

- Der `AnnouncementBuilder` erzeugt die Ansagen im Backend als fertigen englischen Text; Web-App und Kamera-App sprechen sie nur.
- `games.InputMode` bestimmt den Sprecher: `Manual` = Browser (Kamera zählt nicht), `Automatic` = Kamera-App. Jede Ansage behält den Sprecher, der bei ihrer Entstehung galt.
- Handeingabe: nach Abschluss der Aufnahme. Kamera: erst nach dem Ziehen. Dieselbe Aufnahme wird nach Undo/Redo nur bei geändertem Ergebnis erneut angesagt.
- Ansagen älter als 10 s werden nicht nachgeholt. Angesagt wird nur am Board und bei reinen Bot-Duellen.
- Bust und Checkout ersetzen die Punkte; nach dem Spielgewinn folgt nichts mehr. Sätze gibt es nicht.

### Schnittstelle (Entwurf)

```csharp
public interface IThrowEngine
{
    // Rein funktional: bekommt Setup + bisheriges Log, liefert neues Log + neuen Stand. Speichert nichts.
    GameState Replay(GameSetup setup, ThrowLog log);
    ThrowResult Submit(GameSetup setup, ThrowLog log, ThrowCommand command); // ThrowId, ParticipantId, ExpectedVersion, Segment, Multiplier
    ThrowResult Undo(GameSetup setup, ThrowLog log, UndoCommand command);    // ExpectedVersion
    ThrowResult Redo(GameSetup setup, ThrowLog log, RedoCommand command);    // ExpectedVersion
}

// ThrowResult.Status: Accepted | Duplicate | Rejected (mit Grund) | Conflict (mit aktuellem Stand)
// ThrowResult.Dart:   Punkte, Bust, LegWon, MatchWon, NextParticipant, Rest, Checkout-Vorschläge
```

### Ablehnungsgründe (Auszug)

`InvalidDart`, `UnknownParticipant`, `NotYourTurn`, `GameFinished`, `NothingToUndo`, `TurnLocked`, `NothingToRedo`.

### Umsetzung (Etappe 1)

- Gesperrt ist alles bis zur `Sequence` vor dem jüngsten Dart mit `StartsTurn` (auch wenn dieser zurückgenommen wurde).
- Redo stellt den zuletzt zurückgenommenen Dart wieder her (`RevokedAtVersion`), aber nur, wenn danach kein neuer Dart geworfen wurde.
- Der Spielstand wird bei jeder Änderung vollständig aus dem Log neu aufgebaut (ein Match hat wenige hundert Darts).

## Engine (`Logic.Game`)

```csharp
public interface IGameMode
{
    GameState CreateInitialState(GameSettings settings, IReadOnlyList<ParticipantInfo> participants);
    DartResult ApplyDart(GameState state, Dart dart);           // gültig, Bust, Leg/Match gewonnen, nächster Spieler
    IReadOnlyList<CheckoutSuggestion> GetSuggestions(GameState state); // X01: Checkout-Wege
}
```

Ein Modus pro Klasse: `X01Mode`, `CricketMode`, `AroundTheClockMode`, `Bobs27Mode`, `SegmentTrainingMode`.

## Statistiken

| Kennzahl | Quelle |
|---|---|
| 3-Dart-Average, First-9-Average, Verlauf | X01 |
| Checkout-Quote, Quote pro Double, höchstes Finish | X01, Bob's 27 |
| 180 / 140+ / 100+ | X01 |
| Treffer pro Segment (Heatmap), Trefferquote pro Ziel | alle Modi |
| Trainingsempfehlungen („IQ“) | später, auf Basis der obigen Daten |

## Statistik-API (Etappe 4)

| Endpunkt (`/api/Statistics/…`, `me` oder `{userId}`) | Quelle |
|---|---|
| `X01` – Übersicht (Averages, Checkout-Quote, Highscores, Legs/Matches) | `player_leg_stats` |
| `X01Overview` – dieselbe Übersicht für Gesamt, Training und Match nebeneinander | `player_leg_stats` |
| `X01Details` – Verteilung der Aufnahmen, Schnitt je 1./2./3. Dart, Busts, Checkout nach Rest, Legs mit/ohne Anwurf | Darts → Spielstand |
| `Checkout` – je Doppel mit Fehlwürfen (innen/außen/andere) und Lagen, je Dart der Aufnahme, unter Druck, verschenkte Legs | Darts → Spielstand, `dart_detections` |
| `X01Trend` – Verlauf je Tag/Woche/Monat | `player_leg_stats` |
| `Doubles` – Quote je Double (nur Double-Out) | Darts → Spielstand |
| `Heatmap` – Treffer je Feld und genaue Lagen | Darts, `dart_detections` |
| `Training` – Bob's 27, Around the Clock, Segment-Training, Cricket (MPR) | Darts → Spielstand |

Filter: `from`, `to` (Spielbeginn, UTC), `kind` (`Match`/`Training`, nicht bei `X01Overview`), `excludeBotGames`; Heatmap zusätzlich `mode`.
Checkout-Quoten zählen nur Double Out; bei Straight Out gälte auch ein Single als Versuch.
Match-Bilanzen (gewonnen/gespielt) zählen in der Oberfläche nur Matches, weil ein Training allein immer als gewonnen gilt.
Fremde Statistiken nur bei sichtbarem Profil und freigegebenem Feld `Statistics` (sonst 404).

## Etappen

| # | Branch (Vorschlag) | Inhalt |
|---|---|---|
| 1 | `feature/#09-game-engine-x01` | `Logic.Game`: **Throw-Engine** (Validierung, Idempotenz, Sequence/Konflikte, Undo/Redo, Replay) + X01 inkl. Bust/Double-Out/Straight-Out, First-to-Format, Anwurf-Wechsel, Checkout-Tabelle. Nur Logik + Tests |
| 2 | `feature/#10-local-games-api` | Speicherung, API für Solo/Lokal: Spiel anlegen, Teilnehmer (User/Gast/Bot), Dart werfen, Undo, Spielstand; einfacher Bot; X01-`PlayerLegStats` |
| 3 | `feature/#11-game-modes` | Cricket, Around the Clock, Bob's 27, Segment-Training (Engine + API + Bot-Ziele) |
| 4 | `feature/#12-statistics-api` | Statistik-Endpunkte: Verlauf, Doppelquoten, Heatmap, Bestwerte |
| 5 | `feature/#13-frontend-setup` | Frontend-Grundgerüst (`sources/Web.Client`): Design-Tokens Richtung A, Login/Registrierung, neues X01-Spiel, Spielseite mit Tastatur und Bot |
| 6 | `feature/#14-online-games` … `#24` | Online-Spiele, Freunde, TV-Ansicht, Chat, Rangliste – **siehe `online-plan.md`** |
| 7 | `feature/#15-smart-bots` | Intelligente Bots |

Das Frontend kann ab Etappe 2 parallel entstehen.
