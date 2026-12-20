# CLAUDE.md

Leitfaden für Claude (und andere Entwickler) zur Arbeit im Repository **Darts-IQ**.
Sprache im Projekt: Code, Bezeichner und Commit-Messages auf **Englisch**; Kommentare, Fehlermeldungen für Benutzer und Dokumentation auf **Deutsch**.

## Projektüberblick

Darts-IQ ist eine Web-Anwendung rund um Darts.
Stack: .NET 10 Web-API, EF Core mit MySQL, JWT-Authentifizierung. Frontend: Vite + React + TypeScript (npm) mit Tailwind CSS und shadcn/ui in `sources/Web.Client`. E2E-Tests mit Playwright (`sources/Web.Client/e2e`).

```
Darts-IQ/
├─ scripts/docker/        Docker-Compose (MySQL + Mailpit) und mysql.ps1 – siehe README dort
└─ sources/               .NET-Solution (Darts-IQ.slnx)
   └─ Web.Client/         Frontend (Vite + React + TS) – siehe README dort
```

## Solution-Struktur und Abhängigkeiten

| Ordner (slnx) | Projekt | Inhalt |
|---|---|---|
| 01 Web | `Web.Api` | Startprojekt: DI-Verdrahtung (`Bundles/`), appsettings, `HttpContextCurrentUserProvider`, `.http`-Dateien |
| 02 Service | `Service.Api` | Controller (`Controllers/`), Basisklasse `ApiControllerBase` mit `Execute()` für Fehler → ProblemDetails; SignalR `Hubs/GameHub` (`/hubs/game`) + `SignalRGameNotifier` (`IGameNotifier`) |
| 03 Logic | `Logic.Game` | Spiele: `GameLogic` (API-Fassade, Speichern, Leg-Statistiken), `Engine/ThrowEngine` (Erfassung, Idempotenz, Version, Undo/Redo, Replay), `Modes/` (X01, Cricket, Around the Clock, Bob's 27, Segment-Training, Checkout-Rechner), `Bots/SimpleBot`, `Stats/`, `Settings/` |
| 03 Logic | `Logic.Bots` | Bots mit Profil (Skill + Persönlichkeit): `SystemBotCatalog` (System-Bots, stabile Schlüssel), `BotBrain` (`IBotBrain`, nächster Dart), `BotLogic`. Profil-Schnappschuss als JSON am Teilnehmer (`BotProfileJson`); alte Stufen-Bots laufen weiter über `SimpleBot`. Konzept: `docs/bot-concept.md` |
| 03 Logic | `Logic.Devices` | `DeviceLogic`: Eingabegeräte (Board-Modus) registrieren, Geräte-Token → Geräte-JWT (Claim `device_id`, Rolle `Device`), Kopplungscodes (QR), Sitzungen (4 h Inaktivität). In `GameLogic` handelt ein `GameActor` (Benutzer oder Gerät). `SensorLogic`: Kamera am Board (App `dartvision`, höchstens eine je Board) koppeln und Zustand melden, eigenes JWT (Claim `sensor_id`, Rolle `Sensor`); Live-Zustand im Speicher (`SensorStatusTracker`). `DetectionLogic`: Darts der Kamera → Aufnahme (`board_visits`, `dart_detections`) → Spielstand über `IGameLogic.SetTurnAsync`; korrigierbar, bis die Darts gezogen sind. **Caller:** Was angesagt wird, entscheidet nur `Logic.Game/Announcements/AnnouncementBuilder` (Tabelle `game_announcements`); `games.InputMode` legt den Sprecher fest (`Manual` = Browser, `Automatic` = Kamera-App), die Clients sprechen nur den fertigen Text |
| 03 Logic | `Logic.Online` | `OnlineMatchLogic`: Online-Spiele ausschreiben (Einladung/Lobby), beitreten, Einladungen, abbrechen; startet das Spiel über `IGameLogic.CreateOnlineGameAsync` (Kind = Online). Online-Regeln je Dart (nur eigene Darts, Aufgeben) liegen in `GameLogic` |
| 03 Logic | `Logic.Statistics` | `StatisticsLogic`: X01-Übersicht/Verlauf (aus `player_leg_stats`), Doppelquoten, Heatmap, Training/Cricket (aus Darts über `IGameStateProvider`) |
| 03 Logic | `Logic.Shared` | `ALogicBase`, Querschnitt: Mail (MailKit), `SecureToken`, `Images/SkiaImageProcessor` (SkiaSharp, MIT) |
| 03 Logic | `Logic.Authentication` | Login, Refresh, Logout, `TokenService`, `JwtSettings` |
| 03 Logic | `Logic.Administration` | Benutzerkonten: Registrierung, Aktivierung, Passwort ändern/vergessen/zurücksetzen; Profil (`ProfileLogic`) inkl. Profilbild und Sichtbarkeit (`ProfileVisibilityRules`); Admin-Benutzerverwaltung (`AdminLogic`), erster Admin beim Start (`AdminSeeder`) |
| 04 Data | `Data.Database` | `DartIqContext`, Repositories, `UnitOfWork`, Migrations |
| 05 Shared | `Shared.Enums` | Enums (`*Enum`) und Enum-Erweiterungen |
| 05 Shared | `Shared.Models` | `Entities/` (EF-Entities), `External/` (DTOs der API), `Internal/` (interne Modelle, Exceptions; `Internal/Game/` = Engine-Modelle) |
| 05 Shared | `Shared.Interfaces` | **Alle** Interfaces: `Data/` (Repositories, UoW), `Logic/<Bereich>/` (z. B. `Logic/Game/`), `Services/` |
| 06 Tests | `Tests.Unit` | xUnit + NSubstitute; Logik gegen gemockte `IUnitOfWork`/Repositories (`TestHelpers/FakeUnitOfWork`) |

Regeln:
- `Service.Api` und alle `Logic.*`-Projekte kennen **nur** `Shared.*` – niemals `Data.Database` oder andere `Logic.*`-Implementierungen.
  **Einzige Ausnahme:** `Logic.Shared` (Querschnitt ohne Fachlogik: `SecureToken`, Mail, Bilder, Zufall) darf von allen `Logic.*` referenziert werden.
- `Data.Database` ist die einzige Stelle mit EF Core / MySQL.
- Nur `Web.Api` referenziert alles und registriert die Implementierungen per DI.
- Neuer fachlicher Bereich = neues Projekt `Logic.<Bereich>` + Interfaces unter `Shared.Interfaces/Logic/<Bereich>/`.
- **Ohne Ausnahme:** Alle Interfaces liegen in `Shared.Interfaces`, alle Modelle in `Shared.Models` (auch engine-interne wie `IThrowEngine`/`IGameMode` bzw. `Shared.Models/Internal/Game`). `Logic.*`-Projekte enthalten nur Implementierungen.
  Dazu gehören auch Konfigurationsklassen (`*Settings` → `Shared.Models/Internal/<Bereich>/`) und SignalR-DTOs (`Shared.Models/External/<Bereich>/`). Erlaubt bleiben nur **private** verschachtelte Hilfstypen einer Implementierung (z. B. JSON-Formate im `GameSettingsSerializer`, Builder im `GameReplayer`).
- Neue Projekte in `Darts-IQ.slnx` im passenden Ordner eintragen.

## Konventionen

- **Benennung:** Entities `XyzEntity` (erben von `AEntityBase`), Enums `XyzEnum`, abstrakte Basisklassen `A…`, Logik-Klassen `XyzLogic` mit Interface `IXyzLogic`.
- **Namespaces** entsprechen Projekt + Ordner (z. B. `Shared.Models.Entities.User`). Block-Namespaces (`namespace X { … }`), keine File-scoped Namespaces.
- **Dateien:** `.cs`/`.csproj` UTF-8 mit BOM; **alle Textdateien mit CRLF** in der Arbeitskopie (Repo speichert LF, geregelt über `.gitattributes`; Ausnahme `*.sh` = LF).
- **Zeilenenden prüfen:** Nach jedem Schreiben von Dateien kontrollieren, dass keine Textdatei LF-only oder gemischt ist (sonst Git-Warnung „LF will be replaced by CRLF“). Prüfung z. B.: `grep -c $'\r$' datei` muss der Zeilenzahl entsprechen.
- **Datenzugriff** nur über `IUnitOfWork` und Repositories. Repositories speichern nie selbst; `SaveChangesAsync` der UoW setzt die Audit-Felder (`CreatedAt/By`, `UpdatedAt/By`).
- **Entities** bleiben frei von EF-Code; Mapping (Tabellennamen snake_case, Indizes, Relationen) gehört in `DartIqContext.OnModelCreating`.
- **Controller** geben nie Entities zurück, nur DTOs aus `Shared.Models/External`. Fachliche Fehler als `AuthException` (o. ä.) werfen und über `Execute()` übersetzen.
- **Admin-Regeln:** Admins können sich nicht selbst sperren oder die eigene Admin-Rolle entziehen; der letzte aktive Admin bleibt immer erhalten. Rollenänderung/Sperre beendet alle Sitzungen des Benutzers.
- **Rollen:** `UserRoleEnum` ist `[Flags]`. Werte nie ändern, neue Rollen bekommen die nächste Zweierpotenz. Pro Rolle ein `role`-Claim im JWT.
- **Spiele:** Spielstand nie speichern, immer aus `game_darts` über die Throw-Engine berechnen. Darts sind append-only (Undo setzt `RevokedAtVersion`). `games.Version` ist Concurrency-Token; `ConcurrencyConflictException` aus der Unit of Work → `Conflict`. Leg-Statistiken (`player_leg_stats`) nur für registrierte Spieler, bei jeder Änderung mit dem berechneten Stand abgleichen.
- **Tokens** (Refresh, Aktivierung, Passwort-Reset) nur als SHA256-Hash speichern, nie im Klartext; einmal verwendbar, mit Ablaufzeit. Passwortänderungen sperren alle Refresh-Tokens.
- **Zeit** immer `DateTime.UtcNow`.
- **Datenschutz (Privacy by Default, Art. 25 DSGVO):** Personenbezogene Daten anderer Spieler nur ausliefern, wenn der Spieler sie freigegeben hat. Profil-Sichtbarkeit `ProfileVisibilityEnum` (Standard `Members`) und Feld-Freigaben `ProfileFieldEnum` (Standard `None`, inkl. `Statistics`); andere Logic-Projekte prüfen Freigaben über `IProfileAccessChecker`; Regeln zentral in `ProfileVisibilityRules`. Nicht sichtbare Profile → 404 (nicht 403), damit ihre Existenz nicht verraten wird.
- **Benutzerdateien** (z. B. Profilbilder) **niemals im Dateisystem des Servers und nicht in externem Speicher** ablegen, sondern **in der Datenbank** (eigene Tabelle mit `byte[]`, getrennt von der Haupt-Entity, damit Binärdaten nur bei Bedarf geladen werden). Uploads vor dem Speichern prüfen (Größe, Format per Inhalt) und neu kodieren (Metadaten/EXIF entfernen, verkleinern).
- **NuGet:** Microsoft-Pakete auf dieselbe Patch-Version halten (aktuell 10.0.12), sonst NU1605-Downgrade-Fehler. `System.Security.Cryptography.Pkcs` ist wegen CVEs auf ≥ 10.0.13 gepinnt.
- **Sicherheitswarnungen (NU1902/NU1903)** nie ignorieren: Advisory prüfen und auf die gepatchte Version aktualisieren. `SkiaSharp` ≥ 4.148.0 (CVE-2026-58641). Uploads: Format per Codec-Header prüfen und nur JPEG/PNG/WebP dekodieren.
- **Lizenzen:** Nur Pakete mit freier Lizenz (MIT, Apache 2.0, BSD) ohne Lizenzschlüssel verwenden – z. B. kein SixLabors.ImageSharp (Split License).

## Befehle

```powershell
# Docker (MySQL :3306, Mailpit UI :8025 / SMTP :1025)
cd scripts\docker; .\mysql.ps1            # start | stop | status | logs | shell | reset

# Build & Migrationen (aus sources\)
dotnet build
dotnet ef migrations add <Name> -p Data.Database -s Web.Api
dotnet ef database update -p Data.Database -s Web.Api   # läuft auch automatisch beim API-Start (MigrateDatabase)
dotnet test Tests.Unit

# Frontend (aus sources\Web.Client; API muss auf http://localhost:5125 laufen)
npm install
npm run dev    # http://localhost:5173, /api wird an die API weitergeleitet
npm run build  # Typecheck + Produktions-Build
npm run e2e    # Playwright-E2E-Tests gegen .\mysql.ps1 -App (siehe Web.Client/README)
```

API-Referenz (nur Development): `https://localhost:7009/scalar` – dort über `Auth/Login` anmelden, `accessToken` als Bearer-Token eintragen und Endpunkte direkt ausprobieren. OpenAPI-Dokument: `/openapi/v1.json`.

Manuell testen: `sources/Web.Api/Auth.http` (Registrieren → Link in Mailpit → Login → Me → Refresh → Logout → Passwort ändern/vergessen/zurücksetzen).

Neue Logik bekommt Unit-Tests in `Tests.Unit/<Bereich>/` (Ordner = Logic-Projekt).

## Konfiguration

- Dev-Werte in `Web.Api/appsettings.Development.json` (DB root/root, JWT-Dev-Key, Mailpit).
- Produktion per Umgebungsvariablen, z. B. `Jwt__SigningKey`, `Mail__Host`, `Mail__FromAddress`, `Account__ActivationUrl`, `Account__PasswordResetUrl`, einmalig `AdminSeed__Username`/`AdminSeed__Email`/`AdminSeed__Password` (erster Admin, danach entfernen). Fehlende Pflichtwerte → App startet nicht (`ValidateOnStart`).

## Git-Workflow

- Branches: `feature/#<NN>-<kurze-beschreibung>` (z. B. `feature/#03-add-user-registration`), Basis `Master`.
- Commit-Messages: Englisch, klein geschrieben, kurze Betreffzeile, bei Bedarf Aufzählung im Body.

### Git-Regeln für Claude (verbindlich)

- **Niemals** `git commit`, `git push`, `git merge`, `git rebase`, `git reset`, `git stash` oder andere Befehle ausführen, die Historie, Branches oder Remote verändern – außer der Benutzer fordert es im Chat ausdrücklich an.
- Auch keine Branches anlegen, wechseln oder löschen ohne ausdrückliche Anweisung.
- Erlaubt sind nur lesende Befehle (`git status`, `git diff`, `git log`, `git branch`, `git show`).
- Nach abgeschlossenen Änderungen stattdessen eine **fertige Commit-Message** im obigen Stil bereitstellen (bei Bedarf Vorschlag für Aufteilung in mehrere Commits), die der Benutzer selbst verwendet.
- Eine Freigabe gilt nur für den konkret genannten Vorgang, nicht für spätere Commits oder Pushes.

## Hinweise für Claude

- Vor Strukturänderungen (Projekte anlegen/löschen, Dateien verschieben) daran erinnern, **Visual Studio zu schließen** – sonst schreibt VS die alte `Darts-IQ.slnx` bzw. gelöschte `.csproj` zurück.
- Wenn `dotnet` in der Arbeitsumgebung nicht verfügbar ist: Code sorgfältig schreiben, klar sagen, dass nicht gebaut wurde, und die Build-/Migrationsbefehle für den Benutzer angeben.
- Migrationen nicht von Hand schreiben, sondern den `dotnet ef`-Befehl nennen.
- Frontend-Design: Richtung A "Dartbar" (dunkel, Board-Rot #D9363E / -Grün #2FBF71, Inter + Space Grotesk). Tokens in `Web.Client/src/index.css`; neue Farben/Abstände nur dort definieren. Komponenten im shadcn-Stil unter `src/components/ui` (Code gehört uns, nach Bedarf anpassen).
- **Spielen & Eingabe (docs/play-concept.md):** UI-Bereiche **Spielen** (`/play`, X01/Cricket/Around the Clock) und **Training** (`/training`). Backend `GameEntity.Kind` = `Match`/`Training`. **Jeder gibt seine eigenen Darts ein** (`GameLogic.MayEnterFor`): Spieler mit Konto nur selbst, Gäste/Bots der Ersteller; Mitspieler mit Konto kommen per Einladung/Lobby (`Logic.Online`), später per Eingabegerät (QR). Bereiche/Modi im Client zentral in `Web.Client/src/components/game/areas.ts`.
- Online-Spiele, Freunde, TV-Ansicht, Chat und Rangliste: Konzept und Etappen in `docs/online-plan.md`.
- Offene Punkte: intelligente Bots (#15).
- **Darts-Kernfunktionen:** Regeln, Datenmodell und Etappen stehen in `docs/darts-core-plan.md` – vor Änderungen an Spiellogik dort nachlesen und bei Regeländerungen mitpflegen.
