# Gemeinsame Pfade und Funktionen, wird von den anderen Skripten eingebunden.
# Ausgelegt auf die bash 3.2 von macOS.

LABEL="de.dennis.garmindashboard"
URL="http://127.0.0.1:5080"
DOMAIN="gui/$(id -u)"

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
APP_DIR="$HOME/Applications/GarminDashboard"
BUNDLE="$HOME/Applications/Garmin Dashboard.app"
DATA_DIR="$HOME/Library/Application Support/GarminDashboard"
LOG_DIR="$HOME/Library/Logs/GarminDashboard"
LOG_FILE="$LOG_DIR/app.log"
PLIST="$HOME/Library/LaunchAgents/$LABEL.plist"

say() { echo "→ $*"; }
die() { echo "Fehler: $*" >&2; exit 1; }

require_mac() {
    [[ "$(uname -s)" == "Darwin" && "$(uname -m)" == "arm64" ]] || die "Die Skripte laufen nur auf einem Mac mit Apple Silicon."
    [[ "$(id -u)" -ne 0 ]] || die "Bitte ohne sudo ausführen."
}

# Baut in einen Zwischenordner. Schlägt das fehl, bleibt die installierte Version unberührt.
build() {
    command -v dotnet >/dev/null || die "dotnet wurde nicht gefunden."
    mkdir -p "$HOME/Applications"
    # Neben dem Ziel, damit das Ersetzen nur ein Umbenennen ist.
    STAGING="$(mktemp -d "$HOME/Applications/.GarminDashboard.XXXXXX")"
    trap 'rm -rf "$STAGING"' EXIT
    say "Baue die App (beim ersten Mal dauert das etwas) …"
    dotnet publish "$PROJECT_DIR/GarminDashboard.csproj" -c Release -r osx-arm64 --self-contained \
        -o "$STAGING" --nologo -v quiet || die "Der Build ist fehlgeschlagen."
    [[ -x "$STAGING/GarminDashboard" ]] || die "Der Build hat kein Programm erzeugt."
    chmod 755 "$STAGING"
}

is_loaded() { launchctl print "$DOMAIN/$LABEL" >/dev/null 2>&1; }

is_healthy() { [[ "$(curl -fsS --max-time 2 "$URL/health" 2>/dev/null)" == "GarminDashboard ok" ]]; }

stop_service() {
    is_loaded || return 0
    say "Stoppe den Dienst …"
    launchctl bootout "$DOMAIN/$LABEL" 2>/dev/null || true
    for _ in $(seq 60); do
        is_loaded || return 0
        sleep 0.5
    done
    die "Der Dienst ließ sich nicht stoppen."
}

start_service() {
    if lsof -nP -iTCP:5080 -sTCP:LISTEN >/dev/null 2>&1; then
        die "Port 5080 ist schon von einem anderen Programm belegt. Prüfen mit: lsof -nP -iTCP:5080"
    fi
    say "Starte den Dienst …"
    launchctl enable "$DOMAIN/$LABEL"
    # Direkt nach dem Entladen lehnt launchd manchmal noch ab.
    local started=""
    for _ in 1 2 3 4 5; do
        if launchctl bootstrap "$DOMAIN" "$PLIST" 2>/dev/null; then started=1; break; fi
        sleep 1
    done
    [[ -n "$started" ]] || die "launchd hat den Dienst nicht angenommen."
    for _ in $(seq 60); do
        if is_healthy; then say "Der Dienst läuft: $URL"; return 0; fi
        sleep 0.5
    done
    die "Der Dienst antwortet nicht. Protokoll: $LOG_FILE"
}

# Tauscht die Dateien der gestoppten App aus.
replace_app() {
    rm -rf "$APP_DIR"
    mv "$STAGING" "$APP_DIR"
}

# launchd kürzt Protokolle nie von selbst.
trim_log() {
    if [[ -f "$LOG_FILE" && "$(stat -f %z "$LOG_FILE")" -gt 5000000 ]]; then
        mv "$LOG_FILE" "$LOG_FILE.alt"
    fi
}

# Auch mitten im Betrieb vollständig, anders als ein einfaches Kopieren.
copy_database() {
    rm -f "$2.tmp"
    sqlite3 "$1" ".timeout 5000" ".backup '$2.tmp'" || die "Die Datenbank ließ sich nicht kopieren."
    chmod 600 "$2.tmp"
    mv "$2.tmp" "$2"
}

install_bundle() {
    say "Lege „Garmin Dashboard.app“ an …"
    rm -rf "$BUNDLE"
    osacompile -o "$BUNDLE" "$PROJECT_DIR/scripts/app/GarminDashboard.applescript"
    local contents="$BUNDLE/Contents"
    cp "$PROJECT_DIR/scripts/app/icon.icns" "$contents/Resources/applet.icns"
    # Neuere macOS-Versionen bevorzugen sonst das Standard-Icon aus dem Asset-Katalog.
    rm -f "$contents/Resources/Assets.car"
    plutil -remove CFBundleIconName "$contents/Info.plist" 2>/dev/null || true
    plutil -replace CFBundleIdentifier -string "$LABEL.app" "$contents/Info.plist"
    plutil -replace CFBundleName -string "Garmin Dashboard" "$contents/Info.plist"
    # Die Änderungen machen die Signatur ungültig, deshalb lokal neu signieren.
    codesign --force --deep --sign - "$BUNDLE" 2>/dev/null || die "Die App ließ sich nicht signieren."
    touch "$BUNDLE"
}
