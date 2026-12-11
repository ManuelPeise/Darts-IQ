# Darts-IQ Web.Client

Frontend für Darts-IQ: Vite + React 19 + TypeScript, Tailwind CSS 4 und Komponenten im shadcn/ui-Stil.

## Start

Voraussetzungen: Node.js 22 mit npm. Die API muss laufen (`sources/Web.Api`, Profil `http` auf `http://localhost:5125`).

```powershell
cd sources\Web.Client
npm install
npm run dev  # http://localhost:5173
npm run build # Typecheck + Build nach dist/
```

Im Dev-Modus leitet Vite alle Aufrufe unter `/api` an die API weiter (kein CORS nötig). Andere API-Adresse: Umgebungsvariable `DARTS_API_URL` setzen.

## Struktur

```
src/
├─ api/            Fetch-Client (Token + Refresh), DTO-Typen, Endpunkte (auth, game)
├─ auth/           AuthContext (Sitzung wiederherstellen), RequireAuth
├─ live/           SignalR-Verbindung (/hubs/game), LiveBridge (Cache-Aktualisierung), Anwesenheit
├─ components/ui/  Basis-Komponenten im shadcn-Stil (Button, Input, Card, Segmented …)
├─ components/game Spielansicht: ScoreCard, DartSlots, Keypad, Statistik-Helfer
├─ pages/          Login, Registrierung, Start (neues Spiel), Spielseite
└─ index.css       Design-Tokens (Richtung A "Dartbar"), Dark Mode als Standard
```

## Design

- Farben, Radien und Schriften nur in `src/index.css` festlegen und über Tailwind-Klassen nutzen (`bg-surface`, `text-muted-foreground`, `text-primary`, `text-success`, `font-display` …).
- Schriften werden lokal über Fontsource ausgeliefert (keine Google-Fonts-Aufrufe).
- Weitere shadcn/ui-Komponenten: `npx shadcn@latest add <name>` (Konfiguration in `components.json`). Der Code landet in `src/components/ui` und gehört uns.

## Sitzung

Access-Token nur im Speicher, Refresh-Token in `localStorage`. Bei 401 wird einmal automatisch erneuert. Später ggf. auf ein HttpOnly-Cookie umstellen (braucht eine API-Änderung).

## E2E-Tests (Playwright)

Die Tests laufen gegen eine komplette Umgebung mit API, Datenbank und Mailpit. Aktivierungs- und Passwort-Links holen sie über die Mailpit-API ab. Jeder Test legt eigene Benutzer an, deshalb laufen die Tests parallel und brauchen keine Vorbereitung der Datenbank.

```powershell
# einmalig
npm install
npx playwright install chromium

# Umgebung starten (Docker, Web-App auf :8080)
..\..\scripts\docker\mysql.ps1 -App

npm run e2e            # alle Tests, je einmal als Handy (Pixel 7) und Desktop (1440×900)
npm run e2e:ui         # interaktiv
npm run e2e:report     # HTML-Bericht des letzten Laufs
```

Gegen `npm run dev` mit lokal gestarteter API testen: `$env:E2E_BASE_URL = "http://localhost:5173"`. Die API braucht dann ein höheres Anmelde-Limit, z. B. `RateLimiting:AuthPermitLimit = 1000` in `appsettings.Development.json`. Sonst laufen die vielen Anmeldungen in HTTP 429. Im Docker-Betrieb ist das Limit bereits erhöht (`AUTH_RATE_LIMIT`).

| Datei | Inhalt |
|---|---|
| `e2e/areas.spec.ts` | Bereiche Lokal/Online/Training getrennt (Navigation, Modi, Spielelisten, Rückweg aus dem Spiel) |
| `e2e/online.spec.ts` | Zwei Browser: einladen/annehmen und abwechselnd live spielen, Aufgeben, Lobby, fremde Darts per API → 403 |
| `e2e/auth.spec.ts` | Registrierung mit Mail-Aktivierung, Login, falsches Passwort, Passwort zurücksetzen, Weiterleitung zum Login |
| `e2e/x01.spec.ts` | X01 bis zum Sieg (inkl. Rückgängig, Anwurf-Wechsel), Bot wirft selbstständig |
| `e2e/modes.spec.ts` | Segment-Training bis zum Ergebnis, Cricket-Marks und -Punkte, Eingabe per Dartscheibe |
| `e2e/profile.spec.ts` | Profil öffentlich schalten und anonym ansehen, privates Profil, App-Bar und Abmelden |
