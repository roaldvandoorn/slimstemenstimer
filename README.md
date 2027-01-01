# De Slimste Mens Timer

A web-based score timer and game manager for the board game *De Slimste Mens* (The Smartest Person). A host runs a small server on a Windows PC; players join from their own phone's browser by scanning a QR code. No app install is needed.

> The former Android app (Delphi/FMX) was discontinued on 2026-08-30. Its source is kept in `archive/android-app/` for reference.

## Features

### Lobby & scoreboard (host, in the browser)
- Host creates a session in the browser; players join via QR scan
- Session lobby with drag-and-drop player ordering and "Start Spel" button (minimum 3 players)
- Real-time scoreboard updates as players' scores change
- "Beëindig spel" ends the game and shows a "Nieuw Spel" link for all viewers
- Sound effects (game start, clock tick, score zero, correct, wrong) with mute button
- Switchable visual themes (`quiz-show` / `classic`)
- **Rounds system**: full De Slimste Mens round structure managed from the scoreboard:
  - **3-6-9** (auto-starts with the game): 15 questions, scoring questions highlighted (3, 6, 9, 12, 15), tile per correct answer, wrong answer passes the question to the next player (the quizmaster stays fixed and answers last, on a separate question)
  - **Open Deur**: 4 correct-answer tiles per candidate; candidate controls their timer, quizmaster marks correct/wrong answers
  - **Puzzel**: 3 correct-answer tiles per candidate; same flow as Open Deur
  - **Ingelijst**: 10 picture tiles; quizmaster marks tiles, "Volgende speler" passes the question on
  - **Finale**: 2 finalists, 5 answer tiles per turn; lowest-scoring finalist goes first each question; "Volgende speler" or marking the 5th correct answer ends the turn
- **Automatic scoring** when the quizmaster marks an answer: 3-6-9 +10 (questions 3, 6, 9, 12, 15), Open Deur +20, Puzzel +30, Ingelijst +15; Finale −20 for the opponent
- **Choose the rounds** in the lobby (the Finale is always played)
- **De Galerij** (built-in questions only): eight pictures that share a hidden theme come by one at a time, +15 per picture; pictures from Wikimedia Commons (PD, CC0, CC BY, CC BY-SA), credits on `/herkomst.html`
- **Collectief Geheugen** (built-in questions only): a read-aloud story, 5 key terms, worth 10 to 50 points
- **Manual** (Dutch): [docs/HANDLEIDING.md](docs/HANDLEIDING.md), also behind the **?** button on each screen
- **Review step** (built-in questions): after each question (3-6-9: only when nobody answered it) the remaining answers are shown until **Volgende vraag / Volgende ronde**
- **Score correction**: on the host computer, click a score tile
- Round header shows current round name and progress (e.g. "Open Deur — Vraag 2 van 5")
- Active candidate and quizmaster tiles are highlighted on the scoreboard

### Player client (each player, in the phone browser)
- Scan the QR code, enter your name, join the session
- Scoring UI: countdown timer (score counts down 1 pt/s), **+ / −** buttons (the value of the current round), **↺ Herstel** to reset the score to 60 outside rounds
- **Role-aware controls**: the page shows the right controls for your current role:
  - **Kandidaat** (candidate): one button **Start → Stop**, with **Hervatten** after Stop (not in the Finale); the quizmaster or scoreboard moves the game on
  - **Quizmaster**: ✓ Goed / ✗ Fout answer buttons; Ingelijst tile grid (10 buttons) + Volgende speler
  - **Other players**: + / − always available for score corrections during hectic rounds
- **Role indicator**: "KANDIDAAT" or "QUIZMASTER" label when you have a role
- Live mini-overview of other players' scores:
  - **Portrait** (phones): compact tiles below the controls
  - **Landscape** (tablets, monitors): sidebar to the left of the controls
- **Auto-resume**: after a page refresh or a screen lock, a player is returned to their game automatically — no re-entering their name, no lost score. Identity is kept per browser tab (`sessionStorage`), so closing the tab itself means rejoining via the QR code.

## Project structure

```
SlimsteMensTimerServer/
  SlimsteMensTimerServer.sln
  SlimsteMensTimerServer/
    Program.cs                  ← DI, SignalR, CORS, static files, Windows Service hosting
    appsettings.json            ← port (5000), StaleSeconds, SessionTimeoutHours, MaxPlayersPerSession
    appsettings.example.json    ← documented config reference
    Controllers/                ← REST API: sessions, players, QR code, rounds, status
    Hubs/GameHub.cs             ← SignalR hub
    Models/                     ← Session, Player, SessionState, RoundContext, RoundState
    Services/                   ← SessionStore, HeartbeatMonitor, IpAddressHelper, RoundService
    wwwroot/                    ← lobby.html, scoreboard.html, player.html, status.html, JS, CSS, audio/
installer/
  SlimsteMensTimerServer.iss    ← Inno Setup script (built in CI on tag push)
postman/                        ← Postman collection for REST integration testing
.github/workflows/ci.yml        ← build & test on push/PR; release on v*.*.* tags
SETUP.md                        ← Dutch non-technical setup guide
RELEASING.md                    ← release guide for the developer
archive/android-app/            ← discontinued Delphi/FMX Android app (reference only)
claude/
  PLAN.md                       ← current execution plan
  PROGRESS.md                   ← progress log
  improvements.md               ← backlog
```

## Download (pre-built releases)

The latest server release is available on the [GitHub Releases page](../../releases/latest). Each release includes:

| File | Use |
|------|-----|
| `SlimsteMensTimerServer-vX.X.X-Setup.exe` | **Recommended.** One-click Windows installer — registers the server as a Windows Service (auto-start on boot), opens firewall port 5000, and adds Start Menu shortcuts to open the lobby and start/stop the service. |
| `SlimsteMensTimerServer-vX.X.X-win-x64.zip` | Portable zip — extract and run `SlimsteMensTimerServer.exe` directly. No installation required. |
| `SlimsteMensTimerServer-vX.X.X-osx-x64.zip` | macOS, Intel Macs — see [Running on macOS](#running-on-macos). |
| `SlimsteMensTimerServer-vX.X.X-osx-arm64.zip` | macOS, Apple Silicon (M1 and newer) — see [Running on macOS](#running-on-macos). |
| `SlimsteMensTimerServer-vX.X.X-linux-x64.tar.gz` | Linux, 64-bit PC/laptop — see [Running on Linux](#running-on-linux). |
| `SlimsteMensTimerServer-vX.X.X-linux-arm64.tar.gz` | Linux, ARM64 (e.g. Raspberry Pi 4/5 with a 64-bit OS) — see [Running on Linux](#running-on-linux). |

No .NET runtime installation is needed — both artefacts are self-contained.

### Windows warning: "Unknown publisher" / SmartScreen

The installer and the exe are **not code-signed** (a certificate costs money), so Windows shows *Unknown publisher* in the UAC prompt and may show a blue SmartScreen window ("Windows protected your PC"). This is expected. To continue: click **More info** → **Run anyway**. The portable zip may need the same step on first start (or right-click the file → Properties → **Unblock**).

### Running on macOS

Requires macOS 12 (Monterey) or newer. The Intel build is tested on a real Mac (macOS 13); the Apple Silicon build is only smoke-tested in CI. Pick `osx-arm64` for Apple Silicon (M1 and newer) or `osx-x64` for Intel Macs (*About this Mac* shows which one you have).

1. Download and unzip the matching zip; you get a folder `SlimsteMensTimerServer`.
2. Open the folder and **right-click `start.command` → Open** (the first time only; macOS asks for confirmation because the app is not notarized — *Gatekeeper*). If macOS still refuses, run once in Terminal: `xattr -dr com.apple.quarantine <folder>`.
3. A Terminal window opens, the server starts and the lobby opens at `http://localhost:5001/lobby.html`. Close the window (or press Ctrl+C) to stop the server.
4. macOS may ask whether `SlimsteMensTimerServer` may accept incoming network connections — choose **Allow**, otherwise the phones cannot connect.

Differences with Windows: there is no installer and no background service (the server runs while the Terminal window is open), and the port is **5001** instead of 5000, because macOS 12+ uses port 5000 for *AirPlay Receiver*. The port is set in `appsettings.json` (`Urls`).

### Running on Linux

The Linux builds (`linux-x64`, `linux-arm64`) are self-contained single files, smoke-tested in CI on a native x64 and a native ARM64 runner; they have not been tried on real hardware yet. Unpack with `tar -xzf SlimsteMensTimerServer-vX.X.X-linux-x64.tar.gz`, then run `./SlimsteMensTimerServer/start.sh` (or the `SlimsteMensTimerServer` binary directly). The port is **5000** (`appsettings.json`, `Urls`); open the lobby at `http://<ip>:5000/lobby.html` and allow the port in your firewall if needed (e.g. `sudo ufw allow 5000/tcp`). Data (used questions, your own questions) lives in `~/.local/share/SlimsteMensTimer`. There is no installer; to run it as a service, use a systemd unit such as:

```ini
[Service]
ExecStart=/opt/slimstemens/SlimsteMensTimerServer
WorkingDirectory=/opt/slimstemens
Restart=on-failure

[Install]
WantedBy=multi-user.target
```

If the binary complains about ICU libraries on a minimal system, install `libicu` or set `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`.

---

## Building and running

**Requirements:** .NET 8 SDK, and Visual Studio 2022 or JetBrains Rider (optional).

```bash
cd SlimsteMensTimerServer/SlimsteMensTimerServer
dotnet run
```

Or open `SlimsteMensTimerServer.sln` in Visual Studio 2022 and press **F5**.

The server listens on `http://0.0.0.0:5000`. On startup it logs the LAN IP address, e.g.:

```
Server running — join URL base: http://192.168.1.5:5000
```

Open `http://<lan-ip>:5000` in a browser to reach the lobby.

## Network requirements

- The server machine and all phones must be on the **same local network** (Wi-Fi).
- The server uses plain HTTP (not HTTPS).
- **Browser extensions on the host machine:** ad and privacy blockers (e.g. uBlock Origin Lite, Privacy Badger) can silently block requests of the lobby and scoreboard. Known symptom: the *Vragen* switch in the lobby (physical cards / internal question list) does not stick, so the game starts without questions. If something does not work in the host's browser, try an incognito window, or allow-list the server address (`localhost:5000` or the LAN IP) in the extension. Phones are normally not affected.
- **Managing questions:** on the server machine open `http://localhost:5000/admin/questions.html` to browse the bank, switch questions off, check a CSV file (dry-run) and import it, or export a round. You can also add, edit or delete a single question with the form (optionally with topics), and clear the *used* marks per round without starting a lobby. A built-in question is never changed: editing it makes a modified copy and switches the original off. Your own questions are stored in the data folder (`questions/`), so they survive updates. The lobby footer links to this page. The page only works on the host machine.
- **Topics and balancing:** every question can carry topics (16, see `questions/README.md`); the built-in questions are tagged. Within a round the game prefers a question whose topic has not come up yet (soft preference: it never blocks a draw; questions without topics count as neutral; switch off with `GameSettings:TopicBalance`). On import, topics come as an extra column (`topics`; Puzzel: `topics1,topics2,topics3`) or as a second `…topics.csv` file; the admin page shows the number of questions per topic.
- **Writing your own question lists** (for later import): see [`questions/FORMAT.md`](questions/FORMAT.md) — CSV format per round, duplicate rules, example prompts for Claude or other AI models, and `python questions/validate_questions.py --check <file>` to validate a new file.
- **Which questions were already asked** is remembered in `used.json` in the data folder (`%ProgramData%\SlimsteMensTimer` on Windows, `~/Library/Application Support/SlimsteMensTimer` on macOS, `~/.local/share/SlimsteMensTimer` on Linux; configurable with `GameSettings:DataPath`), so consecutive games and restarts do not repeat questions. The lobby shows a hint when a round is running out of new questions and has a *Gebruikte vragen wissen* link (host machine only) to start over; deleting `used.json` does the same. The folder is kept when you uninstall.
- If the server machine has a **VPN active**, it may advertise the wrong IP in the QR code. `IpAddressHelper` prefers `192.168.x.x`, but if the QR code is unreachable, disable the VPN before starting the server.

## How to play

1. **Start the server** on the host machine (or let the Windows Service do it).
2. **Open the browser** at `http://<server-ip>:5000` and click **Nieuwe Sessie**.
3. **Each player** scans the QR code with their phone camera, enters their name and taps **Meedoen**.
4. Optionally drag players into the desired order in the lobby, then click **Start Spel**.
5. Players use their role-specific buttons; correct answers are scored automatically — scores update on the scoreboard in real time.
6. The host starts each next round from the scoreboard; **Beëindig spel** ends the game.

## Architecture

### Server REST API

| Endpoint | Method | Description |
|---|---|---|
| `/api/sessions` | POST | Create session → `{ sessionId, joinUrl }` |
| `/api/sessions/{id}` | GET | Get session state, player list and round context |
| `/api/sessions/{id}/playerorder` | PUT | Set player order (lobby only; must be a permutation of all player IDs) |
| `/api/sessions/{id}/start` | POST | Start the game (min. 3 players; auto-starts Round369) |
| `/api/sessions/{id}` | DELETE | End and delete the session |
| `/api/sessions/{id}/players` | POST | Register player → `{ playerId }` |
| `/api/sessions/{id}/players` | GET | List all players |
| `/api/sessions/{id}/players/{pid}/score` | PUT | Push score update |
| `/api/sessions/{id}/players/{pid}/score/adjust` | POST | Add a delta to the score |
| `/api/sessions/{id}/players/{pid}/score/correct` | PUT | Overrule a score (host computer only) |
| `/api/sessions/{id}/players/{pid}/heartbeat` | POST | Keep-alive (every 15 s) |
| `/api/sessions/{id}/qr` | GET | QR code PNG encoding the join URL |
| `/api/sessions/{id}/rounds/start/{roundName}` | POST | Start a named round (opendeur, puzzel, ingelijst, finale) |
| `/api/sessions/{id}/rounds/correct` | POST | Round369: mark current tile correct, advance question |
| `/api/sessions/{id}/rounds/nextturn` | POST | Advance candidate/quizmaster roles per round rules |
| `/api/sessions/{id}/rounds/continue` | POST | Leave the review step (next question or round) |
| `/api/sessions/{id}/rounds/nextquestion` | POST | OpenDeur/Puzzel/Ingelijst: finish the question ("Volgende"); other rounds: advance question index |
| `/api/sessions/{id}/rounds/marktile/{i}` | POST | Mark answer tile i as correct |
| `/api/status` | GET | Version, uptime, active sessions, total players |
| `/health` | GET | ASP.NET health check |

### SignalR events (server → browser)

| Event | Trigger |
|---|---|
| `PlayerJoined` | Player registered |
| `ScoreUpdated` | Score pushed |
| `PlayerWentStale` | No heartbeat for 30 s |
| `PlayerReturned` | Heartbeat or score received from stale player |
| `GameStarted` | Host clicked Start Spel |
| `GameEnded` | Host ended the session or 2-hour idle timeout |
| `TimerStarted` | A player started their countdown |
| `TimerStopped` | A player stopped their countdown |
| `AnswerSound` | A player or the scoreboard triggered a correct/wrong sound |
| `RoundChanged` | A new round started (carries full RoundContext) |
| `TileMarked` | An answer tile was marked correct (tileIndex, round) |
| `QuestionAdvanced` | Question index incremented (questionIndex) |
| `TurnAdvanced` | Candidate/quizmaster changed (candidateId, quizmasterId, questionIndex) |
