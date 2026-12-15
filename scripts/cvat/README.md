# CVAT (lokal) – Markieren der DartVision-Testbilder

Lokale Instanz von [CVAT](https://github.com/cvat-ai/cvat) (MIT-Lizenz) im Docker. Dient dazu, in den Testbildern
die Dartspitzen zu markieren (Ground Truth in Millimetern, später ggf. Trainingsdaten).

## Voraussetzungen

- Docker Desktop (läuft)
- Git
- ca. 4 GB freier Arbeitsspeicher für die Container

## Erste Einrichtung

```powershell
cd scripts\cvat
.\cvat.ps1 install     # lädt CVAT v2.86.0 nach D:\WorkBench\cvat (außerhalb des Repos)
.\cvat.ps1 start       # erster Start lädt die Images (einige Minuten)
.\cvat.ps1 admin       # Administrator-Konto anlegen
```

Dann im Browser: **http://localhost:8090** und mit dem Administrator anmelden.

Port 8090 statt des CVAT-Standards 8080, weil `scripts\docker\mysql.ps1 -App` den Port 8080 nutzt.
Anderer Port: `.\cvat.ps1 start -Port 8091`.

## Bilder

Der Ordner `sources\dartvision\DartVision` (dorthin holt `adb pull` die Aufnahmen) ist in CVAT schreibgeschützt
als **Share** eingebunden. Beim Anlegen einer Aufgabe: *Select files → Connected file share* → Sitzungsordner wählen.
Es wird nichts hochgeladen; die Bilder bleiben auf dem Rechner.

Hinweis: Die Aufnahmen tragen eine feste EXIF-Drehung (Hochformat), die nicht der echten Lage entspricht.
CVAT zeigt sie daher evtl. gedreht – für das Markieren unerheblich, der Import rechnet mit den Rohkoordinaten.

## Befehle

| Befehl | Wirkung |
|---|---|
| `.\cvat.ps1 start` | starten |
| `.\cvat.ps1 stop` | stoppen (Daten bleiben erhalten) |
| `.\cvat.ps1 status` | Container anzeigen |
| `.\cvat.ps1 logs` | Server-Logs |
| `.\cvat.ps1 admin` | Administrator anlegen |
| `.\cvat.ps1 update` | auf die im Skript eingetragene Version wechseln |
| `.\cvat.ps1 reset` | Container **und alle Markierungen** löschen (mit Rückfrage) |

Markierungen vor einem `reset` immer exportieren (*Export task dataset → CVAT for images 1.1*).
