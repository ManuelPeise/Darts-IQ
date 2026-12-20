# Darts-IQ – Spielen, Mitspieler und Eingabegeräte

Stand: Abstimmung vom 11.12.2026. **Ersetzt** die Trennung Lokal/Online aus `online-plan.md` (Abschnitt „Bereiche in der UI“) und den verworfenen Entwurf `participants-plan.md`.

## Grundsatz

**Jeder Spieler gibt seine Darts selbst ein** – auf seinem eigenen, angemeldeten Gerät **oder** an einem **registrierten Eingabegerät** (z. B. Tablet am Board), mit dem er sich per QR-Code verbunden hat. „Der Ersteller tippt für alle“ gibt es nicht mehr.

Daraus folgt: Lokal und Online sind dasselbe Spiel. In der UI gibt es nur noch zwei Bereiche:

| Bereich | Route | Inhalt |
|---|---|---|
| **Spielen** | `/play` | Wettkampf: X01, Cricket, Around the Clock – neues Spiel, Einladungen, Lobby, laufende Spiele |
| **Training** | `/training` | Übungen: X01 allein, Around the Clock, Bob's 27, Segment-Training |

## Entscheidungen

| Thema | Entscheidung |
|---|---|
| Eingabe | Jeder für sich (eigenes Gerät) oder über ein registriertes Eingabegerät |
| Eingabegerät | **Eigenes Geräte-Konto**: einmal von einem Mitglied registriert (z. B. „Board Vereinsheim“), läuft dauerhaft im Board-Modus ohne Benutzeranmeldung |
| Verbindung Spieler ↔ Gerät | QR-Code am Gerät mit dem eigenen Handy scannen und bestätigen; gilt **für die Sitzung am Board** (mehrere Spiele), endet beim Abmelden oder nach **4 Stunden ohne Aktivität** |
| Gäste | Nur am Eingabegerät; Werte im Ergebnis, später per Link/Code **ins eigene Konto übernehmbar** |
| Bots | offen (siehe unten) |
| Statistik | Für alle Mitglieder – sie sind durch Anmeldung, Einladung oder Board-Sitzung bestätigt |

## Eingabegerät (Board-Modus)

1. **Registrieren:** Ein Mitglied öffnet auf dem Tablet `/board/setup`, meldet sich einmalig an und gibt dem Gerät einen Namen. Das Gerät erhält ein langlebiges **Geräte-Token** (nur Hash in der DB) und meldet das Mitglied wieder ab. Das Mitglied ist **Besitzer** des Geräts (umbenennen, sperren, löschen im Profil).
2. **Board-Modus:** („Zur Web-App“ verlässt ihn vorübergehend, „Zum Board“ führt zurück – ohne neues Einrichten.) Das Gerät zeigt dauerhaft einen **wechselnden QR-Code** (Kopplungscode, z. B. 60 s gültig) und die Liste der verbundenen Spieler.
3. **Spieler verbinden:** (Ohne freies Handy, z. B. weil es als Kamera am Stativ steht: „Ohne Handy anmelden“ am Board. Die Anmeldung dient nur der Kopplung und wird sofort beendet.) Scannen mit dem angemeldeten Handy → Seite „Mit *Board Vereinsheim* verbinden?“ → bestätigen. Ab jetzt darf das Gerät für diesen Spieler Spiele anlegen und Darts eingeben. Abmelden am Gerät oder am Handy jederzeit.
4. **Spiel am Board:** (Ist in diesem Browser ein Board mit Kamera eingerichtet, lässt sich ein Kamera-Spiel auch aus der Web-App starten: Der Spieler wird mit dem Board verbunden, das Board legt das Spiel an und übernimmt den Bildschirm.) Verbundene Spieler stehen automatisch in der Aufstellung (entfernen möglich), Gäste mit Namen hinzufügen, Modus wählen, los. Eingegeben wird am Gerät; die Spieler können parallel live auf ihrem Handy mitschauen.
5. Sicherheit: Ein Gerät kann nur für verbundene Spieler und eigene Gäste eingeben; ein gestohlenes Geräte-Token sperrt der Besitzer (oder ein Admin). Kopplungscodes sind kurzlebig und einmalig.

## Wer darf einen Dart eingeben?

Für den Teilnehmer **P** eines Spiels:

| P ist … | Erlaubt |
|---|---|
| Mitglied | P selbst (eigenes Gerät) **oder** ein Eingabegerät mit aktiver Sitzung von P |
| Gast | nur das Eingabegerät, das ihn angelegt hat |
| Bot | das Gerät/der Spieler, der das Spiel führt (falls Bots bleiben) |

Undo/Redo nur für eigene Darts (bzw. Darts der vom Gerät vertretenen Teilnehmer).

## Mitspieler finden

- **Am Board:** über Kopplung (oben). Einstieg in der Web-App: „Spielen“ → **„Am Board“** (`/play?gegner=board`). Wer angemeldet ist, wird dabei gleich mit dem Board verbunden und hier abgemeldet; die anderen verbinden sich am Board. Gibt es in diesem Browser noch kein Board, führt der Einstieg zu `/board/setup` mit „Ich spiele selbst mit“.
- **Auf eigenen Geräten:** Einladung per Benutzername (Mitspieler nimmt in der App an), offene Lobby, später Freunde (#21).
- **Gemischt** geht automatisch: z. B. zwei Spieler am Board gegen einen, der von zu Hause per Einladung mitspielt.

## Gäste übernehmen ihre Spiele

Im Ergebnis je Gast „Spiel übernehmen“ (Link + QR, 7 Tage, einmalig). Nach Anmeldung/Registrierung wird der Gast zum Mitglied-Teilnehmer und seine Statistik aus den Darts berechnet (nicht möglich, wenn das Konto im Spiel schon Teilnehmer ist).

## Technik (Entwurf)

- `GameKindEnum`: `Local`/`Online` werden zu **`Match`** (Spielen); `Training` bleibt. Datenmigration: bisherige Local/Online → Match.
- `GameParticipantEntity`: `InputDeviceId` (Gast/Teilnehmer am Board) + Felder für die Gast-Übernahme (`ClaimTokenHash`, `ClaimExpiresAt`, `ClaimStatus`).
- Neue Entities: `input_devices` (Name, Besitzer, TokenHash, gesperrt, zuletzt gesehen), `input_device_sessions` (Gerät, Benutzer, Beginn, letzte Aktivität, Ende), `device_pairing_codes` (kurzlebig).
- Authentifizierung: Geräte-JWT mit Claim `device_id` (Rolle `Device`) aus dem Geräte-Token; Benutzer-JWT wie bisher. `GameLogic` prüft je Dart die Tabelle oben.
- SignalR: Board-Geräte verbinden sich mit ihrem Geräte-JWT (Gruppe `device-{id}` für Kopplungsereignisse).
- `OnlineMatch`, Einladungen, Lobby, Live-Stand und Anwesenheit (#14 Schritt 1/2) bleiben und gelten für alle Spiele unter „Spielen“.

## Etappen

| # | Branch | Inhalt |
|---|---|---|
| 1 | `feature/#25-unified-play` | Bereiche „Spielen“ + „Training“, `Kind = Match/Training` + Migration, Berechtigung je Teilnehmer (eigene Darts), Spiel anlegen nur mit sich selbst/Eingeladenen; Client-Umbau der Bereiche |
| 2 | `feature/#26-input-devices` | Eingabegeräte: Registrierung, Geräte-Token/-JWT, QR-Kopplung, Sitzungen, Board-Modus, Gäste am Gerät |
| 3 | `feature/#14-online-games` (Schritt 3) | Client für Einladungen, Lobby, Live-Spiel, Anwesenheit – jetzt als Teil von „Spielen“ |
| 4 | `feature/#27-guest-claim` | Gast übernimmt seine Spiele |

Danach wie geplant: #21 Freunde, #22 TV-Ansicht (Board-Gerät kann gleichzeitig TV sein), #23 Chat, #24 Rangliste.

## Offene Punkte

- **Bots:** behalten (z. B. am Board oder allein auf dem eigenen Gerät gegen einen Bot) oder vorerst entfernen bis zu den intelligenten Bots (#15)?
