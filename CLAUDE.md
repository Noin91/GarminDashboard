# GarminDashboard

Persönliches Dashboard für meine eigenen Garmin-Daten (Schlaf, HFV, Body Battery, Stress, Aktivitäten).
Hauptzweck: Ein Klick erzeugt eine kompakte Zusammenfassung, die ich in einen Claude-Chat kopiere,
statt Screenshots zu machen. Nebenzweck: vorzeigbares Portfolio-Projekt mit Fokus auf sauberem Secret-Handling.

Sprache: Antworten, Kommentare und UI-Texte auf Deutsch. Fachbegriffe dürfen englisch bleiben.

## Rahmenbedingungen
- Läuft nur lokal auf meinem Mac (Apple Silicon/macOS). Kein Cloud-Deployment, keine Kosten.
- .NET 11 SDK, VS Code mit C# Dev Kit.
- Keine kostenpflichtigen Pakete oder Dienste.
- Ich habe 8–10 Stunden pro Woche. Lieber kleine, lauffähige Schritte als große Umbauten.

## Stack und Architektur
- **Blazor Web App, Render-Modus Interactive Server**, ein einziges Projekt.
  Der gesamte Garmin-Zugriff läuft serverseitig. Key und Token gelangen nie in den Browser.
- **EF Core mit SQLite** für den Verlauf (eine Datei, z. B. `data/garmin.db`, in `.gitignore`).
- Kestrel lauscht nur auf `127.0.0.1` (nicht `0.0.0.0`).

Geplante Struktur:
```
GarminDashboard/
  Components/
    Layout/            Navigation, MainLayout
    Pages/             Heute, Schlaf & HFV, Aktivitäten, Export
    Shared/            Icon.razor, MetricCard.razor, StatusBadge.razor
  Services/
    IGarminClient.cs        Schnittstelle für den Datenabruf
    GarminClient.cs         echter Abruf über die Garmin Personal API
    MockGarminClient.cs     Beispieldaten für Entwicklung ohne Key
    SyncService.cs          holt Daten und speichert sie in SQLite
    ClaudeExportService.cs  baut die Markdown-Zusammenfassung
  Persistence/              DbContext, GarminStore, Migrations (nicht `Data/`: macOS und Git verwechseln es mit `data/`)
  wwwroot/
    app.css                 Farben als CSS-Variablen
    lib/tabler-icons/       Icons lokal, kein CDN
```

Umschalten Mock/echt über `appsettings.Development.json`: `"Garmin": { "UseMock": true }`.
Solange die echten Endpunkte nicht bekannt sind, immer mit `UseMock: true` arbeiten.

## Garmin Personal API
- Offizielle Personal API von Garmin (seit Oktober 2026), nur für eigene Daten, Pull-Abfragen.
- Ablauf: Mit dem Personal API Key per POST ein Access Token holen, dann damit die Datenendpunkte abrufen (Bearer).
- Token-Endpunkt: `POST https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token`
  mit Header `Authorization: ApiKey <key>`.
- **Die Pfade der Datenendpunkte stehen in der Swagger-Doku von Garmin. Nicht raten.**
  Wenn sie fehlen, nachfragen und bis dahin den Mock verwenden.
- Ob die Trainingsbereitschaft über die API kommt, ist unklar. Falls nicht, im Export aus HFV und Schlaf beschreiben, nicht erfinden.
- Fehler wie 401, 429 und Netzwerkfehler sauber behandeln und verständlich in der UI anzeigen.

## Security-Regeln (wichtig)
- Der API-Key liegt nur in `dotnet user-secrets` unter dem Schlüssel `Garmin:ApiKey`.
  Niemals in `appsettings*.json`, Code, Logs, Commits, Screenshots oder im Chat.
- Das Access Token nur im Arbeitsspeicher halten, nicht auf die Platte schreiben und nicht loggen.
- Keine echten Gesundheitsdaten ins Repo. `data/`, `*.db`, `*.db-*` und Exporte stehen in `.gitignore`.
  Für README und Tests nur Beispieldaten aus dem Mock verwenden.
- gitleaks als Pre-Commit-Hook vorsehen (`.gitleaks.toml` im Repo).
- Eine Content Security Policy setzen, die nur eigene Ressourcen erlaubt (`default-src 'self'`),
  angepasst an das, was Blazor Server braucht (WebSocket zu localhost).
- Keine externen CDNs, Fonts oder Tracker.
- Wenn eine Änderung Sicherheit berührt, kurz erklären, was sie schützt.

## Design
Dunkle Farbpalette „Midnight“: fast schwarze, leicht bläuliche Flächen mit hellblauem Akzent. Flach, ohne Schatten und Verläufe. Alle Farben als CSS-Variablen in `wwwroot/app.css`, keine Hex-Werte außerhalb dieser Datei.

```css
:root {
  --bg:             #0A0C10; /* Sidebar */
  --bg-content:     #0F1218; /* Inhaltsfläche */
  --surface:        #12161D;
  --surface-raised: #1A2029;
  --surface-muted:  #262D38; /* inaktive Balken, Trennflächen */
  --border:         rgba(255,255,255,0.05);
  --text:           #F3F4F6;
  --text-muted:     #8B93A1;
  --text-subtle:    #768090; /* nur auf --bg und --surface, sonst zu wenig Kontrast */
  --accent:         #6EA8FE; /* Diagrammlinien, aktive Balken, Fokus */
  --accent-soft:    rgba(110,168,254,0.12);
  --accent-text:    #9EC1FF; /* Links, Pill-Text */
  --good:           #4CC38A;
  --good-soft:      rgba(76,195,138,0.12);
  --good-text:      #6FD3A0;
  --medium:         #E3B341;
  --medium-soft:    rgba(227,179,65,0.12);
  --medium-text:    #E9C46A;
  --bad:            #F0716B;
  --bad-soft:       rgba(240,113,107,0.12);
  --bad-text:       #F4948F;
  --radius:         8px;
  --radius-card:    12px;

  --fs-page:        22px; /* Seitenüberschrift */
  --fs-metric:      22px; /* Kennzahlen */
  --fs-title:       15px; /* Kartentitel */
  --fs-body:        13px; /* Fließtext, Navigation, Buttons */
  --fs-meta:        12px; /* Metadaten, Labels, Diagramme */
  --fw-regular:     400;
  --fw-title:       450;
  --fw-medium:      500;
}
```

Schrift: **Inter als variable Schrift** (`wwwroot/lib/inter/InterVariable.woff2`, lokal, OFL-Lizenz), `font-optical-sizing: auto`.
Auf `body`: `-webkit-font-smoothing: antialiased`, `-moz-osx-font-smoothing: grayscale`, `text-rendering: optimizeLegibility`.

| Element | Größe | Gewicht | Weiteres |
|---|---|---|---|
| Seitenüberschrift | 22px | 500 | letter-spacing -0.02em |
| Kartentitel | 15px | 450 | letter-spacing -0.01em |
| Kennzahlen (große Zahlen) | 22px | 400 | Tabellenziffern (tnum) |
| Fließtext | 13px | 400 | line-height 1.6 |
| Metadaten und Labels | 12px | 400 | |
| Navigation | 13px | 400, aktiver Punkt 500 | |

Regeln:
- Ampelfarben nur für Bewertungen und Fehler.
- Status-Pills: Hintergrund `*-soft`, Text `*-text`, kein Rahmen, `border-radius: 999px`.
- Genau ein weißer Primär-Button pro Seite: „Für Claude exportieren“ (Hintergrund `--text`, Schrift `--bg`).
  Alle anderen Buttons sind sekundär: nur Text in `--text-muted`, ohne Rahmen.
- Navigation: Hintergrund `--bg`, aktiver Punkt `--surface-raised`. Die Inhaltsfläche ist mit `--bg-content` etwas heller, dazwischen `--border`.
- Icon-Kacheln: `--surface-raised`. Gesundheits-Icons `--accent`, Sport-Icons `--text`, Meta-Icons `--text-muted`.
- Diagramme: aktive Werte `--accent` (z. B. letzte Nacht), übrige Balken `--surface-muted`, Hilfslinien `--border`.
  Weil `--surface-muted` wenig Kontrast hat, steht der Wert immer als Text am Balken.
- Kontraste müssen WCAG AA erfüllen. `--text-subtle` nur auf `--bg` und `--surface` verwenden.
- Kein Text unter 12px und kein Gewicht unter 400, auch nicht in Diagrammen (SVG-Text nicht mitskalieren).
- Schriftgrößen und Gewichte nur über die CSS-Variablen setzen.
- Bootstrap-Styles und Bootstrap-Icons aus der Blazor-Vorlage entfernen.

## Icons
- **Tabler Icons (Outline, MIT-Lizenz)**, lokal unter `wwwroot/lib/tabler-icons`, kein CDN, keine `-filled`-Varianten.
- Einheitlich über eine Komponente: `<Icon Name="moon" Size="20" />`, die Farbe erbt das Icon vom Elternelement.
- Farblogik: Gesundheitswerte in `--accent`, Sportarten in `--text`, Meta-Infos in `--text-muted`.
- Zuordnung: Schlaf `moon`, HFV `heart-rate-monitor`, Body Battery `battery-charging`, Bereitschaft `gauge`,
  Stress `brain`, Rad `bike`, Kraft `barbell`, Dauer `clock`, Leistung `bolt`, Puls `heartbeat`,
  Trittfrequenz `rotate-clockwise`, Trend `trending-up`, Verlauf `calendar`, Export `copy`, Sync `refresh`.
- Badminton: vorerst `ball-tennis`, später eigenes SVG (Federball) im gleichen Linienstil.

## Startseite (Begrüßung, Route `/`)
Die Startseite ist das Erste, was ich morgens öffne. Aufbau von oben nach unten:
1. **Kopfzeile:** Datum und Zeitpunkt der Daten („Daten von 06:24“), darunter die Begrüßung je nach Uhrzeit
   („Guten Morgen“ bis 11 Uhr, „Guten Tag“ bis 18 Uhr, sonst „Guten Abend“) mit Namen.
   Der Name kommt aus `appsettings.json` (`"Dashboard": { "UserName": "..." }`), nicht hart codiert.
   Rechts ein sekundärer Button „Synchronisieren“.
2. **Tagesempfehlung (große Karte):** Ring mit der Trainingsbereitschaft in Ampelfarbe, Titel mit Empfehlung,
   Badge mit Bewertung, ein Satz Begründung. Regel:
   - Bereitschaft über 50 und Nacht-HFV im Normalbereich (≥ 7-Tage-Schnitt minus 10 %): „Intensive Einheit möglich“ (gut)
   - Bereitschaft 30–50: „GA1 oder Ruhetag“ (mittel)
   - Bereitschaft unter 30: „Ruhetag“ (schlecht)
   Liefert die API keine Bereitschaft, die Empfehlung nur aus HFV und Schlafdauer ableiten und das im Text sagen.
   Die Regel steckt in einem eigenen `RecommendationService`, damit sie testbar ist (Unit-Tests dazu).
3. **Drei Kennzahl-Karten:** Schlaf (Dauer, Einschlaf- bis Aufwachzeit, Score), HFV Nacht (mit 7-Tage-Schnitt),
   Body Battery (Wert morgens, Ladung über Nacht).
4. **Zweispaltig:** links „Letzte 7 Nächte“ (Balken Schlafdauer, Linie HFV, Wochentage als Achse),
   rechts „Letzte Einheit“ (Sport-Icon, Name, Dauer, Ø/NP Leistung, Ø Puls).
5. **Unten zentriert:** der weiße Primär-Button „Für Claude exportieren“, kopiert den Export in die Zwischenablage
   und zeigt kurz „Kopiert“.

Diagramme als einfaches inline SVG in einer Razor-Komponente, keine Chart-Bibliothek.
Fehlen Daten (z. B. noch nicht synchronisiert), freundlicher Leerzustand mit Button „Synchronisieren“ statt Fehlermeldung.

## Claude-Export
Der Export ist das wichtigste Feature. Er erzeugt Markdown, das in die Zwischenablage kopiert wird, kurz und vollständig:
- Letzte Nacht: Einschlaf- und Aufwachzeit, Dauer, Phasen (Tief, Leicht, REM, Wach), Unruhe, Sleep Score, Stress
- HFV: Nachtwert, 7-Tage-Schnitt, Status; Body Battery morgens
- 7-Tage-Trend: Schlafdauer und HFV pro Nacht als kleine Tabelle
- Letzte Aktivität(en): Typ, Dauer, Ø/NP Leistung, Ø/max. Puls, Trittfrequenz, Intervalle mit Ø-Werten
- Nur Werte ausgeben, die wirklich vorliegen. Fehlende Werte als „nicht verfügbar“ kennzeichnen, nichts schätzen.

## Roadmap (in dieser Reihenfolge, jede Phase muss lauffähig sein)
1. **Grundgerüst und Startseite im Mock-Modus** (Design, Icons, Beispieldaten, Export)
2. **Echte Garmin-Daten** (GarminClient nach Swagger, SyncService, SQLite)
3. **Trainingssteuerung** (siehe unten)
4. **Claude-Chat in der App** (siehe unten)
Nicht mit einer Phase anfangen, bevor die vorherige gebaut und getestet ist.

## Trainingssteuerung (Phase 3)
- **Einstellungen-Seite:** FTP, HFmax, Laktatschwelle (optional), Datum des letzten FTP-Tests.
  Diese Werte nur lokal in SQLite speichern, nicht in Konfigurationsdateien im Repo.
- **Zonen** aus FTP (Leistung) und HFmax (Puls) berechnen und anzeigen. GA1 = 60–75 % HFmax.
- **Belastungsmanagement:** pro Einheit TSS (aus NP, IF und FTP; ohne Wattmessung, etwa bei Badminton
  und Kraft, ersatzweise ein pulsbasierter Wert wie TRIMP, klar gekennzeichnet).
  Daraus Fitness (CTL, 42 Tage), Ermüdung (ATL, 7 Tage) und Form (TSB = CTL − ATL) als Verlauf.
  Formeln in einem eigenen `TrainingLoadService` mit Unit-Tests.
- **Wochenplan:** geplante Einheiten pro Tag (Typ: GA1, Sweet Spot, FTP-Test, Badminton, Kraft, Ruhetag;
  Dauer; Ziel-Puls oder Ziel-Watt; Notiz). Abgleich geplant und tatsächlich, wenn Garmin-Daten da sind.
- **Tagesempfehlung erweitern:** Bereitschaft und Regel von der Startseite plus geplante Einheit
  („Geplant: Sweet Spot. Empfehlung: auf GA1 reduzieren“).
- **Erinnerung**, wenn der letzte FTP-Test länger als 8 Wochen her ist.
- Hinweis in der UI: Die App gibt Trainingsempfehlungen, keine medizinische Beratung.

## Trainingsbereich (Teil von Phase 3 und 4)
Nur Vorschläge, **kein Export und keine Übertragung zu Garmin**. Ich lege die Workouts selbst im
Workout-Editor von Garmin Connect an. Die App soll mir das so leicht wie möglich machen.
- **Seite „Training“:** Liste der vorgeschlagenen Einheiten der Woche mit Status
  (Vorschlag, übernommen, in Garmin angelegt, absolviert, verworfen).
- **Datenmodell:** Workout mit Name, Sportart, geplantem Datum, Begründung und einer Liste von Schritten.
  Schritt = Typ (Aufwärmen, Intervall, Erholung, Abkühlen, Wiederholen mit Anzahl), Dauer,
  Ziel (Pulsbereich in bpm oder Leistungsbereich in Watt, optional Trittfrequenz), Notiz.
- **Darstellung im Aufbau des Garmin-Workout-Editors:** gleiche Reihenfolge und Begriffe
  (Aufwärmen, Intervall, Erholung, Wiederholen, Abkühlen; Ziel „Herzfrequenz, benutzerdefiniert“ bzw. „Leistung“),
  damit ich die Einheit Schritt für Schritt abtippen kann. Dazu ein Profil-Diagramm (Balken nach Intensität) als inline SVG.
- **Ziele:** Solange kein FTP-Test eingetragen ist, Ziele über den Puls (aus HFmax). Danach über Watt (aus FTP).
- **Herkunft:** Phase 3 = Vorlagen in der App (GA1, Sweet Spot 2×15, Sweet Spot 3×12, FTP-Rampentest, Erholung),
  auswählbar und mit den eigenen Zonen befüllt. Phase 4 = Claude schlägt Einheiten vor (Tool `propose_workout`,
  das nur einen Entwurf anlegt). Übernehmen immer erst nach meinem Klick.
- **Abgleich:** Wenn eine passende Garmin-Aktivität am geplanten Tag kommt, Status auf „absolviert“
  setzen und geplante gegen tatsächliche Werte (Dauer, Ø Puls, Ø Leistung) anzeigen.

## Claude-Chat in der App (Phase 4)
- Offizielles NuGet-Paket `Anthropic` (C# SDK von Anthropic). Vor dem Einbau die aktuelle Doku unter
  platform.claude.com/docs prüfen, das SDK ist noch in Beta.
- **Kosten:** Die API wird nach Tokens abgerechnet, getrennt vom claude.ai-Abo.
  Standardmodell: Claude Haiku 5.5 (günstig). Sonnet 5.5 nur per Umschalter in den Einstellungen.
  Modellnamen in der Konfiguration, nicht im Code.
  Pro Antwort `max_tokens` begrenzen (z. B. 1024). Prompt Caching für den System-Prompt nutzen.
  Token-Verbrauch pro Nachricht speichern und in den Einstellungen als Monatssumme anzeigen.
- **Secret:** Anthropic-API-Key nur in `dotnet user-secrets` unter `Anthropic:ApiKey`. Gleiche Regeln wie beim Garmin-Key.
- **Kontext:** Nicht alle Daten in jede Anfrage packen. Claude bekommt Tools (Function Calling), die gezielt
  aus SQLite lesen, z. B. `get_sleep(from, to)`, `get_hrv(from, to)`, `get_activities(from, to)`,
  `get_training_load(from, to)`, `get_week_plan(week)`. Die Tools sind nur lesend.
  Ausnahme: Vorschläge für den Wochenplan zeigt die App als Entwurf, den ich per Klick übernehme.
- **System-Prompt** (Datei `Prompts/coach.md`, im Repo, ohne persönliche Daten): Rolle als Trainingscoach,
  Antworten auf Deutsch, erst die Antwort, dann die Begründung, Entscheidungsregel zur Bereitschaft,
  keine medizinischen Diagnosen, bei auffälligen Beschwerden an den Arzt verweisen,
  nur mit Werten argumentieren, die über die Tools vorliegen.
- **Persönliches Profil** (Gesundheit, Vorlieben) nur lokal in SQLite und über die Einstellungen pflegbar, nie im Repo.
- **Chat-Seite:** Antworten gestreamt anzeigen, Verlauf lokal in SQLite speichern, Button „Neuer Chat“.
- Datenschutz-Hinweis in den Einstellungen: Chat-Nachrichten und abgefragte Werte gehen an die Claude API von Anthropic.

## Arbeitsweise
- Nach jeder Änderung `dotnet build` ausführen und Fehler selbst beheben, bevor du fertig meldest.
- Neue NuGet-Pakete nur nach kurzer Begründung hinzufügen.
- Commits klein halten und auf Deutsch beschreiben.
- README mit Architekturdiagramm, Begründung der Entscheidungen und Security-Abschnitt pflegen.
