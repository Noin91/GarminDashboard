#!/bin/bash
# Fragt die API-Keys verdeckt ab und legt sie im macOS-Schlüsselbund ab.
set -euo pipefail

# Ein anderer Dienst nur zum Testen.
SERVICE="${KEYCHAIN_SERVICE:-GarminDashboard}"

store() {
    local account="$1" key saved
    # Über stdin statt als Argument: Argumente stehen für alle sichtbar in der Prozessliste.
    read -rsp "$account (leer lassen = unverändert): " key || key=""
    echo
    if [[ -z "$key" ]]; then
        echo "  unverändert"
        return 0
    fi
    if [[ "$key" == *[![:graph:]]* ]]; then
        echo "  Fehler: Der Key enthält Leerzeichen oder unsichtbare Zeichen." >&2
        return 1
    fi
    local quoted="${key//\\/\\\\}"
    quoted="${quoted//\"/\\\"}"
    printf 'add-generic-password -U -s "%s" -a "%s" -w "%s"\n' "$SERVICE" "$account" "$quoted" |
        security -i >/dev/null 2>&1 || true
    saved="$(security find-generic-password -s "$SERVICE" -a "$account" -w 2>/dev/null)" || saved=""
    if [[ "$saved" != "$key" ]]; then
        echo "  Fehler: Der Schlüsselbund hat den Key nicht übernommen." >&2
        return 1
    fi
    echo "  gespeichert"
}

echo "Die Eingabe bleibt unsichtbar. Einfügen mit ⌘V, dann Enter."
store "Garmin:ApiKey"
store "Anthropic:ApiKey"
echo "Fertig. Die App übernimmt neue Keys innerhalb einer Minute."
