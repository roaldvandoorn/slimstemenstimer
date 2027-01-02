# De Slimste Mens Timer — Suggested Improvements

_Updated: 2026-12-26_

## Background

The MVP is complete: Android app (Delphi/FMX) + ASP.NET Core 8 multiplayer server, QR-code join flow, barcode scanner for card lookup, SignalR real-time sync, DUnitX test suite, Marp/PPTX presentation, Google Play internal test track.

---

## Section A — Feature Improvements (original list)

### ~~1. 🎯 Puzzle-card database & lookup~~ — **DESCOPED** (developer, 2027-01-01)
Add a local SQLite database of "De Slimste Mens" puzzle cards (categories, questions, answers). The barcode scanner already identifies cards; this would display the card's content directly in the app so the host doesn't need the physical booklet.

**Effort:** Medium | **Value:** High

---

### ~~2. 📊 Game statistics & history~~ — **DESCOPED** (developer, 2027-01-01)
Record completed games locally (scores per round, fastest answers, winner). Show a stats screen with personal bests, win streaks, and per-player history. Useful for recurring game nights.

**Effort:** Medium | **Value:** High

---

### ✅ ~~3. 🔔 Sound effects & audio feedback~~ — **IMPLEMENTED**
~~Play distinct sounds for: timer start, timer end (buzzer), correct answer, wrong answer, and game over. Delphi FMX supports `TMediaPlayer`; sounds can be bundled as assets. Makes the game feel much more like the TV show.~~

Implemented in Phase 8 (scoreboard/web only). 5 sounds: game-start (on scoreboard load), clock-tick loop (while any web player timer is active via TimerStarted/TimerStopped SignalR events), score-zero (when score hits 0), correct/wrong (host answer buttons on scoreboard + player buttons on each player page via AnswerSound SignalR event — Phase 8b). Floating mute FAB button bottom-right. Android app unchanged.

**Effort:** Low–Medium | **Value:** High

---

### ~~4. 🌐 LAN server discovery (mDNS / UDP broadcast)~~ — **DESCOPED** (developer, 2027-01-01)
Instead of typing or scanning a QR code for the server IP, clients auto-discover the server on the local network via UDP broadcast or mDNS. Removes the setup friction entirely for new players.

**Effort:** Medium | **Value:** Medium

---

### ✅ ~~5. 🎨 Theme / dark-mode support~~ — **IMPLEMENTED**
~~Add a proper "De Slimste Mens" branded visual theme (dark background, golden accents matching the TV show aesthetic) plus a light mode toggle. FMX styles make this feasible without rewriting layout.~~

Implemented in Phase 7 (web app only). Switchable `classic` (red/orange) vs `quiz-show` (gold/navy) theme via `data-theme` on `<html>`, persisted in `localStorage`. Canva-exported artwork: hero background, logo, favicon. Floating 🎨 toggle button on all web pages. Default theme: `quiz-show`.

**Effort:** Low–Medium | **Value:** Medium

---

### 6. 👥 Spectator mode
Allow a browser or second device to join as a spectator — sees the timer and scores in real time but has no buzzer. Useful for showing the game state on a TV/tablet visible to all players without giving extra buzzer access.

**Effort:** Medium | **Value:** Medium

---

### ~~7. ⏱️ Configurable timer presets~~ — **DESCOPED** (developer, 2027-01-01)
Let the host configure standard time presets per puzzle type (e.g. 60 s for "Puzzel", 30 s for "Drie", 20 s for "Foto") and save them as named profiles. Currently the timer duration may be fixed or manually set each round.

**Effort:** Low | **Value:** Medium

---

### ✅ ~~8. 🔄 Rejoin / reconnect handling~~ — **IMPLEMENTED**
~~If a player's phone drops off Wi-Fi mid-game, give them a "Rejoin" button that re-authenticates them to the existing game session (preserving their score and seat). Currently a disconnect likely means starting over.~~

Implemented in Phase 9 (player.js only, no server changes). Two mechanisms:
1. **SignalR silent drop**: `onreconnected` handler re-invokes `JoinSessionGroup` after transport reconnect, so events keep arriving after a brief network blip or screen lock.
2. **Page refresh / closed browser / screen lock (OS kills page)**: `localStorage` (key `player-{sessionId}`) stores `playerId` + `playerName` on join. On page load, `tryResume()` POSTs a heartbeat to verify the player still exists, then calls `GET /api/sessions/{id}` to restore score and session state in one call — no join form, no duplicate player record. Entry is cleared when the game ends.

**Effort:** Medium–High | **Value:** Medium

---

### 9. 📱 Tablet / large-screen layout
Optimise the UI for tablets or a dedicated "host view" with a larger timer display, all player scores visible simultaneously, and quick-access controls — ideal when the host runs the app on a tablet propped on the table.

**Effort:** Low–Medium | **Value:** Low–Medium

---

### ~~10. ☁️ Cloud game sharing (export/import)~~ — **DESCOPED** (developer, 2027-01-01)
After a game, export the result summary (scores, timeline, winner) as a shareable link or JSON file that can be imported to compare with friends or posted to a group chat. Could also support backing up game history to the cloud.

**Effort:** Medium–High | **Value:** Low–Medium

---

## Section B — Distribution, DevOps & Ease-of-Use Improvements

### 11. ✅ ~~📦 Windows installer for the server (Inno Setup)~~ — **IMPLEMENTED**
~~Package the ASP.NET Core server as a Windows installer (`SlimsteMensTimerServer-Setup.exe`) using Inno Setup. The installer registers it as a Windows Service (auto-start on boot), opens firewall port 5000, and adds an uninstaller. A non-developer can set up the host PC in two clicks.~~

Implemented in Phase 3. Installer registers `SlimsteMensTimerSvc`, opens port 5000, creates Start Menu shortcuts (Open Lobby, Start Server, Stop Server, Uninstall). Attached to every GitHub Release.

**Effort:** Low–Medium | **Value:** Very High

---

### 12. ✅ ~~🚀 GitHub Actions CI — build & test on every push~~ — **IMPLEMENTED**
~~Add a `.github/workflows/ci.yml` pipeline that builds the ASP.NET Core server, runs the server-side tests, and reports pass/fail on every push and pull request.~~

Implemented in Phase 3. `.github/workflows/ci.yml` runs restore/build/test on every push to `main` and every PR.

**Effort:** Low | **Value:** High

---

### 13. ✅ ~~🏷️ GitHub Releases with automated artefact upload~~ — **IMPLEMENTED**
~~Extend the CI pipeline: when a Git tag like `v1.2.0` is pushed, automatically build the server in Release mode, zip the output, and attach it to a GitHub Release.~~

Implemented in Phase 3. Tag push triggers release job: publishes self-contained win-x64 exe, creates zip and Setup.exe, both attached to GitHub Release.

**Effort:** Low–Medium | **Value:** Very High

---

### ~~14. 🤖 GitHub Actions CD — auto-deploy server to a VPS / home server~~ — **DESCOPED**
~~Add a deploy step that SSH's into a designated host (e.g. a Raspberry Pi or cheap VPS) and restarts the server service when a release tag is pushed.~~

Not relevant for the target audience (board game users, not developers). The Windows installer already covers the primary self-hosting use case.

**Effort:** Medium | **Value:** n/a (developer tooling, not end-user value)

---

### ✅ ~~15. 📲 GitHub Actions — automated Google Play deployment~~ — **IMPLEMENTED**
~~Use the `r0adkll/upload-google-play` GitHub Action to push a signed `.aab` to the Google Play internal test track automatically when a release tag is created.~~

Implemented in Phase 5. `.github/workflows/deploy-android.yml` — `workflow_dispatch` trigger with tag input. Developer builds and signs the AAB locally in Delphi, attaches it to the GitHub Release via `gh release upload`, then triggers the workflow to upload to the Play Store internal track. Requires `PLAY_STORE_JSON_KEY` secret. Full setup instructions in `RELEASING.md`.

**Retired 2026-11-30 (Phase 10b):** Android app discontinued; workflow moved to `archive/android-app/workflows/`, `/api/appqr` removed, Android parts removed from `RELEASING.md`.

**Effort:** Medium | **Value:** Very High

---

### ~~16. 🐳 Docker image for the server~~ — **DESCOPED**
~~Publish a `Dockerfile` and optionally push to GitHub Container Registry (`ghcr.io`).~~

Not relevant for the target audience. The product is a board game companion app; Docker adds no value for non-technical users. The Windows installer already covers the self-hosting use case.

**Effort:** Low–Medium | **Value:** n/a (developer tooling, not end-user value)

---

### ✅ ~~17. 📋 One-page setup guide (PDF / README)~~ — **IMPLEMENTED**
~~Write a non-technical `SETUP.md` / `SETUP.pdf` explaining: (1) download & run the server installer, (2) install the Android app from Play Store, (3) scan the QR code to join. Include screenshots. This is the document you hand to a friend hosting a game night.~~

Implemented in Phase 4. `SETUP.md` in Dutch covers server install, app install, joining a session, in-game controls, and troubleshooting.

**Effort:** Low | **Value:** High

---

### ✅ ~~18. 🔢 In-app version display & update notification~~ — **IMPLEMENTED**
~~Show the current app version in the About/Settings screen and query the GitHub Releases API to notify the user if a newer version is available. The server can also warn if the connected client app version is mismatched.~~

Implemented in Phase 4 (server side). Running server version shown in lobby/scoreboard footers. `status.html` queries the GitHub Releases API and shows an update banner when a newer server release is available.

**Effort:** Low–Medium | **Value:** Medium

---

### ✅ ~~19. ⚙️ Server config via `appsettings.json` with documentation~~ — **IMPLEMENTED**
~~Replace any hardcoded settings (port, max players, game timeout) with clearly documented entries in `appsettings.json`. Bonus: a small admin web page on the server lets a non-developer change the port or player limit without editing JSON manually.~~

Implemented in Phase 4. `MaxPlayersPerSession` added and enforced. All settings documented in `appsettings.example.json`.

**Effort:** Low–Medium | **Value:** Medium

---

### ~~21. 🤖 Self-hosted runner — automated Android AAB build in CI~~ — **DESCOPED**
~~Register the developer's Windows machine as a GitHub Actions self-hosted runner. Because Delphi 13.1 is already installed on that machine, MSBuild can build the Android AAB automatically when a tag is pushed — no manual build step required. The existing `deploy-android.yml` upload workflow (item #15) would be extended with a build job that runs on the self-hosted runner.~~

Android app is abandoned in favor of pure web integrations. No longer needed.

**Effort:** — | **Value:** n/a (app discontinued)

---

### ✅ ~~22. 🌐 Browser-based player client~~ — **IMPLEMENTED**
~~When a player opens the join URL in a browser instead of the Android app, redirect to a new `player.html` page. The player enters their name, joins the session, and gets a mobile-friendly scoring UI that mirrors the Android app: countdown timer (Start/Stop), +20 / −20 buttons, score synced to the server in real time via the existing REST API. Heartbeat keeps the player alive in the session. Useful for players who cannot or prefer not to install the Android app.~~

Implemented in Phase 6. `player.html` + `player.js`: join/waiting/game views, 1 pt/s countdown timer, +20/−20/reset, live other-players sidebar via SignalR. `/join/{id}` redirects to player.html. No server API changes needed.

**Effort:** Medium | **Value:** High

---

### ✅ ~~20. 🩺 Server health-check endpoint & status page~~ — **IMPLEMENTED**
~~Add a `/health` endpoint (ASP.NET Core `AddHealthChecks`) and a simple HTML status page at `/status` showing uptime, connected players, and current game state. Makes it easy for the host to verify the server is running before game night — no command line needed.~~

Implemented in Phase 4. `/health` returns 200 Healthy; `/api/status` returns JSON; `status.html` auto-refreshes every 5 s with online badge, uptime, session count, and player count.

**Effort:** Low | **Value:** Medium

---

## Section C — Play-test feedback (game night 2026-12-26)

Raised by the developer during a real game. Not yet analysed; effort/value are first estimates.

### ✅ ~~23. 👀 Answers disappear too fast~~ — **IMPLEMENTED**
> "De antwoorden verdwijnen te snel."

Answers/answer tiles are no longer visible long enough for players to read them. To analyse: which round(s) and which screen (scoreboard, quizmaster's phone, or both), and what triggers the clear (next question, next turn, `RoundChanged`). Possible direction: keep answers visible until the host/quizmaster advances, or add a short delay.

**Decision (developer, 2026-12-26):** a review step after every question (also 3-6-9): the scoreboard shows the remaining answers until "Volgende vraag" (scoreboard and quizmaster's phone). A forgotten answer can still be marked then. Planned: Phase 15d.

**Play test (developer, 2026-12-27):** in 3-6-9 the step is too much after a correct answer; it now only appears when nobody answered.

**Effort:** Low–Medium (estimate) | **Value:** High

---

### ✅ ~~24. ⏯️ Start/pause and "Klaar" unclear in the UI~~ — **IMPLEMENTED**
> "Start/pauze en meteen klaar in beeld is onduidelijk in de UI."

The candidate's Start/Stop (pause) and Klaar (end turn) controls are confusing when both are visible at the same time. To analyse: labels, button state (running vs paused), placement and colour; whether Klaar should only appear once the timer has been started/paused.

**Decision (developer, 2026-12-26):** one button Start → Stop → Klaar, with a smaller Hervatten under it (not in the Finale). No Klaar/Pas visible at the start of a turn. The candidate stays active until Klaar; points marked between Stop and Klaar are theirs. Planned: Phase 15e.

**Effort:** Low–Medium (estimate) | **Value:** High

---

### ✅ ~~25. Auto-score on quizmaster's correct/wrong marking~~ — **IMPLEMENTED**
> "Automatisch score verwerken bij goed/fout antwoord gemarkeerd door quizmaster."

When the quizmaster marks an answer correct (or wrong), the score is updated automatically instead of via +20/−20.

**Decisions (developer, 2026-12-26)** — a mix of TV and own scoring, *not* the card badges:

| Round | Points per correct answer | Who |
|---|---|---|
| 3-6-9 | +10, **only** on questions 3, 6, 9, 12, 15 | Candidate |
| Open Deur | +20 per answer | Candidate |
| Puzzel | +30 per connection (trefwoord) found | Candidate |
| Ingelijst | +15 per answer | Candidate |
| Finale | −20 for the **opponent** per answer; candidate's own score only runs down with time | Opponent |

- Points always go to the candidate whose turn it is.
- A wrong answer never deducts points.
- Remaining answers stay open: the next candidate (and the ones after, as the round mechanics allow) scores the points for the answers they add.
- While a round is active, show its scoring value (e.g. "+20 per goed antwoord") on the **scoreboard only** — not on the players' phones, to keep those screens uncluttered.
- **Correcting:** on the host machine only: tap a player's score tile on the scoreboard, enter the new score, OK.
- The ± buttons on the phones stay, with the value of the round (3-6-9 ±10, Open Deur ±20, Puzzel ±30, Ingelijst ±15, Finale −20 only).

Planned: Phase 15a–15c.

**Effort:** Medium (estimate) | **Value:** High

---

### ✅ ~~26. Short manual per screen~~ — **IMPLEMENTED**
Requested by the developer (2026-12-26). A short manual (Dutch) for each of three screens:

1. **Lobby**
2. **Host screen** (scoreboard)
3. **Player phone** (candidate / quizmaster)

Each manual explains what the screen is, how to use it, and when a candidate or quizmaster should tap which button.

- Openable from the page itself, in an overlay or a new tab, so the game is not interrupted (on the phone the clock, connection and player identity must survive).
- All three also available as **one** Markdown or HTML file in the repository, readable online in one go. Preferably one source for both, so they cannot drift apart.
- Write after Phase 15, because that changes the buttons.

**Effort:** Low–Medium (estimate) | **Value:** High

---

## Section D — Design review (2026-12-27, screenshots of a test game)

Done the same day, to be tested together with Phase 15:

| # | Improvement |
|---|-------------|
| 27 ✅ | Scoreboard fits one screen (compact header, players in one row) |
| 28 ✅ | Who is up: "Kandidaat" / "Quizmaster" label, full border, bigger names |
| 29 ✅ | Phone layout: role bar on top, actions at the bottom, quizmaster answers under the question, no theme button during the game |
| 30 ✅ | Puzzel: three columns on phones; "Puzzel N" shown as "Zoek de drie verbanden" |
| 31 ✅ | Calmer background and solid panels during the game; logo without hard rectangle |

Not reviewed: question admin, status page, Finale, landscape/tablet, `classic` theme. Noted, not changed: the scoreboard does not show the players in seat order.

---

## Section E — New round types (brainstorm 2026-12-27)

### ✅ ~~32. 📰 New round: Collectief Geheugen~~ — **IMPLEMENTED** — *built 2026-12-27 (Phase 15h–15j); 60 stories written and reviewed (15k)*
TV round, left out of the board game. Played **just before the Finale**.

In the TV show the candidates see an archive or news fragment and name 5 key terms related to the event. Here as a **read-aloud story**: the quizmaster reads a short text (4–6 sentences) about a major historical event without naming the key terms; the candidate names the **5 key terms**. No video/audio (archive footage is copyrighted — likely why the board game dropped it).

First assessment: reuses the answer-tile mechanics of Open Deur/Puzzel/Ingelijst (5 tiles, quizmaster marks, remaining answers for the next candidates). New work: a question type in the bank (CSV, import, admin form, validator, topics), the round in `RoundService` and the UIs, and writing the questions (fits the "major historical events, nothing time-bound" rule). The round/turn logic of the existing rounds stays untouched.

**Decisions (developer, 2026-12-27):**
- The story is shown to **everyone** on the scoreboard while it is read. To save space (if needed) the story may be hidden as soon as the first candidate presses Start, so only the answer tiles remain. The quizmaster's phone keeps showing the story.
- **One story per candidate**, like Open Deur: every candidate is the first to answer on exactly one story (number of stories = number of players).
- **Remaining key terms**: if the previous candidate(s) did not find all 5, the next candidates may add the remaining ones.
- **Candidate order**: same algorithm as Open Deur.
- **Clock**: runs the same way as in Open Deur (the candidate's clock runs while answering; Start/Stop/Klaar as there).
- **Scoring**: rising per correct answer — 1st correct answer +10, 2nd +20, 3rd +30, 4th +40, 5th +50. The value depends on *how many* correct answers have been given, not on *which* key term is found. Points go to the candidate whose turn it is (as in #25); a wrong answer deducts nothing. Add this round to the #25 scoring table and the scoreboard's scoring-value display when built.
- **The count continues per story** across candidates: if candidate A finds 3 key terms (+10, +20, +30) and candidate B adds the last 2, B gets +40 and +50.
- **Closing question** (developer, 2026-12-27, after the trial batch): every story ends with "Wat weet je van …?" naming the subject; the 5 key terms are new terms. It stays on the scoreboard when the story is hidden.
- **Switchable** via the round selection in the lobby (#34); on by default.
- **First question set: 60 stories**, written per `questions/README.md` (original, fact-checked, major historical events, nothing time-bound, topics tagged, alternative answers with ` / `).

All game-flow and scoring questions answered (2026-12-27). Next: technical plan in Claude Code.

**Effort:** Low–Medium (estimate) | **Value:** High

---

### ✅ ~~34. Round selection in the lobby~~ — **IMPLEMENTED** — built 2026-12-27 (Phase 15f–15g)
Requested by the developer (2026-12-27), also to make testing easier.

- A list of checkboxes in the lobby with the rounds that take part in the game.
- **All rounds on by default**; an unchecked round is skipped.
- **The Finale cannot be switched off.**
- Only available in the lobby, before the game starts; it cannot be changed during the game.

To consider when planning: the order of the remaining rounds stays the fixed game order; the lobby's question-pool hint should only count the selected rounds.

**Effort:** Low–Medium (estimate) | **Value:** High

---

### ✅ ~~33. 🖼️ New round: De Galerij~~ — **IMPLEMENTED** — built 2027-01-01
TV round that replaced Ingelijst: 8 pictures with a common theme; name who/what is shown. Technically feasible (8 tiles like Ingelijst, pictures on the scoreboard), but the content is the problem: picture rights for a question bank shipped with the installer (only free-licensed images, e.g. Wikimedia Commons with attribution, or the user's own sets), sets must be collected and checked by hand, ~50 MB extra installer size. Likely why the board game kept Ingelijst. Developer decision 2026-12-27: noted as an idea only.

**Effort:** Medium + content work | **Value:** Medium

---

### ✅ ~~35. Winner screen at the end of a game~~ — **IMPLEMENTED**
Now the game ends with only "Het spel is afgelopen". Show "De slimste mens is …" and the final ranking (no fanfare).

Open point (developer): the remaining answers of the last Finale question must stay readable first. Proposal: answers stay, host taps **Toon de winnaar**; without answers to show (physical cards) the winner screen follows at once; no winner screen after "Beëindig spel". Approved and built 2026-12-27; phones show the winner once the scoreboard does.

**Effort:** Low (estimate) | **Value:** High

### ✅ ~~36. 🔀 Answers not in alphabetical order (developer, 2027-01-01)~~ — **IMPLEMENTED** *(not yet play-tested)*

Wherever a question has several answers (Open Deur, Ingelijst, De Galerij, Collectief Geheugen), the answers must not be listed alphabetically.

Decided (developer, 2027-01-01): Finale (5 answers) and Puzzel (3 keywords) too; shuffling all answers is fine.

Notes: Ingelijst is stored alphabetically on purpose (`questions/FORMAT.md`, validator, "Sorteer alfabetisch" on the admin page), so either shuffle when a question is drawn or change the stored format.

### 37. 🎚️ Re-assess the difficulty of all questions (developer, 2027-01-01)

**IMPLEMENTED** 2027-01-02 (v0.10.0), not yet tested with a group.

Review the difficulty of **every** question once more (all rounds). Examples from play:

- Too hard: the DNA question (reported as 3-6-9; the only DNA question found in the seed files is Open Deur, "Welke vier bouwstenen (basen) komen voor in DNA?").
- Far too easy: Puzzel 14 (Zee / Berg / Bos).
- Too hard: Puzzel 29, keyword "Storm" with the concept "Shakespeare" (players did not think of the Dutch titles of the plays).

### 38. 🌍 Idea: English version (developer, 2027-01-01) — *idea only, not worked out*

- Language choice in the lobby before the game starts (small flag, bottom right); the whole application is then shown in English.
- Phones follow the server's language (pushed through the existing synchronisation?).
- The questions must be translated too, including Dutch-language answers — or a separate English question set is supplied.

### ✅ ~~39. ⏭️ Skip a question~~ — **IMPLEMENTED** *(not yet play-tested)* — decided: scoreboard only, all rounds, the skipped question is disabled (developer, 2027-01-01)

- When it is clear at once that a question is too hard or too easy, the quizmaster can have a new one drawn.
- Only from the scoreboard or the quizmaster's phone, and only before the first candidate has pressed "Start".
- The skipped question is probably taken out of circulation straight away (disabled).
- Open: should this be available in every round?

---

## Priority matrix (all items)

| # | Improvement | Category | Effort | Value |
|---|-------------|----------|--------|-------|
| ~~11~~ | ~~Windows installer for server~~ ✅ | Distribution | Low–Med | Very High |
| ~~13~~ | ~~GitHub Releases + artefact upload~~ ✅ | DevOps | Low–Med | Very High |
| ~~15~~ | ~~Auto-deploy to Google Play~~ ✅ | DevOps | Medium | Very High |
| ~~17~~ | ~~One-page setup guide~~ ✅ | Documentation | Low | High |
| ~~12~~ | ~~GitHub Actions CI~~ ✅ | DevOps | Low | High |
| ~~16~~ | ~~Docker image for server~~ ❌ descoped | Distribution | — | — |
| ~~14~~ | ~~CD — auto-deploy to VPS/home server~~ ❌ descoped | DevOps | — | — |
| ~~20~~ | ~~Health-check endpoint & status page~~ ✅ | Ease of use | Low | Medium |
| ~~18~~ | ~~In-app version display & update check~~ ✅ | Ease of use | Low–Med | Medium |
| ~~19~~ | ~~Server config via appsettings~~ ✅ | Ease of use | Low–Med | Medium |
| ~~21~~ | ~~Self-hosted runner — automated Android build~~ ❌ descoped | DevOps | — | — |
| ~~22~~ | ~~Browser-based player client~~ ✅ | Feature | Medium | High |
| ~~3~~  | ~~Sound effects & audio feedback~~ ✅ | Feature | Low–Med | High |
| ~~7~~ | ~~Configurable timer presets~~ ❌ descoped | Feature | Low | Medium |
| ~~1~~ | ~~Puzzle-card database & lookup~~ ❌ descoped | Feature | Medium | High |
| ~~2~~ | ~~Game statistics & history~~ ❌ descoped | Feature | Medium | High |
| ~~5~~  | ~~Theme / dark-mode support~~ ✅ | Feature | Low–Med | Medium |
| ~~4~~ | ~~LAN server discovery~~ ❌ descoped | Feature | Medium | Medium |
| 6  | Spectator mode | Feature | Medium | Medium |
| 9  | Tablet / large-screen layout | Feature | Low–Med | Low–Med |
| ~~8~~  | ~~Rejoin / reconnect handling~~ ✅ | Feature | Med–High | Medium |
| ~~10~~ | ~~Cloud game sharing~~ ❌ descoped | Feature | Med–High | Low–Med |
| ~~23~~ | ~~Answers disappear too fast~~ ✅ | Play-test | Low–Med (est.) | High |
| ~~24~~ | ~~Start/pause and Klaar unclear in UI~~ ✅ | Play-test | Low–Med (est.) | High |
| ~~25~~ | ~~Auto-score on quizmaster correct/wrong~~ ✅ | Play-test | Medium (est.) | High |
| ~~26~~ | ~~Short manual per screen (lobby, host, player)~~ ✅ | Documentation | Low–Med (est.) | High |
| ~~32~~ | ~~New round: Collectief Geheugen (read-aloud)~~ ✅ | Feature | Low–Med (est.) | High |
| ~~33~~ | ~~New round: De Galerij~~ ✅ | Feature | Medium + content | Medium |
| ~~34~~ | ~~Round selection in the lobby~~ ✅ | Feature | Low–Med (est.) | High |
| ~~35~~ | ~~Winner screen at the end of a game~~ ✅ | Feature | Low (est.) | High |

---

## Suggested implementation order

The recommended sequence builds each step on the previous one, avoids rework, and delivers value to non-developers as early as possible.

### Phase 1 — CI/CD foundation ✅ COMPLETE

| Step | Item | Rationale |
|------|------|-----------|
| 1 ✅ | **#12 GitHub Actions CI** | Foundation for everything else; validate the build is reproducible before automating releases. |
| 2 ✅ | **#13 GitHub Releases + artefact upload** | Depends on CI. Once the pipeline exists, adding a release job on tag push is a small delta. |
| 3 | **#15 Automated Google Play deployment** | Depends on #13 (shared tag-based trigger). Closes the Android distribution loop. Manual build + automated upload approach; see #21 for full build automation. |

### Phase 2 — Server distribution ✅ COMPLETE (core items)

| Step | Item | Rationale |
|------|------|-----------|
| 4 ✅ | **#11 Windows installer (Inno Setup)** | Makes the GitHub Release artefact from #13 truly one-click for Windows hosts. |
| ~~5~~ | ~~**#16 Docker image**~~ | Descoped — developer tooling, no value for board game users. |
| ~~6~~ | ~~**#14 CD — auto-deploy to VPS**~~ | Descoped — developer tooling, no value for board game users. |

### Phase 3 — Discoverability & polish ✅ COMPLETE

| Step | Item | Rationale |
|------|------|-----------|
| 7 ✅ | **#20 Health-check & status page** | Low effort; makes the running server self-explanatory before writing docs. |
| 8 ✅ | **#19 Server config / appsettings** | Clean up any hardcoded values before documenting them. |
| 9 ✅ | **#17 One-page setup guide** | Write this *after* the installer and Docker image exist so the guide reflects the real UX. |
| 10 ✅ | **#18 In-app version & update check** | Ties together the GitHub Releases API from #13 with a user-visible notification. |

### Phase 4 — Feature improvements (game-night quality)

| Step | Item | Rationale |
|------|------|-----------|
| ~~11~~ | ~~**#7 Configurable timer presets**~~ | Descoped (developer, 2027-01-01). |
| ~~12~~ | ~~**#3 Sound effects**~~ ✅ | High perceived value, low effort once assets are sourced. |
| ~~13~~ | ~~**#5 Theme / dark-mode**~~ ✅ | Visual polish; good to do before wider distribution. |
| ~~14~~ | ~~**#2 Game statistics & history**~~ | Descoped (developer, 2027-01-01). |
| ~~15~~ | ~~**#1 Puzzle-card database**~~ | Descoped (developer, 2027-01-01). |
| ~~16~~ | ~~**#4 LAN server discovery**~~ | Descoped (developer, 2027-01-01). |
| 17 | **#6 Spectator mode** | Needs server changes; plan alongside a server release. |
| 18 | **#9 Tablet layout** | UI-only change; good filler item between larger efforts. |
| 19 | **#8 Rejoin / reconnect** | Complex; tackle after the codebase has stabilised. |
| ~~20~~ | ~~**#10 Cloud game sharing**~~ | Descoped (developer, 2027-01-01). |
