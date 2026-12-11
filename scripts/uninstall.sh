#!/bin/bash
# Entfernt Dienst und App. Daten und API-Keys bleiben erhalten.
set -euo pipefail
source "$(dirname "$0")/common.sh"
require_mac

stop_service
rm -f "$PLIST"
rm -rf "$APP_DIR" "$BUNDLE"

cat <<HINT
GarminDashboard ist deinstalliert.

Absichtlich nicht gelöscht:
  Daten:          $DATA_DIR
  Protokolle:     $LOG_DIR
  Schlüsselbund:  Dienst „GarminDashboard“ (Konten Garmin:ApiKey und Anthropic:ApiKey)

Die Keys entfernst du bei Bedarf in der App „Schlüsselbundverwaltung“.
HINT
