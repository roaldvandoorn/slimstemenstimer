# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

A web-based system for the board game "De Slimste Mens" (The Smartest Person):

- **Web server** — ASP.NET Core 8 (C#) application that manages game sessions, the round structure, and hosts all web UIs (lobby, scoreboard, browser player client). Real-time updates via SignalR.
- **Browser player client** — `player.html` / `player.js`; each player joins from their phone's browser by scanning a QR code. No app install.

The former Delphi/FMX Android app was **discontinued on 2026-08-30**. Its source lives in `archive/android-app/` for reference only — do not modify or build it.

## Working Method

1. After every step, save knowledge and progress in files in the `claude/` subfolder
2. Analyse relevant source before proposing changes
3. Propose code changes, then **present the plan and wait for developer approval** before executing
4. Execute approved plan; update `claude/PLAN.md` and `claude/PROGRESS.md` after each step
5. Documentation in Markdown (not Word)
6. Bugs are tracked as GitHub issues (in English); the plan lists the issue number per step. A commit that resolves one says `Fixes #<n>` (partial work: `Refs #<n>`), so the push to `main` closes it

The plan lives in `claude/PLAN.md` and progress tracking in `claude/PROGRESS.md`. Always check these before starting work.

## Available IDEs & Tools

- **Visual Studio 2022** — ASP.NET Core server (preferred for .NET)
- **JetBrains Rider** — alternative .NET IDE
- **Visual Studio Code** — general purpose
- **Delphi 13.1** — installed, but only relevant for the archived Android app

## Available Package Managers

- **Chocolatey** — system-level packages
- **npm** — Node.js packages
- **NuGet** — via `dotnet add package`

**Always request explicit permission before installing any packages.**

## Available Runtimes

- **Python 3.13**
- **Node.js**
- **.NET 8 / ASP.NET Core 8**

## Available Databases

- SQL Server 2025, Interbase 2020 (server currently uses in-memory store; SQLite planned for the question database, Phase 11)

## Repository Structure

```
SlimsteMensTimerServer/
  SlimsteMensTimerServer.sln
  SlimsteMensTimerServer/
    Program.cs                  ← DI, SignalR, origin check, static files; UseWindowsService() for service hosting
    Controllers/                ← REST API (sessions, players, QR code, rounds, status)
    Hubs/GameHub.cs             ← SignalR hub
    Models/                     ← Session, Player, SessionState, RoundContext, RoundState, StartupInfo
    Services/                   ← SessionStore, HeartbeatMonitor, IpAddressHelper, RoundService
    wwwroot/                    ← lobby.html, scoreboard.html, player.html, status.html, JS, CSS, audio/
    appsettings.json            ← runtime config (urls, GameSettings)
    appsettings.example.json    ← documented config reference
installer/
  SlimsteMensTimerServer.iss    ← Inno Setup script; compiled in CI on tag push
  lobby.url                     ← Internet Shortcut bundled into installer (Start Menu)
postman/                        ← Postman collection for REST integration testing
.github/workflows/
  ci.yml                        ← build-and-test on every push/PR; release + package-macos (osx-arm64/osx-x64 zips) on v*.*.* tags; package-macos also via workflow_dispatch
docs/HANDLEIDING.md             ← Dutch manual per screen; shown in the app (chapter headings `## Lobby|Scorebord|Telefoon`, `wwwroot/js/help.js`). Update it when a button changes
SETUP.md                        ← Dutch non-technical setup guide (server → join via browser)
RELEASING.md                    ← developer release guide
archive/android-app/            ← discontinued Delphi/FMX Android app (reference only)
claude/
  PLAN.md                       ← step-by-step execution plan (current phase)
  PROGRESS.md                   ← progress log (current phase)
  improvements.md               ← backlog of improvements with priority matrix
  archive/                      ← completed phase plans and progress logs
```

## Build & Deploy

### Server (Visual Studio 2022 or Rider)
- Open `SlimsteMensTimerServer/SlimsteMensTimerServer.sln`
- Run with F5 or `dotnet run` in the project folder
- Listens on `http://0.0.0.0:5000` by default
- Server and phones must be on the same local network
- `UseWindowsService()` is active but is a no-op outside the SCM; normal dev/debug runs are unaffected

### Tests
- xUnit project `SlimsteMensTimerServer/SlimsteMensTimerServer.Tests` (pure `RoundService` logic: Round369 regression + OpenDeur/Puzzel/Ingelijst algorithm). Run `dotnet test SlimsteMensTimerServer/SlimsteMensTimerServer.sln`; `ci.yml` runs it too.

### Release / installer (GitHub Actions)
- Push a `v*.*.*` tag to trigger the release pipeline
- CI builds a self-contained win-x64 single-file exe, creates a portable zip and an Inno Setup installer
- Both artefacts are attached to the GitHub Release automatically
- Inno Setup script: `installer/SlimsteMensTimerServer.iss`; version passed via `/DMyAppVersion` using `#ifndef` guard
- macOS packages (job `package-macos`): self-contained single-file `osx-arm64` + `osx-x64`, port 5001 (AirPlay uses 5000), `installer/macos/start.command`, ad-hoc `codesign`, CI smoke test; no installer/service. Linux packages (job `package-linux`, runners `ubuntu-latest` + `ubuntu-24.04-arm`): self-contained single-file `linux-x64` + `linux-arm64` as `.tar.gz`, port 5000, `installer/linux/start.sh`, native CI smoke test, no installer/service. `IpAddressHelper` enumerates NICs (cross-platform), DNS only as fallback

## Server Architecture

### REST API (`/api/...`)
- `POST /api/sessions` → create session
- `GET /api/sessions/{id}` → session state, players, round context
- `PUT /api/sessions/{id}/roundselection` (`{"rounds":["Round369",…]}`, Lobby only) → rounds of this game (#34); the Finale is always added; `GET session` returns `rounds`; starting a switched-off round → 409
- `PUT /api/sessions/{id}/playerorder` → set player order (Lobby only; must be an exact permutation of player IDs)
- `POST /api/sessions/{id}/start` → start game (min. 3 players; initialises Round369)
- `POST /api/sessions/{id}/players` → register player (409 if session full)
- `PUT /api/sessions/{id}/players/{pid}/score` → set score (absolute, clamped 0–1000; phones use it only for Herstel)
- `POST /api/sessions/{id}/players/{pid}/score/adjust` (`{"delta":n}`) → add to the server's score (clock ticks, ±20), clamped 0–1000, serialised in `SessionStore`; a positive delta in the Finale → 409 (body has the current `score`)
- `PUT /api/sessions/{id}/players/{pid}/score/correct` (`{"score":n}`, 0–1000) → **host machine only** (403): scoreboard score tile → dialog; may raise in the Finale, 0 for a finalist ends the game
- `POST /api/sessions/{id}/players/{pid}/heartbeat` → keep-alive
- `GET /api/sessions/{id}/qr` → QR code PNG
- `GET /api/status` → JSON: version, uptimeSeconds, activeSessions, totalPlayers
- `GET /health` → ASP.NET health check (200 Healthy)
- `POST /api/sessions/{id}/rounds/start/{roundName}` → start named round (opendeur, puzzel, ingelijst, finale); Round369 auto-starts with game
- `POST /api/sessions/{id}/rounds/correct` → Round369 only: award points, mark current tile correct + advance question (`?questionIndex=n` optional, stale → 409)
- `POST /api/sessions/{id}/rounds/nextturn` → advance candidate/quizmaster per round rules; plays wrong-answer sound in Round369; in the question rounds and the Finale "Volgende speler" (quizmaster or scoreboard, never the candidate) passes the turn (RoundChanged broadcast); optional `?candidateId=&questionIndex=` = the turn the caller saw, out of date → 409
- `POST /api/sessions/{id}/rounds/continue` → review step: "Volgende vraag / Volgende ronde" (409 when nothing to continue)
- `POST /api/sessions/{id}/rounds/nextquestion` → OpenDeur/Puzzel/Ingelijst: finishes the whole question (next question, or `roundComplete` after the last; no button in the UI uses it); other rounds: advance question index without role change
- `POST /api/sessions/{id}/rounds/marktile/{i}` → mark answer tile i correct (0-based) and award the points; already marked = no-op; `?questionIndex=n` optional, stale → 409
- `PUT /api/sessions/{id}/questionmode` (`{"mode":"PhysicalCards"|"Internal"}`, Lobby only, else 409; Internal needs the question bank) → chosen in the lobby, applies to the whole game; `GET session` returns `questionMode` + `questionsAvailable`; broadcast `QuestionModeChanged`
- `GET /api/questions/status?players=n` → per round `total`, `unused`, `needed` (3-6-9 15, Open Deur/Puzzel/Ingelijst = players, Finale 5), `low`; plus `persistent`, `isLocal` (lobby pool hint)
- `POST /api/questions/reset` → forget used questions (also `used.json`); host machine only (loopback or the machine's own address), else 403
- `GET /api/questions/bank/{round}` (round369|opendeur|puzzel|ingelijst|finale) → all questions incl. answers; `PUT .../{round}/{key}/disabled` (`{"disabled":bool}`); `POST .../{round}/import[?commit=true]` (body = CSV text, or JSON `{csv, topics}` with an optional second file in topics-file format; dry-run unless commit; invalid rows skipped, Puzzel renumbered; topics column `topics` / Puzzel `topics1..3`, merged from the second file on question text (Puzzel + group, else position); report has `fileWarnings`); `GET .../{round}/export` → CSV; single question: `POST .../{round}` (create), `PUT .../{round}/{key}` (replace; a built-in question is copied to the user file and the original disabled), `DELETE .../{round}/{key}` (user questions only, 409 otherwise), `POST .../{round}/validate` (`{fields, topics, key?}` → `{ok, errors, warnings}`), `POST .../{round}/reset-used`; bodies `{fields:[...column order...], topics:[[...]] (Puzzel: 3 lists)}`. **All host machine only (403 otherwise)**; admin page `/admin/questions.html`. User CSVs live in `<data dir>/questions/` (imports `<round>_import_*.csv`, single questions `<round>_handmatig.csv`; optional `topics` column, Puzzel topics in `<file>.topics.csv`), disabled keys in `<data dir>/disabled.json`, topics of built-in questions in `<data dir>/topics.json` (key → tags; used when only the topics of a built-in question are edited); format rules in `questions/FORMAT.md`
- `POST .../rounds/skip?draw=n` → scoreboard's "Vraag overslaan" (#39): disables the question and draws another, turn unchanged; only while `canSkip` (no Start, mark or passed turn; not the quizmaster's 3-6-9 attempt; Internal mode). `draw` counts drawn questions (stale → 409). Payload `canSkip`, `draw`
- `POST .../rounds/gallery/start` (candidate's Start), `POST .../rounds/gallery/next?slide=n` (quizmaster passes a picture, stale → 409), `GET .../rounds/gallery/pictures/{token}/{i}` → De Galerij (#33)
- `GET /api/sessions/{id}/rounds/answers?playerId=` → Internal mode: full answers of the current question, only for the current quizmaster (403 otherwise)

### Round system (`Services/RoundService.cs`, `Models/RoundContext.cs`)
- `RoundState` enum: `None, Round369, OpenDeur, Puzzel, Ingelijst, Galerij, CollectiefGeheugen, Finale, Ended`
- Round order and selection (#34): `RoundService.RoundOrder`, `IsPlayable`, `NextRound`, `InitialiseFirstRound`; payload `nextRound` drives the scoreboard's start button and the review step's continue
- **De Galerij (#33)**: on by default, internal questions only. Screens: scoreboard `#galleryArea`, phones `#galleryPicture`; in the slideshow the candidate has no Stop and the quizmaster has "✓ Goed" / "Volgende" with the answer of the picture on screen. Sets in `questions/galerij/` (`galerij.csv`, 8 pictures per set), drawn like questions (`used.json`), pictures and answers shuffled together. As many sets as players, turns as in Open Deur, +15 per picture. `RoundContext.Slide`: -1 until the candidate's Start, 0-7 slideshow (only the picture on screen can be marked; marking or passing shows the next), 8 = the following candidates name the open ones. Payload `slide`, `pictures` (neutral addresses; null between slideshow and review), `questionText` = theme only in the review step. Pictures ship as loose files in every package (`questions/galerij/`); attribution: `GET /api/gallery/credits`, page `/herkomst.html`
- **Collectief Geheugen (#32)**: internal questions only; same algorithm as Open Deur; 5 tiles; the n-th correct answer of a story is worth n × 10 (counted across candidates, `pointsPerAnswer` = value of the next one); every story ends with "Wat weet je van …?"; at the first Start the scoreboard keeps only that question and shows the story again in the review step; only the quizmaster's phone shows it. Stories in `questions/seed/collectiefgeheugen.csv` (a key term may not occur in its story)
- `RoundContext`: `CandidateId`, `QuizmasterId`, `QuestionIndex`, `AnswerTiles[]`, `FinalistIds`, `TurnCycleCount`
- `RoundService` singleton: all round mutation logic (`InitialiseRound369`, `InitialiseNamedRound`, `NextTurn`, `NextQuestion`, `EndQuestion`, `MarkTile`, `BuildRoundPayload`)
- **Round369 (Phase 14, per the printed rules)**: 15 questions; the quizmaster (right of the candidate) is fixed during a question and never answers it; ✗ moves the turn to the left neighbour (n−1 attempts); ✓ (`CorrectRound369`) marks the tile, the candidate keeps the turn and the new quizmaster is the candidate's right neighbour. After the last failed candidate the quizmaster takes his own attempt on a **separate question** (`RoundContext.QuizmasterAttempt`, payload `quizmasterAttempt`; candidate = quizmaster, quizmaster = his right neighbour; same question index/tile, new draw): ✓ marks the tile with the answer of that question and the quizmaster becomes candidate; ✗ leaves the tile empty and the next question starts with the player left of the quizmaster, quizmaster unchanged. Applies to every question. `TurnAdvanced` carries `quizmasterAttempt` as 4th argument; points on 3/6/9/12/15 are automatic (+10), seconds stay manual
- **OpenDeur / Puzzel / Ingelijst share one algorithm** (the quizmaster holds the answer card and never answers): as many questions as players; every player is quizmaster once; `CandidateOrder` = players who already started a question; every question starts with the lowest-scoring player who has not started yet (score at that moment, seat order breaks ties), quizmaster = seat directly before that player (`PlayerOrder[i-1]`); candidates follow seat order, quizmaster skipped; tiles persist for the whole question and reset only on a new question; "Volgende speler" passes to the next candidate; after the last one, or on marking the last tile (`marktile`) ends the question; after question N `RoundComplete` is set (payload `roundComplete`, players lose their roles)
- Finale rules: top-2 scores are finalists; a random non-finalist is quizmaster for the whole finale; every question starts with the lowest-scoring finalist (re-evaluated per question); tiles (5) persist within a question; the quizmaster's or scoreboard's "Volgende speler" (not Stop) hands the *remaining* answers to the other finalist; the question ends when all 5 answers are given or both finalists have had a turn; each correct answer (`marktile`) costs the **opponent 20 points** (server-side, idempotent per tile); points never go up in the Finale (`PUT score` with a higher value → 409, +20/Herstel disabled); the game ends when a finalist reaches 0

### Review step (Phase 15d, Internal mode only)
- A finished question is **closed** first (3-6-9: only when nobody answered it, i.e. all candidates failed or the quizmaster's own attempt failed; a ✓ moves on at once): `RoundContext.QuestionClosed`, the advance is kept in `Pending` (`RoundService.Finish` / `Continue`); `nextturn`, `nextquestion`, `correct` → 409 meanwhile; `marktile` still allowed (points for the last candidate)
- Payload `questionClosed`, `lastOfRound`, `closedAnswers` (all answers, only when closed). Continuing after the last question of a round starts the next round. At a natural game end the answers are sent before `GameEnded`
- Physical cards: no review step

### Scoring (`Services/ScoringService.cs`, Phase 15b)
- A marked answer scores on the server, for the candidate at that moment and **before** roles move: 3-6-9 +10 (only questions 3/6/9/12/15), Open Deur +20, Puzzel +30, Ingelijst +15; Finale 0 for the candidate, −20 for the opponent. Wrong answers never deduct
- One lock per session around check + mark + award + advance; idempotent per tile
- Payload `pointsPerAnswer` (round value): scoreboard shows it under the round header, the phones' ± buttons step with it

### Internal question bank (`Services/QuestionSource.cs`, Phase 11a)
- `QuestionMode`: `PhysicalCards` (default: numbered tiles, no questions) or `Internal` (questions from `questions/seed/*.csv`, copied next to the exe as `questions/`; path via `GameSettings:QuestionsPath`)
- `CsvQuestionSource` (singleton, `IQuestionSource`): loads the CSVs once; random draw with a server-wide used-set per round, **persisted in `<data dir>/used.json`** (`DataDirectory.Resolve`: `GameSettings:DataPath`, else `%ProgramData%\SlimsteMensTimer` on Windows / `~/Library/Application Support/SlimsteMensTimer` on macOS (.NET's LocalApplicationData, verified) / `~/.local/share/SlimsteMensTimer` on Linux; unwritable → memory only); questions are identified by `Question.Key` (hash of round + text + answers + concepts); the used-set resets only when a round's pool is exhausted, then never with a question already asked in the same game (`Session.AskedKeys`); at every draw the answers are shuffled and never alphabetical (#36; stored order and key unchanged), Puzzel concepts too. A new question is drawn at every question start (3-6-9 per index, Finale per question, question rounds per question)
- The public round payload carries `questionMode`, `questionText`, `concepts`, `conceptGroups` (-1 until the keyword is marked), `revealedAnswers` — **never unmarked answers of an open question** (see Review step); marking a tile (`TileMarked(tileIndex, round, revealedAnswer)`) makes its answer public (first ` / ` alternative). The quizmaster fetches the real answers via `GET rounds/answers`. `QuestionAdvanced(questionIndex, questionText)` in 3-6-9/Finale
- Quizmaster phone (Internal): real answers as tiles (tap = `marktile`), 3-6-9 shows the answer; scoreboard shows question text + numbered tiles that fill with the answer when marked

### Topic balancing (Phase 13)
- Built-in topics: `questions/seed/<round>.topics.csv` (copied next to the exe, read by `CsvQuestionSource.LoadSeedTopics`; `questionText,topics`, Puzzel `questionText,group,topics`); user topics from the extra column / sidecar; `<data dir>/topics.json` overrides for built-in questions. 16 topics (`QuestionValidator.Topics`)
- `Session.Topics` (`TopicTally`: counts per round, reset by `StartRound` in `RoundService`, and per game). `Draw(round, asked, tally)` keeps the free questions with the lowest sum of round counts over their topics (ties: game counts); questions without topics are neutral (tie with the best); soft preference, never blocks. `GameSettings:TopicBalance` (default true) switches it off

### Real-time (SignalR hub at `/gamehub`)
- Browser clients join a session group via `JoinSessionGroup(sessionId)`
- Server broadcasts: `PlayerJoined`, `ScoreUpdated`, `PlayerWentStale`, `PlayerReturned`, `GameStarted`, `GameEnded`, `TimerStarted(playerId)`, `TimerStopped(playerId)`, `AnswerSound(soundType)`, `RoundChanged(ctx)`, `TileMarked(tileIndex, round)`, `QuestionAdvanced(questionIndex)`, `TurnAdvanced(candidateId, quizmasterId, questionIndex)`
- Winner screen (#35, scoreboard only logic): natural end = Finale with a finalist at 0; the ranking lists points from before the Finale (payload `finalistStartScores`); answers on screen → button "Toon de winnaar", else after 3 s; then `AnnounceWinner` → phones get `WinnerAnnounced(name)`
- No CORS: `OriginCheck` (middleware) refuses state-changing requests and `/gamehub` from another `Origin` (no `Origin` = allowed)
- `js/connection.js` (`keepConnected`): all three pages retry every 5 s after the built-in reconnect gives up, rejoin the group and reload the session after (re)connect and on `visibilitychange`
- A user question file with skipped rows is copied to `<file>.<time>.bak` before it is rewritten; `GET bank/{round}` returns `skipped`, shown on the admin page
- Client-invokable hub methods: `AnnounceWinner(sessionId, winnerName)`, `BroadcastTimerStarted(sessionId, playerId)`, `BroadcastTimerStopped(sessionId, playerId)`, `BroadcastAnswerSound(sessionId, soundType)`

### Session lifecycle
`Lobby → Active → Ended`
- Lobby: QR code shown, players join, drag-and-drop ordering, "Start Spel" button
- Active: scoreboard live, score pushes accepted
- Ended: manual or 2-hour idle timeout, state purged

## Browser player client (`wwwroot/js/player.js`)
- Identity stored in `sessionStorage` (per tab) — see `claude/memories/feedback_technical_lessons.md`
- `deriveRole(ctx)` → `candidate | quizmaster | other | finalist-active | finalist-inactive`; `setRole(role, round)` enables/disables controls and hides the ones that do not apply
- Candidate: clock buttons only, never a button that moves the game on (developer 2027-01-01): Start → Stop (`turnPhase`), then Hervatten (not in the Finale); 700 ms tap lock after a button change
- ± buttons always enabled for every player (play-test decision); they step with the round's `pointsPerAnswer` (Finale: − only)
