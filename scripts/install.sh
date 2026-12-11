#!/bin/bash
# Installiert GarminDashboard als Dienst, der bei der Anmeldung startet.
set -euo pipefail
source "$(dirname "$0")/common.sh"
require_mac

build
stop_service

# Nur der eigene Benutzer darf Gesundheitsdaten und Protokolle lesen.
mkdir -p "$DATA_DIR" "$LOG_DIR" "$(dirname "$PLIST")"
chmod 700 "$DATA_DIR" "$LOG_DIR"

# Das übernimmt das Skript statt der App: Ein Hintergrunddienst darf unter macOS
# nicht ohne Weiteres auf „Dokumente“ zugreifen, wo das Projekt liegt.
if [[ ! -e "$DATA_DIR/garmin.db" && -f "$PROJECT_DIR/data/garmin.db" ]]; then
    say "Übernehme die Datenbank aus der Entwicklung …"
    copy_database "$PROJECT_DIR/data/garmin.db" "$DATA_DIR/garmin.db"
fi
SEASON="saison-2027-2028.json"
if [[ ! -e "$DATA_DIR/$SEASON" && -f "$PROJECT_DIR/data/$SEASON" ]]; then
    say "Übernehme $SEASON …"
    install -m 600 "$PROJECT_DIR/data/$SEASON" "$DATA_DIR/$SEASON"
fi

replace_app

# plutil schreibt die Pfade korrekt maskiert, auch mit Sonderzeichen.
plutil -create xml1 "$PLIST"
plutil -insert Label -string "$LABEL" "$PLIST"
plutil -insert ProgramArguments -array "$PLIST"
plutil -insert ProgramArguments.0 -string "$APP_DIR/GarminDashboard" "$PLIST"
plutil -insert WorkingDirectory -string "$APP_DIR" "$PLIST"
plutil -insert EnvironmentVariables -dictionary "$PLIST"
plutil -insert EnvironmentVariables.ASPNETCORE_ENVIRONMENT -string Production "$PLIST"
plutil -insert EnvironmentVariables.HOME -string "$HOME" "$PLIST"
plutil -insert RunAtLoad -bool true "$PLIST"
# Nur nach einem Absturz neu starten, nicht nach normalem Beenden.
plutil -insert KeepAlive -dictionary "$PLIST"
plutil -insert KeepAlive.SuccessfulExit -bool false "$PLIST"
plutil -insert ThrottleInterval -integer 10 "$PLIST"
plutil -insert Umask -integer 63 "$PLIST" # 077: neue Dateien nur für den eigenen Benutzer
plutil -insert StandardOutPath -string "$LOG_FILE" "$PLIST"
plutil -insert StandardErrorPath -string "$LOG_FILE" "$PLIST"

install_bundle
trim_log
start_service

echo
echo "Fertig. Öffne „Garmin Dashboard“ aus $HOME/Applications."
for account in "Garmin:ApiKey" "Anthropic:ApiKey"; do
    security find-generic-password -s GarminDashboard -a "$account" >/dev/null 2>&1 ||
        echo "Hinweis: Im Schlüsselbund fehlt $account. Hinterlegen mit: scripts/set-keychain-secrets.sh"
done
