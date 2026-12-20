# Intelligente Bots (#15) – Analyse und Architekturvorschlag

Stand: 11.12.2026 · Status: **Phase 1–4 umgesetzt (V1)**

Grundlage ist das Feature-Proposal „Intelligent Bot System“ (aus der Konversation mit ChatGPT).
Das Proposal geht von einer Flutter/Dart-App aus – Darts-IQ ist **.NET 10 (API) + React**. Die Bot-Logik gehört
deshalb vollständig in die API (neues Projekt `Logic.Bots`); der Client zeigt Bots nur an und löst Würfe aus.
Alle Anforderungen des Proposals (offline, ohne externe KI-APIs, deterministisch mit Seed, testbar, erweiterbar)
lassen sich damit genauso erfüllen.

---

## 1. Ist-Analyse

### 1.1 Bot-Architektur heute

| Baustein | Ort | Aufgabe |
|---|---|---|
| `IBotPlayer` | `Shared.Interfaces/Logic/Game` | `ChooseTarget(GameState, participantIndex)` und `Throw(target, level)` |
| `SimpleBot` | `Logic.Game/Bots` | einzige Implementierung (Singleton) |
| `GameParticipantEntity.BotLevel` | `Shared.Models` | Stärke 1–5, einzige gespeicherte Bot-Eigenschaft |
| `IRandomProvider` | `Logic.Shared/Randomness` | injizierbarer Zufall (in Tests ersetzbar) |

**Zielwahl (`ChooseTarget`)** – rein regelbasiert, für alle Stufen gleich:
X01 → erster Checkout-Vorschlag des `CheckoutCalculator`, sonst Aufbau auf ein Double (≤ 60), sonst T20 ·
Cricket → eigene offene Ziele, dann punkten · Training → aktuelles Pflichtziel.

**Wurfsimulation (`Throw`)** – feste Wahrscheinlichkeitstabellen je Stufe (Triple/Double/Single/Nachbar/Out),
**keine Scheibengeometrie**: Ein verfehltes Triple landet immer im Single desselben Segments oder im direkten
Nachbarn; Druck, Form oder Persönlichkeit gibt es nicht.

### 1.2 Integration in den Spielablauf

1. Der Client des Spielerstellers (Benutzer oder Eingabegerät) erkennt `isBotTurn` und ruft nach 700 ms
   `POST /api/Game/BotThrow/{id}` auf – **ein Dart pro Aufruf**.
2. `GameLogic.BotThrowAsync` prüft den Ersteller, spielt den Stand per Replay nach, ruft `ChooseTarget` + `Throw`
   und reicht das Ergebnis als normalen `ThrowCommand` an die `ThrowEngine`.
3. Der Dart wird als `GameDartEntity` (Segment, Multiplier, Sequence) gespeichert – **wie ein menschlicher Wurf**.

Wichtige Folgerung: Der Spielstand entsteht ausschließlich aus gespeicherten Darts (Replay). Eine neue
Bot-Logik verändert **keine bestehenden Spiele** – sie wirkt nur auf zukünftige Würfe. Undo/Redo, Concurrency
(Version) und Live-Updates (SignalR) funktionieren für jeden Bot automatisch.

### 1.3 Statistiken und Persistenz

- `PlayerLegStatsEntity` (Average, First 9, Checkout-Quote, 180er …) wird **nur für Spieler mit Konto** geschrieben
  (`UserId` ist Pflicht). Bots haben heute keine Statistik.
- `GameDartEntity` speichert, **wo** ein Dart gelandet ist – nicht, **worauf gezielt** wurde.
- Statistik-Filter „ohne Bot-Spiele“ (`ExcludeBotGames`) existiert bereits.
- Persistenz: EF Core / MySQL über UnitOfWork + Repositories; JSON-Spalten sind bereits üblich
  (Spieleinstellungen über `GameSettingsSerializer`).

### 1.4 Wiederverwendbar

| Komponente | Nutzen für das neue System |
|---|---|
| `ThrowEngine` / Replay / Commands | unverändert – Bots liefern weiterhin nur Darts |
| `CheckoutCalculator` | Basis für Checkout-Routen; wird um eine bot-spezifische Bewertung ergänzt |
| `X01StatsCalculator`, `PlayerLegStats` | Kennzahlen für Bot-Statistik und Performance Learning |
| `IRandomProvider` | Grundlage für deterministische Simulation (Seed) |
| `GameModeFactory`, `LegState`-Typen | Situationsanalyse (Rest, Legs, Gegnerstand) für das Pressure-System |
| Client `lib/dartboard.ts` | Scheibengeometrie für eine spätere Anzeige der Treffer-/Streubilder |

---

## 2. Architekturvorschlag

### 2.1 Grundprinzipien

1. **Bots liefern nur Darts.** Spielmechanik, Replay und Regeln bleiben unberührt.
2. **Identität, Skill, Persönlichkeit und Lernstand sind getrennte Modelle** – sie beeinflussen sich über
   definierte Formeln, werden aber nie vermischt gespeichert.
3. **Physikalisch statt tabellarisch:** Ein Wurf ist ein Zielpunkt plus Streuung auf der echten Scheibe.
   Damit ergeben sich Nachbarfelder, Bounce-outs, „T20 verfehlt → 1/5“ und Stärken/Schwächen je Feld von selbst.
4. **Deterministisch:** Zufall nur über einen Seed aus `(GameId, Sequence, BotId)` – derselbe Wurf ist
   reproduzierbar (Tests, Balancing, Fehlersuche).
5. **Alte Bots bleiben:** Spiele mit `BotLevel` laufen weiter mit `SimpleBot` bzw. werden auf System-Bots
   „Level 1–5“ abgebildet (siehe 2.7).
6. **Schichten wie gehabt:** Interfaces in `Shared.Interfaces`, Modelle in `Shared.Models`,
   Logik in `Logic.Bots` (kennt nur `Shared.*`), Daten in `Data.Database`.

### 2.2 Projektstruktur

```
Shared.Enums/
  BotKindEnum.cs                 System | Player
  BotArchetypeEnum.cs            Professional, Choker, Scorer, Finisher, Machine, Gambler, ComebackKing, Rookie, Custom
Shared.Models/
  Entities/Bot/
    BotEntity.cs                 Identität, Besitzer, Archetyp, aktuelles Profil (JSON), Version
    BotProfileHistoryEntity.cs   Entwicklungsgeschichte: Profil-Snapshot + Änderung je Spiel
    BotLegStatsEntity.cs         Kennzahlen je Leg (analog PlayerLegStats, mit BotId)
  Internal/Bot/
    BotProfile.cs                Skill + Personality + LearningState (Wertobjekt, versioniert)
    BotSkill.cs                  technische Fähigkeiten
    BotPersonality.cs            Persönlichkeit
    BotLearningState.cs          Form, Zähler, gelernte Präferenzen
    PressureContext.cs           Spielsituation für das Pressure-System
    AimPoint.cs / ThrowOutcome   Zielpunkt (mm) und Ergebnis
  External/Bot/                  DTOs (BotDto, CreateBotRequest, BotDevelopmentDto …)
Shared.Interfaces/Logic/Bots/
  IBotBrain.cs                   Entscheidung + Wurf für einen Bot-Teilnehmer (ersetzt IBotPlayer im GameLogic)
  IBotDecisionEngine.cs          Zielwahl
  IBotThrowEngine.cs             Wurfsimulation
  IBotPressureEngine.cs          Druck aus der Spielsituation
  IBotLearningEngine.cs          Entwicklung nach einem Spiel
  IBotLogic.cs                   Verwaltung (System-Bots, eigene Bots, Statistik)
Logic.Bots/
  BotBrain.cs
  Engines/  DecisionEngine, ThrowEngine (Dartboard-Geometrie), PressureEngine, LearningEngine, StrategyEngine
  Archetypes/SystemBotCatalog.cs  zentrale Definition der System-Bots (Code + appsettings überschreibbar)
  Legacy/SimpleBotAdapter.cs      BotLevel 1–5 → IBotBrain
  BotLogic.cs
Data.Database/Repositories/BotRepository.cs
Tests.Unit/Bots/ …                + Simulations-Harness (siehe 2.8)
```

### 2.3 Datenmodelle

Alle Attribute 0–100 (wie im Proposal). Neue Attribute kommen als zusätzliche Eigenschaften dazu; das Profil
wird als **versioniertes JSON** gespeichert, damit neue Skills/Merkmale **ohne Migration** ergänzt werden können
(fehlende Werte → Standard des Archetyps).

```csharp
public sealed record BotSkill
{
    public int Overall { get; init; }            // Basisgenauigkeit → Streuung σ
    public int Scoring { get; init; }            // Treble-Bereich allgemein
    public int Doubles { get; init; }            // Double-Ring allgemein
    public int Bull { get; init; }
    public int Checkout { get; init; }           // Routenwahl + Ruhe auf dem Weg zum Double
    public int ScoringConsistency { get; init; } // Schwankung der Form zwischen Aufnahmen
    public IReadOnlyDictionary<string, int> FieldModifiers { get; init; } // z. B. "T20": +8, "D16": +5, "D3": -10
}

public sealed record BotPersonality
{
    public int Consistency, PressureResistance, Confidence, Aggression,
               Focus, Resilience, ClutchFactor, Adaptability;
}

public sealed record BotLearningState
{
    public double Form { get; init; }            // −1 … +1, kurzfristig (innerhalb Spiel/Session)
    public int GamesPlayed { get; init; }
    public IReadOnlyDictionary<string, FieldRecord> FieldStats { get; init; } // Versuche/Treffer je Ziel
    public IReadOnlyDictionary<string, double> RoutePreferences { get; init; } // Strategy Learning
}
```

Persistenz:

| Tabelle | Inhalt |
|---|---|
| `bots` | Id, Kind, OwnerUserId (null bei System), Name, AvatarId (Bild in der DB, wie Profilbilder), Archetype, ProfileJson, ProfileVersion, IsArchived, CreatedAt |
| `bot_profile_history` | BotId, GameId, ProfileJson (vorher), ChangesJson, CreatedAt – die „Entwicklungsgeschichte“ |
| `bot_leg_stats` | wie `player_leg_stats`, aber mit BotId |
| `game_participants` | **neu:** `BotId` (nullable FK) + `BotProfileVersion`; `BotLevel` bleibt für alte Spiele |

`BotProfileVersion` am Teilnehmer friert ein, mit welchem Stand ein Bot in einem Spiel angetreten ist –
Lernen während eines laufenden Spiels verändert dieses Spiel nicht.

### 2.4 Wurfsimulation (Phase 2)

Modell: Der Bot wählt einen **Zielpunkt in mm** (Mitte des Zielfelds bzw. strategisch verschoben).
Der Treffpunkt ist zweidimensional normalverteilt um diesen Punkt; das Feld ergibt sich aus der echten
Scheibengeometrie (Standardmaße: Bull 6,35/15,9 mm, Triple-Ring 99–107 mm, Double-Ring 162–170 mm).

```
σ_basis   = f(Overall)                          kalibriert über Simulation: Overall → erwarteter Average
σ_feld    = σ_basis · g(Scoring|Doubles|Bull) · h(FieldModifier)
σ_wurf    = σ_feld · Form-Faktor · Druck-Faktor    (siehe 2.5)
Treffer   = Zielpunkt + N(0, σ_wurf) (+ leichte systematische Abweichung je Bot = „Handschrift“)
```

- **Consistency/ScoringConsistency** steuern, wie stark σ zwischen Aufnahmen schwankt (Form-Rauschen).
- Zwei Bots mit gleichem `Overall` spielen dadurch verschieden: anderes Verhältnis Scoring/Doubles,
  andere Lieblingsfelder, andere Druckreaktion, andere Streurichtung.
- Kalibrierung: Eine Tabelle `Overall → σ` wird einmalig per Simulation (100 000 Aufnahmen) bestimmt, sodass
  Average ≈ 25 + 0,8 · Overall (Overall 20 ≈ 41, 50 ≈ 65, 80 ≈ 89, 100 ≈ 105). Die Tabelle liegt in `SkillModel` und ist getestet.

### 2.5 Pressure-System (Phase 2)

`PressureEngine` berechnet aus der Situation einen Druckwert **p ∈ [0, 1]** (rein, testbar):

| Faktor | Beispiel-Gewicht |
|---|---|
| Matchdart (Checkout gewinnt das Spiel) | +0,6 |
| Legdart | +0,35 |
| Gegner steht auf Finish (≤ 100) | +0,15 |
| Entscheidungs-Leg (beide brauchen ein Leg) | +0,2 |
| Rückstand in Legs | +0,05 je Leg |
| Verpasste Darts auf Double in dieser Aufnahme/Leg | +0,05 je Fehlwurf |

Wirkung auf die Streuung (Formel bewusst einfach und nachvollziehbar):

```
Druck-Faktor = 1 + p · (1 − PressureResistance/100) · 0,8      // bis zu +80 % Streuung
             − p · (ClutchFactor − 50)/100 · 0,3                // Clutch: in großen Momenten besser
Form         = Form · (1 − Resilience/100 · 0,5) nach jeder schlechten Aufnahme (schnellere Erholung)
Confidence   wirkt auf Form-Startwert und auf Aggression bei der Zielwahl
Focus        dämpft das Form-Rauschen über lange Legs
```

Alle Faktoren werden begrenzt (z. B. 0,7 … 1,8), damit kein Bot „explodiert“ oder unspielbar wird.

### 2.6 Entscheidungen / Strategie

`DecisionEngine` wählt das Ziel; `StrategyEngine` liefert Präferenzen:

- **Checkout-Route nach eigenen Stärken:** statt der ersten Route des `CheckoutCalculator` die Route mit der
  höchsten Erfolgswahrscheinlichkeit für **diesen** Bot (bewertet mit seinen Feld-Genauigkeiten; Monte-Carlo
  über den Zielpunkt, gecacht je Profilversion).
- **Aggression:** z. B. 2-Dart-Finish über Bull statt sicherem Aufbau, T19-Umstieg bei „blockierter“ T20.
- **Adaptability:** Anpassung an den Gegner (Gegner auf Finish → eher direkt checken als aufbauen).
- Cricket/Training: bestehende Regeln aus `SimpleBot` übernehmen, später gewichten.

### 2.7 Integration und Abwärtskompatibilität

- `GameLogic.BotThrowAsync` ruft künftig `IBotBrain.NextDart(BotContext)` auf. `BotContext` enthält
  `GameState`, Teilnehmer, geladenes `BotProfile` und den Seed.
- Teilnehmer mit `BotLevel` (alte Spiele/Formulare) → `SimpleBotAdapter` – Verhalten **identisch** zu heute
  (bestehende `SimpleBotTests` bleiben grün).
- Neue Spiele wählen einen Bot (System oder eigener) → `BotId`. Im Formular ersetzt die Bot-Auswahl den
  Stärke-Regler; „Stufe 1–5“ bleibt als System-Bots „Rookie … Professional“ erhalten.
- Client: keine Änderung am Ablauf (weiterhin `BotThrow` pro Dart); neue Seiten nur für Verwaltung/Statistik.

### 2.8 Lernen (Phase 3)

Läuft **nach Spielende**, nicht während des Spiels: `GameLogic` meldet ein beendetes Spiel mit Bot-Beteiligung,
`LearningEngine.ProcessAsync(game)` wertet die Darts aus und schreibt neues Profil + History-Eintrag
(eigene Transaktion; ein Fehler im Lernen darf das Spielende nie verhindern).

| Bereich | Verfahren | Schutz |
|---|---|---|
| Performance | gleitender Mittelwert (EMA) der Feldtrefferquoten → kleine Anpassung der FieldModifier/Skills | max. ±1 Punkt je Spiel, Ober-/Untergrenzen je Archetyp |
| Personality | Ereignisse: Checkout unter Druck getroffen → Confidence/Pressure +; Comeback → Resilience + | max. ±0,5 je Spiel; Verluste wirken schwächer als Erfolge (Proposal: „nicht jedes verlorene Spiel verschlechtert“) |
| Strategy | Erfolgsquote je Route/Double → `RoutePreferences` | erst ab Mindestanzahl Versuche (z. B. 20) |

**System-Bots** entwickeln sich optional (Schalter im Katalog) innerhalb enger Grenzen – sonst würden sie für alle
Spieler gleichzeitig stärker. Vorschlag: System-Bots standardmäßig **nicht** lernend, eigene Bots lernend.

**Umsetzung (12.12.2026):** `Logic.Bots/Learning` – `GameEvidence` leitet Versuche aus dem Rest ab (Rest ≤ 40 gerade/50 → Double/Bull,
Rest > 100 → T20), `LearningRules` sammelt Fortschritt je Merkmal (ganze Punkte werden sichtbar), Grenzen: Overall −5/+15,
Teil-Skills −10/+20, Feldstärken ±15 je Vorlage. Persönlichkeit darf durch Lernen über das Erstellungs-Budget wachsen.
Gelernt wird mit dem letzten Dart in derselben Transaktion; je Bot und Spiel nur einmal (`bot_history`, eindeutiger Index).

**Balancing-Harness:** ein Test-/Konsolen-Werkzeug, das Bots headless gegeneinander spielen lässt
(z. B. 1 000 Legs, fester Seed) und Average, Checkout-Quote, Siegquote ausgibt. Damit werden Formeln kalibriert
und Regressionen erkannt („Choker verliert Entscheidungslegs häufiger als Professional bei gleichem Overall“).

### 2.9 Eigene Bots, „lernt meinen Stil“ (Phase 4)

- Spieler erstellt einen Bot: Name, Avatar, Archetyp als Startwert, Persönlichkeit per Regler (Budget, damit
  nicht alles auf 100 steht).
- **Profil aus eigenen Spielen ableiten:** aus `GameDartEntity` und `PlayerLegStats` des Besitzers:
  Average/First 9 → Overall/Scoring, Checkout-Quote je Double → Doubles + FieldModifier,
  Leistung bei Match-/Legdarts vs. sonst → PressureResistance/Clutch, Lieblings-Scoringfeld (T20/T19).
- **Umsetzung (12.12.2026):** `Logic.Bots/Style/StyleProfiler` – letzte 50 beendete X01-Spiele, Werte per Suche so gewählt, dass die Simulation die
  beobachteten Quoten wiedergibt (Overall aus Scoring-Average bei Rest > 170, Scoring aus T20-Quote, Doubles und Feldstärken ab 6 Versuchen,
  Konstanz aus der Streuung der Aufnahmen, Nervenstärke/Clutch aus Match-Darts gegenüber anderen Double-Versuchen). Mindestens 3 Spiele / 90 Darts.
  Vorlage „Wie ich“ (`BaseBotKey = "me"`, `BaseSkill` als Ausgangspunkt der Lerngrenzen), „An meinen Stil angleichen“ für bestehende Bots.
- Bot-gegen-Bot-Spiele: über den Harness bzw. als Spiel mit zwei Bot-Teilnehmern (Ersteller löst die Würfe aus).
- **Umsetzung 4.3 (12.12.2026):** Bot-Duell auf der Bots-Seite (zwei beliebige Bots, 501, First to 3/5, Zuschauen mit Caller). Reine Bot-Spiele zählen **nicht** fürs Lernen. Bot-Statistik je eigenem Bot (letzte 100 X01-Spiele: Siege, Legs, Average, Doppelquote, 180/140+, High-Finish).

---

## 3. Arbeitspakete

| # | Paket | Inhalt | Ergebnis |
|---|---|---|---|
| **Phase 1 – Foundation** ||||
| 1.1 | Modelle & Persistenz | Entities, `BotProfile` (JSON, versioniert), Migration, Repository | Bots in der DB |
| 1.2 | `IBotBrain` + `SimpleBotAdapter` | `GameLogic` auf `IBotBrain` umstellen, Verhalten unverändert | alle bestehenden Tests grün |
| 1.3 | System-Bot-Katalog | 8 Archetypen mit Skill/Personality, Level 1–5 abgebildet | Bots auswählbar (API) |
| 1.4 | Client: Bot-Auswahl | NewGameForm: Bot-Karte statt Stärke-Regler; Name/Avatar im Spiel | spielbar |
| **Phase 2 – Simulation** ||||
| 2.1 | Scheibengeometrie + Throw-Engine | 2D-Streuung, Feld-Ermittlung, Seed | realistische Treffer |
| 2.2 | Kalibrierung + Harness | Overall → σ, Balancing-Tests | nachvollziehbare Stärken |
| 2.3 | Pressure-Engine | `PressureContext`, Formeln, Grenzen | Choker/Clutch spürbar |
| 2.4 | Decision/Strategy | Routenwahl nach eigenen Stärken, Aggression | Spielstile |
| 2.5 | Bot-Statistik | `bot_leg_stats`, Anzeige Bot-Profil | Bots vergleichbar |
| **Phase 3 – Learning** ||||
| 3.1 | Learning-Pipeline | Auswertung nach Spielende, History | Entwicklung sichtbar |
| 3.2 | Performance/Personality/Strategy Learning | EMA, Ereignisse, Grenzen | kontrolliertes Lernen |
| **Phase 4 – Eigene Bots** ||||
| 4.1 | Bot erstellen/verwalten | API + Seiten, Avatar in der DB | eigene Bots |
| 4.2 | Profil aus eigenen Spielen | Analyse Besitzer → Profil | „spielt wie ich“ |
| 4.3 | Entwicklung & Bot vs. Bot | Verlauf, Vergleich, Duelle | Langzeitmotivation |

Jedes Paket ist einzeln lauffähig und testbar; Phase 1 ändert am Spielverhalten **nichts**.

---

## 4. Risiken und Auswirkungen

| Risiko | Auswirkung | Gegenmaßnahme |
|---|---|---|
| Bestehende Bots/Spiele ändern sich | Spieler wundern sich | `SimpleBotAdapter` für `BotLevel`; neue Logik nur mit `BotId` |
| Balancing (Bots zu stark/schwach, unrealistisch) | Frust | Kalibrierung per Harness, feste Grenzen, Balancing-Tests in CI |
| **Zielpunkt unbekannt** beim Lernen aus echten Spielen | Doppel-/Triple-Quoten des Besitzers nur geschätzt | Ziel aus Kontext ableiten (Rest, Checkout-Route, T20-Standard); später optional Zielangabe in der Eingabe |
| Lernen „driftet“ (Bots werden immer stärker) | Unfaire Bots | Deltas pro Spiel begrenzt, Archetyp-Grenzen, History erlaubt Zurücksetzen |
| Performance (Monte-Carlo für Routen) | Langsamer BotThrow, Pi! | Ergebnisse je Profilversion cachen, Gitter grob halten; Ziel < 20 ms je Dart auf dem Pi |
| Determinismus vs. Wiederholung | doppelte Würfe | bleibt wie heute: Version-Check verhindert Doppelwurf; Seed aus Sequence |
| Statistik-Verfälschung | Spieler-Averages gegen Bots | bestehender Filter `ExcludeBotGames` bleibt; Bot-Stats getrennt |
| Datenschutz eigene Bots | Profil verrät Spielstil | Sichtbarkeit wie Profilfelder (Privat/Mitglieder/Öffentlich) |

---

## 5. Entscheidungen (11.12.2026)

| Frage | Entscheidung |
|---|---|
| Lernen System-Bots mit? | **Nein** – nur eigene Bots lernen; System-Bots bleiben stabile Gegner (Lernschalter im Katalog aus). |
| Stärke-Regler 1–5 | **Bot-Auswahl ersetzt den Regler.** Stufen 1–5 werden System-Bots (Rookie … Professional); alte Spiele mit `BotLevel` laufen unverändert über den `SimpleBotAdapter`. |
| Bots am Board (Eingabegerät) | **Ja, erlaubt.** Das Board löst die Bot-Würfe aus (wie heute der Ersteller); der Caller sagt auch Bot-Aufnahmen an. Wählbar sind System-Bots und die eigenen Bots der verbundenen Spieler. Ein Bot allein startet nicht, ein Duell zweier Bots zum Zuschauen schon. |
| Avatar | **Generiert** (Icon/Farbe je Archetyp, Initialen). Upload für eigene Bots in Phase 4, Bild in der DB wie Profilbilder. |
| Zeitplan | **V1: Phase 1 + 2** (System-Bots mit Simulation, Druck, Zielwahl – umgesetzt). **Nach V1:** eigene Bots (4.1), Lernen (3), Spielstil des Besitzers und Bot-Statistik (4.2/4.3) als erstes Feature. |

Folgen für den Plan: Lernen betrifft nur Spieler-Bots → Phase 3 setzt Phase 4.1 (Bot erstellen) voraus;
sinnvolle Reihenfolge daher 1 → 2 → 4.1 → 3 → 4.2/4.3.
