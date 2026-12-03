#!/bin/bash
# De Slimste Mens Timer — start de server op Linux (./start.sh)

cd "$(dirname "$0")" || exit 1
chmod +x ./SlimsteMensTimerServer

# Poort staat in appsettings.json (standaard 5000)
PORT=5000

echo "De Slimste Mens Timer server wordt gestart…"
echo "Lobby:  http://localhost:${PORT}/lobby.html"
echo "Stoppen: Ctrl+C."
echo

# Open de lobby zodra de server draait (alleen als er een desktop is)
if command -v xdg-open >/dev/null 2>&1 && [ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]; then
  ( sleep 3 && xdg-open "http://localhost:${PORT}/lobby.html" >/dev/null 2>&1 ) &
fi

exec ./SlimsteMensTimerServer
