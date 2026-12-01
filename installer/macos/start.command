#!/bin/bash
# De Slimste Mens Timer — start de server op macOS (dubbelklik, of: ./start.command)
# Eerste keer: rechtsklik -> Open (Gatekeeper vraagt eenmalig om bevestiging).

cd "$(dirname "$0")" || exit 1

# Het gedownloade pakket staat onder quarantaine; haal dat van de server-bestanden af
xattr -dr com.apple.quarantine . 2>/dev/null
chmod +x ./SlimsteMensTimerServer

# Poort 5001 (staat in appsettings.json): op macOS 12+ gebruikt AirPlay-ontvangen poort 5000
PORT=5001

echo "De Slimste Mens Timer server wordt gestart…"
echo "Lobby:  http://localhost:${PORT}/lobby.html"
echo "Stoppen: sluit dit venster of druk op Ctrl+C."
echo

# Open de lobby zodra de server draait
( sleep 3 && open "http://localhost:${PORT}/lobby.html" ) &

exec ./SlimsteMensTimerServer
