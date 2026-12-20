# Docker-Scripte – Darts-IQ

Lokale Entwicklungsumgebung in Docker: MySQL-Datenbank und Mailpit (SMTP-Testserver mit Web-UI).

## Voraussetzungen

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) installiert und gestartet
- PowerShell (Windows PowerShell 5.1 oder PowerShell 7)

## Dateien

| Datei | Zweck |
|---|---|
| `docker-compose.yml` | Definiert die Container für MySQL und Mailpit (Images, Ports, Volume, Healthchecks) |
| `mysql.ps1` | Hilfsscript zum Starten, Stoppen und Verwalten der Container |
| `redeploy.ps1` | Alles neu bauen und starten, **Datenbank wird geleert** (mit Rückfrage, `-Force` ohne) |

## Schnellstart

```powershell
cd D:\WorkBench\Darts-IQ\scripts\docker
.\mysql.ps1
```

Das Script startet beide Container und wartet, bis MySQL bereit ist (Healthcheck).

Falls die Ausführung von Scripts blockiert ist:

```powershell
powershell -ExecutionPolicy Bypass -File .\mysql.ps1
```

## Befehle

| Befehl | Beschreibung |
|---|---|
| `.\mysql.ps1` / `.\mysql.ps1 start` | Container starten und auf Bereitschaft warten |
| `.\mysql.ps1 stop` | Container stoppen (Daten bleiben erhalten) |
| `.\mysql.ps1 restart` | Container neu starten |
| `.\mysql.ps1 status` | Status des Containers anzeigen |
| `.\mysql.ps1 logs` | Logs aller Container live anzeigen (Abbruch mit `Strg+C`) |
| `.\mysql.ps1 shell` | MySQL-Konsole in der Datenbank `darts_iq` öffnen |
| `.\mysql.ps1 reset` | Container **und alle Daten** löschen (mit Rückfrage) |
| `.\mysql.ps1 -Port 3307` | Anderen Host-Port verwenden, falls 3306 belegt ist (Connection-String anpassen!) |

## Verbindungsdaten

| Parameter | Wert |
|---|---|
| Host | `localhost` |
| Port | `3306` |
| Datenbank | `darts_iq` |
| Benutzer | `root` |
| Passwort | `root` |

Connection-String (wie in `sources/Darts-IQ/Web.Api/appsettings.Development.json`):

```
server=localhost;port=3306;database=darts_iq;user=root;password=root
```

## Mailpit (E-Mail-Test)

Mailpit fängt alle E-Mails ab, die die API versendet (z. B. Aktivierungs-Mails nach der Registrierung).
Es wird nichts an echte Empfänger zugestellt.

| Parameter | Wert |
|---|---|
| Web-UI | <http://localhost:8025> |
| SMTP-Host | `localhost` |
| SMTP-Port | `1025` (ohne TLS, ohne Anmeldung) |
| Containername | `darts-iq-mailpit` |

Passende Konfiguration in `appsettings.Development.json`:

```json
"Mail": { "Host": "localhost", "Port": 1025, "UseSsl": false, "FromAddress": "noreply@darts-iq.local", "FromName": "Darts-IQ" }
```

Mails werden nicht persistiert – nach einem Neustart des Containers ist das Postfach leer.

## Details zum MySQL-Container

- **Image:** `mysql:8.4`
- **Containername:** `darts-iq-mysql`
- **Compose-Projekt:** `darts-iq`
- **Volume:** `darts-iq-mysql-data` (persistente Daten unter `/var/lib/mysql`)
- **Zeichensatz:** `utf8mb4` / `utf8mb4_unicode_ci`
- **Zeitzone:** `Europe/Berlin`
- **Neustart:** `unless-stopped` – startet mit Docker Desktop automatisch, außer er wurde manuell gestoppt

## Ohne Script (direkt mit Docker Compose)

```powershell
docker compose -f docker-compose.yml up -d      # starten
docker compose -f docker-compose.yml stop       # stoppen
docker compose -f docker-compose.yml down -v    # inkl. Daten löschen
```

## Fehlerbehebung

- **Port 1025/8025 belegt** – Andere Mail-Testserver (z. B. MailHog) stoppen.
- **„Docker läuft nicht“** – Docker Desktop starten und warten, bis es bereit ist.
- **Port 3306 belegt** – Eine lokale MySQL-Installation läuft bereits. Diese stoppen oder mit `.\mysql.ps1 -Port 3307` starten
  und den Port im Connection-String anpassen.
- **MySQL wird nicht „healthy“** – Logs prüfen mit `.\mysql.ps1 logs`.
- **Datenbank neu aufsetzen** – `.\mysql.ps1 reset`, danach `.\mysql.ps1` und ggf. EF-Migrationen erneut ausführen.

> ⚠️ Die Zugangsdaten sind nur für die lokale Entwicklung gedacht – nicht in Produktion verwenden.

## API und Web-Client als Container

Mit `-App` startet das Skript zusätzlich die API und den Web-Client (Compose-Profil `app`). Die Images werden dabei jedes Mal neu gebaut, unveränderte Schritte kommen aus dem Cache.

```powershell
.\mysql.ps1 -App
```

| Dienst | Adresse | Hinweis |
|---|---|---|
| Web-App | http://localhost:8080 | nginx liefert den Client aus und leitet `/api` an die API weiter |
| API / Scalar | http://localhost:5080/scalar | Umgebung `Development` (Dev-Signing-Key, Admin-Seed `admin` / `Admin!Dev12345`) |
| Mailpit | http://localhost:8025 | Aktivierungslinks zeigen auf http://localhost:8080 |

- Die API wartet, bis MySQL und Mailpit bereit sind, und führt die Migrationen beim Start aus.
- Ports ändern: Umgebungsvariablen `WEB_PORT` und `API_PORT` vor dem Aufruf setzen.
- Die Container nutzen dieselbe Datenbank wie die lokal gestartete API (Volume `darts-iq-mysql-data`).
- `stop`, `status`, `logs` und `reset` beziehen API und Web-Client immer mit ein.
- Dockerfiles: `sources/Web.Api/Dockerfile` (Kontext `sources/`) und `sources/Web.Client/Dockerfile` (mit `nginx.conf`).
- Netz `darts-iq` mit festem Subnetz `172.28.0.0/24`: Die API vertraut nur Proxys aus diesem Netz (`ForwardedHeaders:KnownNetworks`) und übernimmt von dort die echte Client-IP aus `X-Forwarded-For`. Kollidiert das Subnetz mit einem anderen Netz auf deinem Rechner, ändere es an beiden Stellen in `docker-compose.yml`.
