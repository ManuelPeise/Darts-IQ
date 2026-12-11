# Darts-IQ – Konzept Online-Spiele

Stand: Abstimmung vom 09.12.2026. Ergänzt `darts-core-plan.md` (Engine, Modi, Statistik).

## Entscheidungen

| Thema | Entscheidung |
|---|---|
| Zueinanderfinden | Direkt einladen (Benutzername), offene Lobby, Freundesliste |
| Erfassung | Jeder Spieler gibt **nur seine eigenen** Würfe ein; die anderen sehen sie live |
| Modi online | X01, Cricket, Around the Clock |
| Extras | TV-Ansicht, Chat/Reaktionen, Rangliste |

## Bereiche in der UI

> **Überholt** durch `play-concept.md`: Lokal und Online sind zum Bereich **Spielen** zusammengeführt; es gibt nur noch Spielen und Training.

Die App trennt klar zwischen drei Bereichen. Jeder hat einen eigenen Eintrag in der App-Bar, eine eigene Startseite und eine eigene Liste „Letzte Spiele“.

| Bereich | Route | Inhalt | Modi | Gegner |
|---|---|---|---|---|
| **Lokal** (offline) | `/local` | Spiele an einem Gerät | X01, Cricket, Around the Clock | Gäste, Bots, Mitglieder am selben Gerät |
| **Online** | `/online` | Spiele mit Mitspielern an ihren eigenen Geräten: Einladungen, Lobby, Freunde, laufende Spiele | X01, Cricket, Around the Clock | nur registrierte Benutzer |
| **Training** | `/training` | Übungen allein (optional mit Gästen am selben Gerät) | X01, Around the Clock, Bob's 27, Segment-Training | – |

- **Startseite `/`:** eine Übersicht mit drei großen Einstiegen. Dazu offene Einladungen und laufende Online-Spiele als Hinweis („Du bist am Zug“).
- **Spielansicht:** gleiche Seite für alle Bereiche. Ein Kennzeichen oben zeigt Lokal, Online oder Training. „Zurück“ führt in den jeweiligen Bereich.
- **Kennzeichnung im Backend:** `GameEntity.Kind` = `Local`, `Online` oder `Training`. Der Client schickt beim Anlegen den Bereich mit (`CreateGameRequest.Kind`), der Server prüft, ob der Modus dort erlaubt ist. Die Spieleliste der API filtert danach (`GameListQuery.Kind`).
- **Statistiken:** Der Filter bekommt zusätzlich den Bereich (alle, lokal, online). Trainingswerte bleiben im eigenen Abschnitt.
- **Online gespieltes Around the Clock** steht unter Online, zählt in der Statistik aber wie Training (keine Wertung).

## Grundprinzipien

- **Gleiche Engine wie lokal.** Ein Online-Spiel ist ein normales `GameEntity` (Throw-Engine, Replay, Version, Statistik) mit dem Typ `Online`. Teilnehmer sind ausschließlich registrierte Benutzer.
- **Würfe weiter per REST.** Wurf, Undo und Redo laufen über die bestehenden, idempotenten Endpunkte (`ThrowId`, `ExpectedVersion`). SignalR verteilt nur den neuen Stand. So bleiben Wiederholungen nach einem Verbindungsabbruch sicher und die Logik an einer Stelle.
- **Berechtigung je Dart.** Der Server prüft, dass der Aufrufer der Benutzer des Teilnehmers am Zug ist. Undo und Redo sind nur in der eigenen laufenden Aufnahme möglich, wie lokal.
- **Privatsphäre.** Lobby, Chat und Rangliste zeigen den Anzeigenamen. Spieler mit Sichtbarkeit `Private` erscheinen nicht in der Rangliste und sind nicht über die Lobby-Suche auffindbar. Einladungen per exaktem Benutzernamen gehen trotzdem.

## Ablauf

1. **Spiel ausschreiben** (`OnlineMatch`): Gastgeber wählt Modus und Einstellungen, maximal 2 Spieler (erste Ausbaustufe). Dazu wählt er eines von beiden:
   - **Einladung** an Benutzer oder Freunde: Sie erscheint beim Eingeladenen sofort, per SignalR und in der Einladungsliste, und läuft nach 15 Minuten ab.
   - **Offene Lobby**: Das Spiel wird öffentlich gelistet, der erste Beitretende nimmt den Platz.
2. **Warteraum:** Der Gastgeber wartet auf den Mitspieler. Sobald alle Plätze belegt sind, startet das Spiel automatisch. Wer beginnt, legt der Gastgeber beim Ausschreiben fest: er selbst, der Gegner oder per Zufall. Ausbullen online ist für später vorgemerkt.
3. **Spiel:** Live-Stand für alle Teilnehmer, Eingabe nur für den Spieler am Zug.
4. **Verbindungsabbruch:**
   - Der Client verbindet sich automatisch neu, tritt der Gruppe wieder bei und lädt den Stand neu.
   - Anwesenheit wird angezeigt, etwa „Gegner getrennt seit 0:42“.
   - Ist der Spieler am Zug länger als **5 Minuten** getrennt, kann der Gegner den Sieg beanspruchen. Das Spiel gilt dann als aufgegeben und zählt nicht für die Rangliste.
5. **Aufgeben** ist jederzeit möglich. Es zählt als Niederlage, auch für die Rangliste.

## Technik

- **SignalR-Hub** `/hubs/game`, Authentifizierung per JWT. Bei WebSockets wird das Token als `access_token` in der Query übergeben.
  - Gruppe `user-{id}`: Einladungen, Lobby-Änderungen der eigenen Spiele, Freundschaftsanfragen.
  - Gruppe `game-{id}`: `StateChanged(GameStateDto)`, `PresenceChanged`, `ChatMessage`, `Reaction`.
- Zunächst läuft nur eine API-Instanz. Für mehrere Instanzen bräuchte SignalR später einen Backplane (Redis).
- nginx leitet WebSockets bereits weiter (`Upgrade`/`Connection`).
- **Neue Tabellen** (Entwurf):
  - `online_matches`: Gastgeber, Modus, Einstellungen (JSON), öffentlich ja/nein, Status (Offen, Voll, Gestartet, Abgebrochen), `GameId`
  - `online_match_players`
  - `game_invitations`: von, an, Match, Status, `ExpiresAt`
  - `friendships`: Anfrage → angenommen, beidseitig
  - `game_chat_messages`: Spiel, Benutzer, Text (max. 200 Zeichen), Zeit
  - `player_ratings`: Benutzer, Modus, Rating, Anzahl Spiele
  - `GameEntity` bekommt `Kind` (Local/Online/Training, siehe oben), `TvToken` und `EndReason` (Regulär, Aufgegeben, Zeitüberschreitung)
- **Neue Logik-Projekte:** `Logic.Online` (Match, Einladung, Lobby, Anwesenheit, Rating) und `Logic.Social` (Freunde, Chat). Die Hub-Klasse liegt in `Service.Api` und ruft nur Logik über Interfaces auf.

## TV-Ansicht

- Route `/game/:id/tv?token=…`: nur Anzeige, ohne Anmeldung. Das ist gedacht für Fernseher oder Beamer, auf denen niemand eingeloggt ist.
- Den Link (mit QR-Code) erzeugt ein Teilnehmer im Spiel. Der Token gilt nur für dieses Spiel und kann neu erzeugt werden, wodurch der alte ungültig wird.
- Design: Broadcast-Stil aus Entwurf B (Scoreboard, Average, Checkout, letzte Aufnahme), Querformat, große Schrift.
- Funktioniert auch für **lokale** Spiele, etwa für das Board im Vereinsheim.

## Chat und Reaktionen

- Feste Reaktionen (z. B. „Gut geworfen!“, „180!“, „Glückwunsch“, „Pech“) als Ein-Tipp-Knöpfe, dazu kurze Textnachrichten mit max. 200 Zeichen.
- Nur die Teilnehmer schreiben, die TV-Ansicht zeigt die Reaktionen an. Begrenzung auf 5 Nachrichten in 10 Sekunden je Benutzer.
- Die Nachrichten werden je Spiel gespeichert, ein Melden oder Blockieren kommt erst später.

## Rangliste

- **Elo je Modus** (X01, Cricket). Startwert 1000, K = 32, nach 30 Spielen K = 16.
- Gewertet werden nur Online-Spiele 1 gegen 1, die regulär beendet oder aufgegeben wurden. Spiele, die per Zeitüberschreitung enden, zählen nicht.
- Around the Clock ist ein Training und wird online gespielt, aber nicht gewertet.
- Die Seite `/leaderboard` hat Filter nach Modus und Freunden. Eigene Position und Rating stehen im Profil und in den Statistiken.

## Etappen

| # | Branch | Inhalt |
|---|---|---|
| 0 | `feature/#14-online-games` (Teil 1) | **Bereiche Lokal / Online / Training** in der UI (App-Bar, Startseiten, gefilterte Spielelisten), `GameEntity.Kind` + Migration, Filter in Spieleliste und Statistik |
| 1 | `feature/#14-online-games` (Teil 2) | `OnlineMatch`, Einladungen, offene Lobby, Warteraum, SignalR-Hub, Live-Stand, Berechtigung je Dart, Anwesenheit, Wiederverbinden, Aufgeben, Zeitüberschreitung; Client: Online-Bereich, Einladungsliste, Warteraum, Online-Spielansicht; E2E mit zwei Browsern |
| 2 | `feature/#21-friends` | Freundesliste: Anfrage, Annehmen, Entfernen; Freunde direkt einladen; Online-Status |
| 3 | `feature/#22-tv-view` | TV-Ansicht mit Token und QR-Code, für Online- und lokale Spiele |
| 4 | `feature/#23-chat-reactions` | Chat und Reaktionen im Spiel und auf dem TV |
| 5 | `feature/#24-leaderboard` | Elo je Modus, Rangliste, Anzeige im Profil |
| 6 | `feature/#15-smart-bots` | Intelligente Bots (unverändert) |

## Offene Punkte

- Mehr als 2 Spieler online (Turniermodus, Doppel)?
- Mehrere API-Instanzen (Redis-Backplane) erst bei Bedarf.
- Chat-Moderation (Melden, Blockieren) und Wortfilter.
