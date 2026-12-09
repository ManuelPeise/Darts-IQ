# Darts-IQ Web.Client

Frontend für Darts-IQ: Vite + React 19 + TypeScript, Tailwind CSS 4 und Komponenten im shadcn/ui-Stil.

## Start

Voraussetzungen: Node.js 22 und pnpm (`corepack enable` oder `npm i -g pnpm`). Die API muss laufen (`sources/Web.Api`, Profil `http` auf `http://localhost:5125`).

```powershell
cd sources\Web.Client
pnpm install
pnpm dev      # http://localhost:5173
pnpm build    # Typecheck + Build nach dist/
```

Im Dev-Modus leitet Vite alle Aufrufe unter `/api` an die API weiter (kein CORS nötig). Andere API-Adresse: Umgebungsvariable `DARTS_API_URL` setzen.

## Struktur

```
src/
├─ api/            Fetch-Client (Token + Refresh), DTO-Typen, Endpunkte (auth, game)
├─ auth/           AuthContext (Sitzung wiederherstellen), RequireAuth
├─ components/ui/  Basis-Komponenten im shadcn-Stil (Button, Input, Card, Segmented …)
├─ components/game Spielansicht: ScoreCard, DartSlots, Keypad, Statistik-Helfer
├─ pages/          Login, Registrierung, Start (neues Spiel), Spielseite
└─ index.css       Design-Tokens (Richtung A "Dartbar"), Dark Mode als Standard
```

## Design

- Farben, Radien und Schriften nur in `src/index.css` festlegen und über Tailwind-Klassen nutzen (`bg-surface`, `text-muted-foreground`, `text-primary`, `text-success`, `font-display` …).
- Schriften werden lokal über Fontsource ausgeliefert (keine Google-Fonts-Aufrufe).
- Weitere shadcn/ui-Komponenten: `pnpm dlx shadcn@latest add <name>` (Konfiguration in `components.json`). Der Code landet in `src/components/ui` und gehört uns.

## Sitzung

Access-Token nur im Speicher, Refresh-Token in `localStorage`. Bei 401 wird einmal automatisch erneuert. Später ggf. auf ein HttpOnly-Cookie umstellen (braucht eine API-Änderung).
