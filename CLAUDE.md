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
    Pages/             Heute, Trainingstag, Trainingsplan, Verlauf, Sportart, Saison, Einstellungen, Profil
    Shared/            Icon.razor, MetricCard.razor, StatusBadge.razor
  Services/
    IGarminClient.cs        Schnittstelle für den Datenabruf
    GarminClient.cs         echter Abruf über die Garmin Personal API
    SyncService.cs          holt Daten und speichert sie in SQLite
    ClaudeExportService.cs  baut die Markdown-Zusammenfassung
  Persistence/              DbContext, GarminStore, CoachStore, SeasonStore, PlanStore, DayStore, Migrations (nicht `Data/`: macOS und Git verwechseln es mit `data/`)
  scripts/                  install, update, uninstall, set-keychain-secrets, app/ (App-Bundle und Icon)
  wwwroot/
    app.css                 Farben als CSS-Variablen
    lib/tabler-icons/       Icons lokal, kein CDN
```

## Garmin Personal API
- Offizielle Personal API von Garmin (seit Oktober 2026), nur für eigene Daten, Pull-Abfragen.
- Ablauf: Mit dem Personal API Key per POST ein Access Token holen, dann damit die Datenendpunkte abrufen (Bearer).
- Token-Endpunkt: `POST https://personal.connectapi.garmin.com/personalapitoken-service/personal-api/personal-api-key/token`
  mit Header `Authorization: ApiKey <key>`.
- **Die Endpunkte stehen in `docs/garmin-personal-api.md`. Nur diese verwenden, nicht raten.**
  Wenn einer fehlt, nachfragen.
- **Die Trainingsbereitschaft gibt es in der API nicht.** Die App berechnet eine eigene Einschätzung aus HFV, Schlaf
  und Body Battery (`ReadinessEstimate`) und kennzeichnet sie überall als „eigene Einschätzung“.
- Fehler wie 401, 429 und Netzwerkfehler sauber behandeln und verständlich in der UI anzeigen.

## Security-Regeln (wichtig)
- Der API-Key liegt in der Entwicklung nur in `dotnet user-secrets` unter dem Schlüssel `Garmin:ApiKey`,
  in der installierten Version nur im macOS-Schlüsselbund (Dienst `GarminDashboard`, gleiches Konto).
  Niemals in `appsettings*.json`, Code, Logs, Commits, Screenshots oder im Chat.
- Das Access Token nur im Arbeitsspeicher halten, nicht auf die Platte schreiben und nicht loggen.
- Keine echten Gesundheitsdaten ins Repo. `data/`, `*.db`, `*.db-*` und Exporte stehen in `.gitignore`.
  Für README und Tests nur erfundene Beispieldaten verwenden (`GarminDashboard.Tests/SampleData.cs`).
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
  Trittfrequenz `rotate-clockwise`, Trend `trending-up`, Verlauf `calendar`, Saison `flag`, Export `copy`, Sync `refresh`.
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
   Die Bereitschaft ist die eigene Einschätzung der App. Lässt sie sich nicht berechnen, die Empfehlung nur aus HFV
   und Schlafdauer ableiten und das im Text sagen.
   Die Regel steckt in einem eigenen `RecommendationService`, damit sie testbar ist (Unit-Tests dazu).
3. **Drei Kennzahl-Karten:** Schlaf (Dauer, Einschlaf- bis Aufwachzeit, Score), HFV Nacht (mit 7-Tage-Schnitt),
   Body Battery (Wert morgens, Ladung über Nacht).
   Darüber die Karte **„Heutiges Training“**: geplante Einheit oder gewählte Option, mit Link zum Trainingstag.
4. **Nächstes Ziel** (kleine Karte, nur mit Saisonplan): nächstes nicht optionales Event, Wochen bis dahin, aktuelle Phase.
5. **Zweispaltig:** links „Letzte 7 Nächte“ (Balken Schlafdauer, Linie HFV, Wochentage als Achse),
   rechts „Letzte Einheit“ (Sport-Icon, Name, Dauer, Ø/NP Leistung, Ø Puls).
6. **Unten zentriert:** der weiße Primär-Button „Für Claude exportieren“, kopiert den Export in die Zwischenablage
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
- **Geplante Einheiten** samt Abgleich mit Garmin: umgesetzt als Trainingsplan (siehe unten).
- **Tagesempfehlung mit geplanter Einheit:** umgesetzt als Seite „Trainingstag“ (siehe unten).
- **Erinnerung**, wenn der letzte FTP-Test länger als 8 Wochen her ist.
- Hinweis in der UI: Die App gibt Trainingsempfehlungen, keine medizinische Beratung.

## Trainingsbereich
Nur Vorschläge, **kein Export und keine Übertragung zu Garmin**. Ich lege die Workouts selbst im
Workout-Editor von Garmin Connect an. Die App soll mir das so leicht wie möglich machen.

- **Grundsatz:** Der 12-Wochen-Plan ist fest, Claude ändert ihn nie. Anpassungen passieren nur tageweise auf der Seite „Trainingstag“.
- **Navigation:** Heute, Trainingstag, Training, Saison, Einstellungen. „Training“ hat zwei Tabs (`TrainingTabs`):
  „Plan“ (`/trainingsplan`, `Trainingsplan.razor`) und „Verlauf“ (`/training`, `Verlauf.razor`, je Sportart eine Karte,
  per Klick die Tabelle). Die alte Route `/trainingsplanung` leitet auf `/trainingsplan` um.
- **Schritte** (`WorkoutStep`): Typ (Aufwärmen, Intervall, Erholung, Abkühlen, Wiederholen mit Anzahl), Dauer,
  Ziel (bpm, Watt oder RPE), Notiz. Reihenfolge und Begriffe wie im Garmin-Workout-Editor, damit ich die Einheit
  Schritt für Schritt abtippen kann. Schema und Prüfung für Claude in `StepProposal`.
- **Zielbereiche** (`TargetZones`): Watt nur, wenn im Profil eine FTP **und** das Datum des FTP-Tests stehen
  (`Profile.HasTestedFtp`). Den FTP-Wert aus Garmin nie als Grundlage nehmen. Sonst Pulsbereiche aus der HFmax im Profil,
  ohne HFmax Anstrengung (RPE). Beim App-Start und beim Speichern des Profils rechnet die App die kommenden Einheiten um,
  außer bei von Hand gesetzten Zielen (`PlanSession.ManualTarget`).
- **Profil** (`/einstellungen/profil`): HFmax, FTP aus einem Test mit Datum, Sportarten, feste Termine und verfügbare Minuten
  pro Wochentag, Freitext. Nur lokal in SQLite, nie im Repo. Ziele stehen im Saisonplan, nicht im Profil.

Noch offen:
- Profil-Diagramm je Einheit (Balken nach Intensität) als inline SVG.
- Vorlagen ohne Claude (GA1, Sweet Spot 2×15, Sweet Spot 3×12, FTP-Rampentest, Erholung).
- Ø Puls und Ø Leistung der zugeordneten Aktivität je Einheit.

## Trainingsplan (12 Wochen)
Der einzige Plan der App, im Tab „Plan“ unter „Training“ (`/trainingsplan`). Dort gibt es keinen Chat.
- **Datenmodell:** `TrainingPlan` (aktiv oder archiviert, Start immer montags), `PlanWeek`, `PlanSession`. Schritte als `WorkoutStep`,
  leer solange keine Details erzeugt sind. `PlanStore` speichert, `TrainingPlanner` hält den aktiven Plan und speichert Änderungen.
- **Tools** (`PlanProposal`): `propose_training_plan` (genau 12 Wochen, ohne Schritte),
  `propose_session_details` (Schritte zu Einheiten, die noch keine haben). `CoachChat` schickt je nach Aufgabe nur die nötigen mit.
- **Schemas:** strikt und möglichst ohne optionale Felder, die API erlaubt insgesamt 24. Zusätzlich prüft die App alles selbst.
  Kein erzwungenes `tool_choice`, das lehnt Sonnet 5.5 ab. Gesteuert wird über `Prompts/coach.md`.
- **Generieren** („Trainingsvorschlag generieren“) ersetzt einen aktiven Plan erst nach Rückfrage und archiviert ihn.
  Den Ruhetag (Saisonregel mit `key` `rest_day`) erzwingt die App, nicht nur der Prompt.
- **Von Hand bearbeiten:** Datum, Dauer, Ziel und Status je Einheit (`TrainingPlanner.EditAsync`). Ändern sich Dauer oder Ziel,
  werden die Schritte verworfen. Fehlende Schritte entstehen nur per Klick auf „Schritte erzeugen“.
- **Angepasste Tage** sind markiert: „geplant: X, gewählt: Y“.
- **Abgleich:** Aktivitäten werden nach Tag, Sportart und mindestens halber Dauer zugeordnet. Einen von Hand zurückgesetzten Status
  ordnet die App nicht erneut zu. Beim TSS immer angeben, für wie viele Einheiten ein Wert vorliegt.
- **Hinweis im Kopf der Woche** nur, wenn wirklich etwas fehlt (HFmax oder das Ergebnis eines absolvierten FTP-Tests), mit Link zum Profil.
- **Token-Grenzen:** `Anthropic:PlanMaxTokens` und `Anthropic:DayMaxTokens` in `appsettings.json`.

## Trainingstag
Seite `/tag/{JJJJ-MM-TT}`, ohne Datum heute, mit Pfeilen zum vorherigen und nächsten Tag. Vergangene Tage nur zum Ansehen.
- **Inhalt:** geplante Einheit mit Schritten, Selbstcheck (Schlafgefühl, Beine, Motivation je 1–5, Freitext),
  Optionen als Karten, Chat. Die Tageswerte (`DayValues`) zeigt die Seite nicht, sie gehen nur an Claude.
- **Datenmodell** (`TrainingDay.cs`, `DayStore`): `TrainingDay` (Selbstcheck und aktuelle Vorschläge je Tag) und `DayOverride` (Auswahl:
  Datum, geplante Einheit, gewählte Option samt Begründung). Eine Auswahl ändert den Plan nicht und gilt nicht für einen neuen Plan.
- **Tool** `propose_day_options` (`DayProposal`): 2 bis 3 Optionen. Das einzige Tool im Gespräch zum Tag, den Plan kann Claude dort nicht ändern.
- **Regeln**, die die App selbst erzwingt: am Ruhetag (`rest_day`) nur Pause, heute unter der Bereitschaftsschwelle (`readiness_floor`,
  sonst 30) nur locker oder Pause, „locker“ höchstens GA1, nur zum Profil passende Ziele.

## Saisonplan
- **Datenmodell** (`Season.cs`, `SeasonStore`, höchstens ein Plan): Motto, Phasen, Events, Kennzahl-Ziele, Regeln.
  Events haben Typ, Priorität A/B/C, „optional“ und einen Zeitraum mit Genauigkeit (Tag, Monat, Saison).
- **Seite „Saison“** (`/saison`): Zeitleiste, Countdown bis zum nächsten nicht optionalen A-Event, Events zum Abhaken,
  Kennzahlen mit Fortschritt ab Ausgangswert, Regeln. Alles direkt bearbeitbar.
- **Import und Export als JSON** (`SeasonFile`). Der Import ersetzt den ganzen Plan, meldet alle Fehler mit Fundstelle
  und lehnt unbekannte Felder ab. Neue Felder deshalb in `Parse` und `ToJson` ergänzen.
- Die Datei `data/saison-2027-2028.json` ist persönlich und bleibt in `.gitignore`. In Tests nur erfundene Pläne.
- **Ungenaue Termine:** `DateFrom` ist der früheste Termin. Countdown als „frühestens“ anzeigen, nichts schätzen.
- **Coach:** Block `season` im Datenpaket, Umgang damit in `Prompts/coach.md`. Die Regeln sind für Claude verbindlich.

## Claude-Chat in der App
- Offizielles NuGet-Paket `Anthropic`. Vor Änderungen die aktuelle Doku unter platform.claude.com/docs prüfen.
  Einziger Zugang ist `ClaudeService`, der Ablauf eines Gesprächs steckt in `CoachChat`.
- **Modelle und Kosten:** Abschnitt `Anthropic` in `appsettings.json` (`PlanningModel`, `ChatModel`, `PlanMaxTokens`, `DayMaxTokens`, `Prices`).
  Standard ist Claude Sonnet 5.5, in den Einstellungen getrennt für Planung und Chat auf Haiku 5.5 umschaltbar.
  Auswählbar sind nur Modelle mit Preis. Modellnamen und Preise nie im Code.
  Die API wird nach Tokens abgerechnet, getrennt vom claude.ai-Abo.
- **Verbrauch:** Input, Output und Cache pro Aufruf in SQLite, in den Einstellungen als Monatssumme mit geschätzten Kosten.
- **Secret:** Anthropic-API-Key nur in `dotnet user-secrets` oder im Schlüsselbund unter `Anthropic:ApiKey`. Gleiche Regeln wie beim Garmin-Key.
- **Kontext:** `TrainingContextBuilder` baut ein kompaktes JSON aus Profil, Saisonplan, letzten 14 Nächten, Aktivitäten der letzten
  14 Tage, eigener Bereitschaftseinschätzung, Umfang der letzten 12 Wochen und aktivem Trainingsplan.
  Für einen Trainingstag (`BuildDay`) stattdessen: Tageswerte, Selbstcheck, geplante Einheit, Optionen, restliche Woche, Regeln und nächste Events. Nur vorhandene Werte, keine Aktivitätsnamen.
- **Prompt Caching:** System-Prompt, Datenpaket und Verlauf.
- **System-Prompt:** `Prompts/coach.md`, ohne persönliche Daten.
- **Verlauf:** in SQLite, **genau ein Gespräch pro Trainingstag** (`Conversation.Date`, eindeutiger Index). Planerzeugung wird nicht als Gespräch gespeichert.
  Ältere Gespräche zum ganzen Plan bleiben in der Datenbank, werden aber nicht angezeigt. Frühere Nachrichten gehen nur als Text mit, höchstens die letzten 20.
  Denkblöcke nur innerhalb einer Anfragekette mitschicken, nie speichern: Sie sind an den unveränderten Kontext gebunden.
- **Fehler** (fehlender Key, 401, 429, Netzwerk) verständlich anzeigen, nie Inhalte loggen.
- Datenschutz-Hinweis auf „Trainingstag“, im Tab „Plan“ und in den Einstellungen: Nachrichten, Selbstcheck samt Freitext, Profil, Saisonplan, Werte und Trainingspläne gehen an die Claude API von Anthropic.

## Installierte Version
Läuft als LaunchAgent `de.dennis.garmindashboard` in `Production`, getrennt von der Entwicklung.

| | Entwicklung | Installiert |
|---|---|---|
| Adresse | `127.0.0.1:5044` | `127.0.0.1:5080` (`appsettings.Production.json`) |
| Daten | `data/` (`appsettings.Development.json`) | `~/Library/Application Support/GarminDashboard` |
| Keys | `UserSecretsKeyStore` | `KeychainKeyStore` (über `/usr/bin/security`) |
| Protokolle | Terminal | `~/Library/Logs/GarminDashboard/app.log` |

- **Skripte** in `scripts/`, lauffähig mit der bash 3.2 von macOS, gemeinsame Teile in `common.sh`:
  `install.sh` (auch wiederholbar), `update.sh` (sichert vorher die Datenbank), `uninstall.sh` (löscht nie Daten oder Keys),
  `set-keychain-secrets.sh`. Neue Versionen werden erst fertig gebaut, dann getauscht.
- **Erste Übernahme** von Datenbank und Saisonplan macht `install.sh`, nicht die App: Der Hintergrunddienst darf unter macOS
  nicht ohne Weiteres auf „Dokumente“ zugreifen. Vorhandene Dateien nie überschreiben.
- **Keys nie als Prozessargument** übergeben (in der Prozessliste sichtbar), sondern über stdin an `security -i`.
- **`/health`** antwortet mit „GarminDashboard ok“. Skripte und App-Bundle prüfen genau diesen Text.
- **App-Bundle:** `scripts/app/GarminDashboard.applescript`. Das Icon `icon.icns` entsteht aus `icon.swift`.
- `data/` ist in der `.csproj` ausgeschlossen, sonst würden persönliche JSON-Dateien mit veröffentlicht.
- Den Dienst nur auf meinen Wunsch installieren, aktualisieren oder entfernen.

## Arbeitsweise
- Nach jeder Änderung `dotnet build` ausführen und Fehler selbst beheben, bevor du fertig meldest.
- Neue NuGet-Pakete nur nach kurzer Begründung hinzufügen.
- Commits klein halten und auf Deutsch beschreiben.
- README mit Architekturdiagramm, Begründung der Entscheidungen und Security-Abschnitt pflegen.
