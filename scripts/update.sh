#!/bin/bash
# Baut die App neu und ersetzt die installierte Version. Daten bleiben erhalten.
set -euo pipefail
source "$(dirname "$0")/common.sh"
require_mac
[[ -f "$PLIST" && -d "$APP_DIR" ]] || die "Die App ist nicht installiert. Zuerst: scripts/install.sh"

build
stop_service

if [[ -f "$DATA_DIR/garmin.db" ]]; then
    say "Sichere die Datenbank als garmin-vor-update.db …"
    copy_database "$DATA_DIR/garmin.db" "$DATA_DIR/garmin-vor-update.db"
fi
replace_app
install_bundle
trim_log
# Migrationen der Datenbank führt die App beim Start selbst aus.
start_service
echo "Das Update ist fertig."
