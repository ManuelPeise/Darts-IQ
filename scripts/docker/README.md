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
