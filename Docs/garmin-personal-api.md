# Garmin Connect Personal API – Endpunkte für das GarminDashboard

Quelle: Swagger-Doku „Garmin Connect Personal API 1.0.0 (OAS3)“,
https://developer.garmin.com/gc-developer-program/personal/swagger-docs/ (ausgelesen am 11.12.2026).
Bei Abweichungen gilt die Swagger-Doku. Beispielantworten dort aufklappen, bevor DTOs gebaut werden.

## Server und Authentifizierung
- Base URL: `https://personal.connectapi.garmin.com`
- Token holen: `POST /personalapitoken-service/personal-api/personal-api-key/token`
  mit Header `Authorization: ApiKey <Personal API Key>`
- Datenendpunkte: `Authorization: Bearer <Access Token>`
- Alle Endpunkte sind `GET` und nur lesend. Datumsformat `YYYY-MM-DD`.
- Lebensdauer des Tokens und Rate Limits sind in der Doku nicht angegeben:
  Token im Speicher cachen, bei 401 einmal neu holen; bei 429 abbrechen und in der UI melden.

## Für das Dashboard benötigt

| Zweck | Endpunkt | Parameter | Hinweise |
|---|---|---|---|
| Schlaf (Zeitraum) | `/sleep-service/sleep/dailySleepSummariesByDate` | Query: `startDate`, `endDate` | max. 31 Tage. Felder u. a. `calendarDate`, `sleepTimeSeconds`, `deepSleepSeconds`, `lightSleepSeconds`, `remSleepSeconds`, `awakeSleepSeconds`, `sleepStartTimestampLocal`, `sleepEndTimestampLocal` |
| Schlaf (ein Tag, detailliert) | `/sleep-service/sleep/dailySleep` | Query: `date` | Für Sleep Score und Details; Score-Felder in der Beispielantwort prüfen (`SleepScoreItem`) |
| HFV (Zeitraum) | `/hrv-service/hrv/daily/{fromDate}/{toDate}` | Pfad | Antwort `hrvSummaries[]` mit `calendarDate`, `lastNightAvg`, `weeklyAvg`, `lastNight5MinHigh`, `baseline` (`lowUpper`, `balancedLow`, `balancedUpper`), `status` |
| HFV (ein Tag) | `/hrv-service/hrv/{calendarDate}` | Pfad | Nachtverlauf (`HrvReadingDTO`) für Diagramme |
| Body Battery | `/wellness-service/wellness/bodyBattery/reports/daily` | Query: `startDate`, `endDate`, optional `chunks` | max. 31 Tage. Felder `date`, `charged`, `drained`, `bodyBatteryValuesArray` |
| Stress | `/usersummary-service/stats/stress/daily/{startDate}/{endDate}` | Pfad | max. 28 Tage. `values` ist ein Objekt mit dynamischen Schlüsseln, an echter Antwort prüfen |
| Tageszusammenfassung | `/usersummary-service/v2/dailysummaries` | Query: `startDate`, `endDate` | max. 1 Jahr. Enthält u. a. Herzfrequenz, Stress, Body Battery als V2-DTOs; einige Felder sind JSON als String (z. B. `movement`) |
| Aktivitäten (Liste) | `/activitylist-service/activities/search/activities` | Query: `startDate`, `endDate`, `start` (0), `limit` (99), `sortOrder` (desc), `activityType` u. a. | Felder u. a. `activityId`, `activityName`, `startTimeLocal`, `activityType.typeKey`, `duration`, `movingDuration`, `distance`, `averageHR`, `maxHR`, `avgPower`, `maxPower`, `normPower`, `trainingStressScore`, `intensityFactor`, `averageBikingCadenceInRevPerMinute`, `aerobicTrainingEffect`, `anaerobicTrainingEffect`, `activityTrainingLoad`, `hrTimeInZone_1..5`, `powerTimeInZone_1..7` |
| Aktivität (Detail) | `/activity-service/activity/{activityId}` | Pfad | Für Intervalle/Splits prüfen, ob `splitSummaries` enthalten sind |
| Workout einer Aktivität | `/activity-service/activity/{activityId}/workouts` | Pfad | Strukturiertes Workout, das während der Aktivität lief |
| FIT-Datei | `/download-service/files/activity/{activityId}` | Pfad | Optional, später für eigene Intervallauswertung |
| Ruhepuls / Tagespuls | `/wellness-service/wellness/dailyHeartRate` | Query prüfen | Optional |
| Pulszonen | `/biometric-service/heartRateZones/v2` | – | Zum Abgleich mit HFmax 198 |
| Profil-Einstellungen | `/userprofile-service/userprofile/settings` | – | Optional (Einheiten, Zeitzone) |

## Nicht in der Personal API
- **Trainingsbereitschaft (Training Readiness)** gibt es nicht als Endpunkt. Die App berechnet eine eigene
  Einschätzung aus HFV (Nachtwert gegen Baseline/7-Tage-Schnitt), Schlafdauer, Sleep Score und Body Battery
  und kennzeichnet sie in der UI als „eigene Einschätzung“, nicht als Garmin-Wert.
- Kein Schreibzugriff (keine Workouts, keine Kalender-Einträge).

## Sync-Strategie
- Täglicher Sync: letzte 7 Tage für Schlaf, HFV, Body Battery, Stress, Aktivitäten (überschreibt vorhandene Tage,
  weil Garmin Werte nachträglich korrigiert).
- Erster Sync: bis zu 90 Tage rückwärts in Blöcken, die die Maximalspannen einhalten (Schlaf/Body Battery 31, Stress 28).
- Zwischen den Aufrufen kurze Pause, keine parallelen Massenabrufe.
