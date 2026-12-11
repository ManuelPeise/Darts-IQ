# Darts-IQ – Mitspieler in Spielen an einem Gerät

Stand: Abstimmung vom 11.12.2026. Gilt für die Bereiche **Lokal** und **Training** (ein Gerät, mehrere Teilnehmer).

## Problem

Bisher kann der Ersteller jeden Benutzernamen als Mitspieler eintragen. Das hat zwei Folgen:

- **Datenschutz:** Man erfährt, welche Benutzernamen existieren, und fremde Konten tauchen in fremden Spielen auf.
- **Manipulation:** Man kann Werte in die Statistik anderer schreiben, ohne dass diese mitspielen.

## Entscheidungen

| Thema | Entscheidung |
|---|---|
| Mitglied hinzufügen | Nur mit Bestätigung durch das Mitglied: **QR-Code** mit dem eigenen Handy, **Anfrage in der App** oder ohne Bestätigung, wenn **befreundet** (ab #21) |
| Statistik für Mitglieder | Wird erst nach der Bestätigung erfasst |
| Gäste | Ihre Werte stehen im Spielergebnis. Registriert sich der Gast später, kann er seine Spiele per Link oder Code **in sein Konto übernehmen** |

## Ablauf: Mitglied am selben Gerät

1. Der Ersteller fügt „Mitglied“ hinzu. Dafür gibt es zwei Wege:
   - **QR-Code** (am Board der Normalfall): Das Spielgerät zeigt einen Code an. Der Mitspieler scannt ihn mit seinem angemeldeten Handy und tippt auf „Ich spiele mit“.
   - **Benutzername eingeben:** Der Mitspieler bekommt eine Anfrage in seiner App, live über `OnlineChanged` und im Bereich „Einladungen“, und nimmt sie dort an.

   Die Rückmeldung bei unbekanntem Namen ist immer gleich. Daran lässt sich nicht erkennen, ob es den Benutzernamen gibt.
2. Bis zur Bestätigung erscheint der Teilnehmer mit seinem Namen und dem Kennzeichen „wartet auf Bestätigung“. Das Spiel kann trotzdem schon beginnen.
3. **Bestätigt:** Der Teilnehmer ist mit dem Konto verknüpft. Seine Statistik wird für das ganze Spiel erfasst, rückwirkend aus den Darts.
4. **Abgelehnt oder nicht bestätigt:** Der Teilnehmer spielt als Gast unter dem eingegebenen Namen weiter. Es wird nichts in fremde Statistiken geschrieben.
5. Bestätigen geht bis **24 Stunden nach Spielende**. Danach verfällt der Code bzw. die Anfrage.
6. **Freunde** (ab #21) werden direkt als bestätigt hinzugefügt. Die Freundschaft selbst ist ja schon beidseitig bestätigt.

## Ablauf: Gast übernimmt seine Spiele

1. Im Ergebnis gibt es je Gast „Spiel übernehmen“ mit Link und QR-Code. Der Code ist einmalig und **7 Tage** gültig.
2. Der Gast öffnet den Link, meldet sich an oder registriert sich und bestätigt.
3. Der Gast-Teilnehmer wird in einen Benutzer-Teilnehmer umgewandelt. Seine Statistik wird aus den Darts neu berechnet.
4. Es gibt eine Sperre: Ist das Konto in diesem Spiel schon Teilnehmer, ist keine Übernahme möglich.

## Technik (Entwurf)

- **`GameParticipantEntity`:**
  - neue Felder `ClaimStatus` (keiner, ausstehend, bestätigt, abgelehnt) und `PendingUserId` (für die Anfrage in der App)
  - zusätzlich `ClaimTokenHash` und `ClaimExpiresAt`, gespeichert wie die anderen Tokens: nur der Hash, mit `SecureToken`
- **Statistik:** `UserId` ist nur bei bestätigten Teilnehmern gesetzt. Damit bleibt `SyncLegStats` unverändert, und die Statistik entsteht automatisch, sobald die Verknüpfung steht. Dafür wird einmal neu berechnet.
- **Endpunkte:**
  - `GET /api/Game/Claim/{token}`: Vorschau mit Spiel, Ersteller und Name
  - `POST /api/Game/Claim/{token}`: bestätigen, gilt für QR-Code und Gast-Übernahme
  - `POST /api/Game/ConfirmParticipation/{participantId}` und `DeclineParticipation/{participantId}` für die Anfrage in der App
- **Client:**
  - Spieler hinzufügen: „Mitglied (QR)“, „Mitglied (Name)“, „Gast“, „Bot“
  - Seite `/claim/:token`
  - Anfragen im Online-Bereich und auf der Übersicht
  - „Spiel übernehmen“ im Ergebnis
