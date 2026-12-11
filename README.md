# GarminDashboard

Ein lokales Dashboard für die eigenen Garmin-Daten: Schlaf, HFV, Body Battery, Stress und Training.
Ein Klick erzeugt daraus eine kompakte Zusammenfassung für einen Claude-Chat. Dazu kommen ein Saisonplan,
ein 12-Wochen-Trainingsplan und eine tägliche Trainingsempfehlung.

Die App läuft ausschließlich auf dem eigenen Mac, ohne Cloud und ohne Tracker.
Sie gibt Trainingsempfehlungen, keine medizinische Beratung.

## Architektur

```mermaid
flowchart LR
    Browser -- "nur 127.0.0.1" --> App["Blazor Server (.NET 11)"]
    App -- "lesen und schreiben" --> DB[("SQLite")]
    App -- "API-Keys" --> Keys["Schlüsselbund oder user-secrets"]
    App -- "Werte abrufen" --> Garmin["Garmin Personal API"]
    App -- "Planen und Chat, nur auf Klick" --> Claude["Claude API"]
```

| Entscheidung | Warum |
|---|---|
| Blazor Server statt WebAssembly | Alle Aufrufe an Garmin und Claude laufen auf dem Server. Keys und Token gelangen nie in den Browser. |
| SQLite | Eine Datei, kein Datenbankserver, einfach zu sichern. |
| Diagramme als inline SVG | Keine Chart-Bibliothek und keine externen Skripte nötig. |
| Regeln im Code statt nur im Prompt | Ruhetag, Bereitschaft und Zielbereiche prüft die App bei jedem Vorschlag von Claude selbst nach. |
| LaunchAgent statt Docker | macOS startet die App bei der Anmeldung und nach einem Absturz, ohne weitere Software. |

## Als Programm installieren

Voraussetzungen: ein Mac mit Apple Silicon und zum Bauen das .NET 11 SDK. Im Terminal, im Projektordner:

```bash
scripts/set-keychain-secrets.sh   # API-Keys einmalig im Schlüsselbund hinterlegen
scripts/install.sh                # bauen, installieren, starten
```

Danach öffnet **Garmin Dashboard** aus `~/Applications` das Dashboard im Browser. Die App läuft im Hintergrund
und startet bei jeder Anmeldung von selbst.

| Aufgabe | Befehl |
|---|---|
| Nach Codeänderungen aktualisieren | `scripts/update.sh` |
| Keys ändern | `scripts/set-keychain-secrets.sh` |
| Entfernen, Daten und Keys bleiben | `scripts/uninstall.sh` |
| Protokoll ansehen | `open -t ~/Library/Logs/GarminDashboard/app.log` |

| Was | Wo |
|---|---|
| Programm | `~/Applications/GarminDashboard` |
| Daten | `~/Library/Application Support/GarminDashboard` |
| Protokolle | `~/Library/Logs/GarminDashboard` |
| Dienst | `~/Library/LaunchAgents/de.dennis.garmindashboard.plist` |

Bei der ersten Installation werden Datenbank und Saisonplan aus `data/` kopiert. Danach sind Entwicklung und
installierte Version getrennt: Änderungen in der einen erscheinen nicht in der anderen.
Vor jedem Update sichert das Skript die Datenbank als `garmin-vor-update.db`.

## Entwickeln

```bash
dotnet run                          # http://127.0.0.1:5044, Daten in data/
dotnet test GarminDashboard.Tests
```

Beide Versionen können gleichzeitig laufen. In der Entwicklung liegen die Keys in den user-secrets:

```bash
dotnet user-secrets set "Garmin:ApiKey" "<key>"
dotnet user-secrets set "Anthropic:ApiKey" "<key>"
```

## Sicherheit

- **Nur lokal:** Der Server lauscht fest auf `127.0.0.1` und ist aus dem Netzwerk nicht erreichbar.
- **Keys:** installiert im verschlüsselten macOS-Schlüsselbund, in der Entwicklung in den user-secrets außerhalb des Repos.
  Sie werden nie geloggt, nie im Browser angezeigt und nicht als Prozessargument übergeben.
  Grenze: Programme, die unter demselben Benutzer laufen, können die Keys über `security` ebenfalls auslesen.
- **Garmin-Token:** nur im Arbeitsspeicher.
- **Gesundheitsdaten:** nie im Repo. Die Ordner für Daten und Protokolle darf nur der eigene Benutzer öffnen. Tests nutzen erfundene Werte.
- **Claude:** Erst beim Planen oder Chatten gehen die dafür nötigen Daten an die API von Anthropic. Die Oberfläche weist darauf hin.
- **Browser:** Eine Content Security Policy erlaubt nur eigene Ressourcen, keine CDNs oder externen Schriften.

## Lizenzen

[Tabler Icons](https://tabler.io/icons) (MIT) und [Inter](https://rsms.me/inter/) (OFL) liegen lokal im Projekt.
