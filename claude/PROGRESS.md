# De Slimste Mens Timer — Progress Log

## Status: v0.7.0 (3-6-9 rules fix + question bank extension) released 2026-12-25

---

## Play-test 2026-12-26 (developer, game night)

- Full game played with 5 players on v0.7.0.
- Game mechanics and the flow to the next questions and rounds are correct; no further changes needed to the round/turn logic.
- Feedback recorded as backlog items #23–#25 in `claude/improvements.md` (Section C); #25 scoring rules decided.
- #23–#25 analysed (`claude/ANALYSIS_playtest_23-25.md`); decisions taken, Phase 15 in `PLAN.md` approved, not started.
- #26 (short manual per screen) added to the backlog.
- Phase 15a done: `POST players/{pid}/score/adjust` (locked, clamped, no increase in the Finale), `player.js` sends deltas for clock and ±20, Finale penalty uses the same path. 128 tests green, REST smoke test OK, Postman extended. Phone UI not yet checked in a browser.
- Phase 15b done: `ScoringService` awards points on `marktile`/`correct` (lock per session, idempotent, `questionIndex` → 409 when stale), Finale penalty moved there, `pointsPerAnswer` in the payload, scoreboard shows it, ± buttons follow it. 140 tests green, Postman collection 98 checks OK (fixed one expectation left over from before Phase 14). Not yet checked in a browser.
- Phase 15c done: `PUT players/{pid}/score/correct` (host only) + dialog on the scoreboard's score tiles. 143 tests green, REST smoke test OK (dialog not yet checked in a browser). Developer tests Phase 15 in one go at the end.
- Phase 15d + 15e done: review step (`rounds/continue`, only with built-in questions), candidate button Start → Stop → Volgende speler with Hervatten, scoreboard/phone "Volgende vraag / Volgende ronde". 149 tests green (two question-bank tests got a continue step), Postman 98+ checks OK, phone button flow simulated with a fake DOM. **Not checked in a real browser** (scoreboard rendering not exercised at all). README, SETUP, CLAUDE.md updated. Not committed.

## Design review changes (2026-12-27)

- #27–#31 (`improvements.md` Section D) implemented: `style.css` "Stage layout" block, `scoreboard.html` header, `player.html` order. Checked with headless Edge screenshots (1920×1080, 1366×768, 390×844, 360×640); no script errors.

---

## Phase 10b — Codex review fixes & Android cleanup (2026-11-30)

- `wwwroot/js/player.js`: Ingelijst candidate no longer gets the Klaar button (Start/Stop kept — see PLAN.md deviation note).
- `Controllers/RoundController.cs`: `nextturn` returns `409 Conflict` during Ingelijst. Scoreboard only uses `nextquizmaster` in Ingelijst, so no caller breaks.
- `Controllers/SessionsController.cs`: `SetPlayerOrder` now requires `Count == players` **and** set equality (the count check is kept because `SetEquals` alone would accept `[p1,p1,p2,p3]` for 3 players). Also null-guards `request.Order`.
- `Controllers/QrController.cs`: removed `/api/appqr` and the Google Play URL constant. `wwwroot/lobby.html`: removed the app-download block. (CSS classes `.app-download`, `.app-qr` are now unused.)
- Moved to `archive/android-app/`: Delphi project files, `AndroidManifest.template.xml`, `res/`, `src/`, `tests/`, `SlimsteMensTimer.Artwork/`, `.github/workflows/deploy-android.yml`. Added an archive README.
- Not moved (git-ignored build output, safe to delete manually): `bin/`, `__history/`, `__recovery/`.
- Docs rewritten for web-only: `README.md`, `SETUP.md`, `RELEASING.md`, `CLAUDE.md`. README now states the actual `sessionStorage` resume behaviour.

**Not verified:** no local build/run was possible from this session — developer to run `dotnet build` + a smoke test before tagging.

### Verification session (2026-11-30, Claude Code)

- Step 1a: `git status`/`git diff --stat` match expectations (moves to `archive/android-app/` + the 5 server files + docs). ✅
- Step 1b: `dotnet build` of the solution: succeeded, 0 warnings, 0 errors. ✅
- Step 1c: REST checks on a dev build (port 5055): duplicate-ID playerorder → 400, valid order → 200, nextturn during Ingelijst → 409, nextquizmaster → 200, `/api/appqr` → 404, lobby.html no longer references appqr. ✅
- Step 1d: 3-tab browser smoke test: items 1, 2, 3, 6 OK (developer). Items 4 (Ingelijst) and 5 (OpenDeur/Puzzel) deferred to the round-logic discussion (Step 4).
- Step 4 (analysis only, no code changed): per-round candidate/quizmaster flow reviewed from `RoundService.cs` + `player.js`; findings discussed in chat. Candidate suspects: Ingelijst candidate never rotates (`NextQuizmaster` only moves the quizmaster, round has no end); Round369 ✓ keeps the same candidate (only ✗ rotates).
- Note: another SlimsteMensTimerServer (v0.1.3, uptime days, likely the installed service) listens on port 5000; use another port for dev runs.

### Phase 10c — Round logic rework (2026-11-30, Claude Code)

- Developer's rules for OpenDeur/Puzzel/Ingelijst implemented as one algorithm (see PLAN.md Phase 10c). Schema checked and approved by developer before implementation.
- Server: `RoundContext` (+`CandidateOrder`, `RoundComplete`), `RoundService` (`StartQuestion`, `EndQuestion`, `NextTurnQuestionRound`; old `NextTurnOpenDeurPuzzel`/`NextQuizmaster` removed), `RoundController` (RoundChanged broadcasts, `nextquizmaster` endpoint removed, 409 on Ingelijst removed), `SessionsController` now reuses `BuildRoundPayload` (adds `roundComplete`).
- Clients: `player.html`/`player.js` (Volgende panel, Klaar for Ingelijst candidate, roundComplete), `scoreboard.js` (Volgende in all three rounds, "afgelopen").
- Tests: new `SlimsteMensTimerServer.Tests` (xUnit 2.5.3, net8.0), 23 tests pass (`dotnet test` on the solution).
- REST check on dev build: Ingelijst with seats P1..P4, scores P3<P1<P4<P2 produced exactly the approved schema; Volgende on the last question → `roundComplete: true`.
- Not yet verified: browser smoke test of the three rounds (developer).
- Not committed. Docs updated: CLAUDE.md, README.md, PLAN.md.

### Phase 10c-2 — Finale rules + 3-6-9 outline (2026-12-01, Claude Code)

- Finale as agreed (see PLAN.md Phase 10c-2). Code: `RoundService.NextTurnFinale` / `FinaleOpponentOfCandidate`, `RoundController` (`marktile` penalty + auto-advance, `nextturn` broadcasts RoundChanged, `ApplyFinalePenaltyAsync`), `PlayersController` (409 on score increase in Finale), `player.js` (`stopTimer(endTurn)`, silent clock stop on RoundChanged, +20 disabled in Finale, no client-side nextturn on 5th answer), `scoreboard.js` (tile reset on turn removed — context comes from RoundChanged).
- `style.css`: `.round-tile.current` gets a #4DD0E1 border + ring (same light blue as the quizmaster highlight).
- Tests: 31 pass. REST check (scores 300/500/100/400): penalty applied once per tile, 5th answer starts the next question with the lowest score first, +20 → 409; a finalist at 0 ends and deletes the session.
- Not yet verified: browser test of the Finale and the 3-6-9 outline (developer). Not committed.

- Bugfix (2026-12-01): in 3-6-9 the ✗/✓ handlers re-enabled their button unconditionally after the request, overriding the role change that SignalR had already applied → the previous quizmaster kept an active ✗ for several questions. Now `refreshControls()` re-derives the state from the current context (`player.js`). Lesson: never force-enable a role-controlled button after an async call.

### Cleanup (2026-12-01, Claude Code)

- Postman collection rebuilt to reflect the current state: folders Status / Lobby / 3-6-9 / Open Deur-Puzzel-Ingelijst / Finale / Cleanup, 3 players, seat order incl. duplicate-ID 400, round algorithm checks, Finale penalty + 409 on score increase. Order now works in the Collection Runner. All 33 requests replayed against the dev server with matching expectations (a Python replay of the same spec; Newman/Postman itself not run).
- Removed unused CSS `.app-download`, `.app-qr`, `.app-download-label` from `style.css`.
- Added shared `.claude/settings.json`: allow `dotnet build/test/run`, `git status/diff/log`; `git push` and `git tag` always ask (Bash and PowerShell variants).
- Note: `.claude/settings.local.json` is tracked in git and contains stale local paths; proposal pending (untrack + gitignore).
- Not committed.

### Phase 11 step 0 — question set (2026-12-01, Claude Code)

- Plan approved by the developer: 15 topics with definitions (README), pilot tags, per-round tag targets with tolerance max(1, 20%), 6 parallel draft subagents, then reviewer, validator, developer review, merge.
- Done: topic definitions + pilot topic files (`questions/seed/*.topics.csv`; Puzzel 2/4 re-tagged so groups of a puzzle have different main topics), `questions/validate_questions.py` (tested on the pilot: 8 expected deviations/5 count errors because only 5 items per round exist).
- Drafts done (6 subagents). Validator on seed+drafts: counts match targets (120/40/30/40/60); 5 errors = duplicate question texts (Waddeneiland in 3-6-9 A+B; Deltawerken, Eiffeltoren, Marie Curie, Sherlock Holmes in Open Deur + Finale); 8 warnings (Puzzel groups sharing main topic: 13, 14, 20, 22, 25, 26, 27, 28); tag deviations only in Open Deur (4) and Ingelijst (8: eten 1, NL/BE 2, kunst 2 below; geschiedenis, aardrijkskunde, wetenschap, taal, religie 5 above); Finale 86 tags (budget 83+), 3-6-9 and Puzzel exactly on target.
- Reviewer done → `questions/seed/draft/REVIEW.md` (6 FOUT, 42 TWIJFEL, 12 TAG, 59 DUBBEL, 12 STIJL). Biggest issues: ~20 subjects overlapping across 3-6-9/Open Deur/Finale, Finale context words colliding with Puzzel groups, Ingelijst sorting/ fixedness problems, factual errors (Sagrada Família, Rupsje Nooitgenoeg, Dolittle, 'jambe', Asclepias, Guggenheim answer in question). Only part of the facts was web-verified (rate limit); the rest is listed under 'Niet kunnen verifiëren'. Awaiting developer decision on fix round.
- Web search for fact checks verified working before launch.

### Open items / next session (handoff from claude.ai chat, 2026-11-30)

1. **Smoke test** (not yet done): `dotnet build` the solution; run the server; play a session with 3 browser tabs. Check specifically:
   - Ingelijst: candidate sees Start/Stop but **no** Klaar; quizmaster tile grid + Volgende still work
   - `POST .../rounds/nextturn` during Ingelijst → 409
   - Lobby drag-and-drop still saves order; `PUT .../playerorder` with duplicate IDs → 400
   - Lobby landing page renders correctly without the app-download block
2. **Commit** (git will detect the moves into `archive/android-app/` as renames with `git add -A`), then **tag `v0.1.4`** — developer approves the tag/push.
3. **Small cleanups found, not yet done:**
   - Postman collection registers only 2 players, but `/start` requires 3 → "Start Session" returns 409. Add a 3rd player request.
   - Unused CSS classes `.app-download`, `.app-qr` in `wwwroot/css`.
   - GitHub secret `PLAY_STORE_JSON_KEY` no longer used (developer removes manually).
4. **Discussion before Phase 11:** the developer suspects a **logic error in the round / quizmaster structure** (who becomes candidate/quizmaster when, and how turns rotate within rounds). Analyse `Services/RoundService.cs` + `player.js` `deriveRole`/`setRole` against the real game rules and discuss — do not change code before approval. The Ingelijst Start/Stop question (see PLAN.md deviation note) is part of this.
5. **Phase 11** (question database) stays on hold until item 4 is settled; then correct `PLAN_item1_puzzle_database.md` (see PLAN.md) and add a server test project first.
6. Optional: `.claude/settings.json` allow-list for safe commands (`dotnet build`, `dotnet test`, `dotnet run`, `git status`, `git diff`, `git log`) — propose, developer approves.

---

## Completed phases

| Phase | Description | Archive file |
|-------|-------------|--------------|
| Phase 1 | Android app (Delphi/FMX) | `archive/PROGRESS_phase1_android_app.md` |
| Phase 2 | Multiplayer extension (ASP.NET Core server + Delphi client) | `archive/PROGRESS_phase2_multiplayer.md` |
| Phase 3 | CI pipeline, GitHub Releases, Windows installer (Inno Setup) | `archive/PROGRESS_phase3_installer.md` |
| Phase 4 | Discoverability & polish (#17 #18 #19 #20) | `archive/PROGRESS_phase4_discoverability.md` |
| Phase 5 | Google Play deployment + installer improvements (#15 + icons/stop-service) | `archive/PROGRESS_phase5_google_play.md` |
| Phase 6 | Browser-based player client (#22) | `archive/PROGRESS_phase6_browser_player.md` |
| Phase 7 | Web app theme & artwork (quiz-show style, Canva assets, switchable themes) | `archive/PROGRESS_phase7_web_theme.md` |
| Phase 8 | Sound effects & answer buttons for scoreboard | `archive/PROGRESS_phase8_sound_effects.md` |
| Phase 8b | Player audio controls (✓/✗ buttons on player page) | `archive/PROGRESS_phase8b_player_audio.md` |
| Phase 9 | Rejoin / reconnect — localStorage resume + SignalR onreconnected | `archive/PROGRESS_phase9_rejoin.md` |
| Phase 10 | Rounds system — full De Slimste Mens round structure (3-6-9, Open Deur, Puzzel, Ingelijst, Finale) | `archive/PROGRESS_phase10_rounds.md` |
| Phase 10b | Codex review fixes + Android app cleanup (web-only) | this file (above) |

### Phase 11 Q2.3b — review fixes applied (2026-12-01)
- 4 subagents applied REVIEW.md advice to the drafts (3-6-9, Open Deur + Finale, Puzzel, Ingelijst), tag-neutral replacements, web-verified new facts.
- Fixed: Sagrada Família, Rupsje Nooitgenoeg, Dolittle, Pied-à-terre, Guggenheim, monarchvlinder (zijdeplant), Ingelijst sorting/Christie/Ghiberti/Bordeaux 1855/Kuifje lists; all cross-round overlaps replaced in 3-6-9 / Finale.
- `python -I questions/validate_questions.py`: 0 errors, 0 warnings, 0 deviations (120/40/30/40/60).
- Not web-verified (own knowledge): several Ingelijst lists (Belgische provincies, Mohs, wolken, NAVO-alfabet, EK 1988, etc.), new Finale context words. Ingelijst eten/NL-BE/kunst at 2-3 (tolerance 2–4) instead of target 4.
- Nothing merged into seed/ and nothing committed; awaiting developer approval.

### Phase 11 Q2.4 — merged into seed (2026-12-01)
- Drafts merged into `questions/seed/*.csv` + `*.topics.csv` (120/40/30/40/60); `questions/seed/draft/` deleted. `validate_questions.py` (full and --seed-only): 0 errors, 0 warnings, 0 deviations. Not committed.

### Phase 11a — questions in play (2026-12-01)
- M0 lobby switch (`PUT questionmode`, `QuestionModeChanged`, radio buttons in lobby), M1 `Question`/`IQuestionSource`/`CsvQuestionSource` (CSV copied to output via `Content` link, `GameSettings:QuestionsPath`), M2 question draw in `RoundService` (+`RevealedAnswers`), M3 public payload without unmarked answers + `GET rounds/answers` (403 for non-quizmaster) + `TileMarked` with revealed answer, `QuestionAdvanced(index, text)`, Puzzel RoundChanged on mark, M4 `player.js`/`scoreboard.js`/lobby, M5 `QuestionBankTests` (47 tests green) + Postman folder "Internal question mode" (17 requests).
- Verified: REST smoke test on all rounds (no answer leaks, 403, reveal), browser check of lobby switch, quizmaster phone (3-6-9 answer, Puzzel answer tiles), scoreboard (Puzzel concept grid + highlight, Ingelijst revealed tiles). Test server stopped.
- Not yet tested by developer in a real multi-phone game; Postman collection not run in Postman. CI/installer: `questions/` is copied by publish (`CopyToPublishDirectory`), single-file publish verified locally (questions/ lands next to the exe).
- Not committed.

### Phase 11a follow-up — play-test fixes (2026-12-01)
- Question ends immediately when the last tile is marked in OpenDeur/Puzzel/Ingelijst (`RoundController.MarkTile` → `EndQuestion` + `RoundChanged`, both question modes). REST-checked: Puzzel marks 3 tiles → question 2.
- Starter per question = lowest-scoring player who has not started yet (score at that moment); `CandidateOrder` now means "already started". Test `CandidateOrderIsFrozenAtRoundStart` replaced by `StarterIsLowestScoreAmongPlayersWhoHaveNotStarted_AtThatMoment`.
- Puzzel data: sought word must not be part of a grid word. 9 words shortened to the remainder (klier, pad, Prikkel, …); 12 puzzles replaced entirely (6, 8, 9, 10, 11, 15, 16, 17, 18, 21, 24, 26) with new own puzzles (facts from own knowledge, not web-verified). `validate_questions.py` has a new check; 0 errors, 7 warnings (topic overlap within puzzles), 8 topic deviations.
- Not committed.

### Fix: stale browser cache after update (2026-12-01)
- Symptom (v0.2.0 install): no questions anywhere; the running game was in `PhysicalCards` because the lobby switch was never saved (stale cached `lobby.js` without the new handler; server verified fine: bank available, Internal flow works via REST and via the real lobby UI).
- Cause: static files were served without `Cache-Control`, so browsers applied heuristic caching on old `Last-Modified`.
- Fix: `UseStaticFiles` with `Cache-Control: no-cache` (revalidate via ETag, 304 when unchanged). Verified on a dev server. Not released/committed yet.

### macOS build (2026-12-01)
- `IpAddressHelper` now enumerates network interfaces (DNS only as fallback; unreliable on macOS). `installer/macos/start.command` (+ `.gitattributes` forcing LF). `ci.yml`: job `package-macos` (matrix osx-arm64/osx-x64 on `macos-latest`: publish single-file, port 5001, ad-hoc codesign, smoke test of /api/status + question bank, zip, upload artifact), `release` now waits for it but is not blocked by its failure and attaches `macos-packages/*.zip`; `workflow_dispatch` to try the Mac zips without a release.
- Docs: README (download table + "Running on macOS"), SETUP.md (Dutch Mac section), RELEASING.md, CLAUDE.md.
- Verified locally: build + 47 tests (Windows). NOT verified: the workflow itself (YAML only reviewed by eye), Rosetta smoke test for x64, Gatekeeper/AirPlay behaviour — developer tests on a 2017 MacBook Pro (Intel, macOS 13.7.8 → `osx-x64`).
- Not committed.

### macOS build — developer test (2026-12-01)
- `osx-x64` zip from the manual CI run tested on a 2017 MacBook Pro (macOS 13.7.8): server starts, reachable locally and from other computers, QR code shows the correct LAN address, question 1 of round 1 reached the player browsers.
- `osx-arm64` untested on real hardware (CI smoke test only). Released as v0.3.0 (new platform).

### Plan update (2026-12-01)
- `PLAN.md`: status refreshed (v0.3.0). The old "Phase 11b (original)" is replaced by **Phase 11b** (small: data dir, `used.json`, per-game asked-set, lobby pool status, reset) and **Phase 12** (question management; storage re-evaluated: CSV store recommended over SQLite now that macOS is supported; database only as optional Phase 13). `PLAN_item1_puzzle_database.md` marked superseded. Awaiting developer approval of both.

### Plan revision (2026-12-01)
- Developer: 11b (steps N1-N6 only) is released as patch v0.3.1; **v0.4.0 belongs to Phase 12**; remaining open points of 11b/12 accepted (lobby-only hint, CSV storage, localhost admin). The question-format documentation (`questions/FORMAT.md`: general CSV rules, column tables per round type, topic file, house style, example generation + review prompts for Claude/other AI models) and the duplicate check for new CSV files (`validate_questions.py --check`, normalized exact + near-duplicate rules, ported to C# in P4) belong to **Phase 12** (steps P1/P2), because there are no user-supplied question lists before that. Plan awaits the developer's approval; nothing implemented.

### Phase 11b — don't repeat questions across restarts (2026-12-01)
- N1 `DataDirectory.Resolve` (`GameSettings:DataPath`, else ProgramData / `~/.local/share`), installer `[Dirs]` creates `{commonappdata}\SlimsteMensTimer` (users-modify, kept on uninstall). N2 `used.json` in `CsvQuestionSource` (`Question.Key` hash, atomic write, corrupt/unwritable → memory only, stale keys dropped). N3 `Session.AskedKeys` + `Draw(round, askedThisGame)`; on pool wrap the used-set resets but never to a question of the same game. N4 `GET /api/questions/status` + lobby hint (Internal mode only). N5 `POST /api/questions/reset` (host machine only) + lobby link. N6 18 new tests (`QuestionPersistenceTests`; 65 total, green), Postman requests, README/SETUP/CLAUDE.md/appsettings.example.json.
- Verified: REST (status, used.json written, restart restores 1+1 used, reset), browser lobby (hint "Open Deur: nog 0 nieuwe vragen — daarna herhalingen" + reset link). Temp data dir used (not the installed service's ProgramData). NOT verified: Windows service writing to ProgramData after installing, macOS data dir.
- Not committed / not released.

### Phase 12 started (2026-12-02)
- P1 `questions/FORMAT.md` (English): general CSV rules, column tables + example rows per round, Puzzel rules (sought word not in a concept), duplicate rules, topics, house style, checker usage, generation prompts (Open Deur template + per-round table, Puzzel) and a review prompt.
- P2 `validate_questions.py --check <file> [--round]`: format check (optional `topics` column), duplicates within the file and against `seed/`, normalised (casefold/accents/punctuation); exact question or answer set = error; near-duplicate (>=70% shared answers; 3-6-9 same answer + >=60% shared question words) = warning; Puzzel compares concepts/keywords. Tested with fixture files (Open Deur, Puzzel, 3-6-9); seed validation unchanged (0 errors). Exit code 1 on errors.
- Not committed. Next: P3 QuestionStore (seed + user CSVs in data dir, disabled.json), P4 C# validation/import.

### Phase 12 — P3/P4 (2026-12-02)
- P3 `CsvQuestionSource` now loads the seed **plus** user files `<data dir>/questions/<round>*.csv` (each row validated; invalid rows/files skipped and logged) and applies `<data dir>/disabled.json` (question keys; built-in questions can be disabled, never deleted). New: `List(round)` (`QuestionListItem`: key, text, answers, origin, disabled, used), `SetDisabled`, pool/draw/`IsAvailable` ignore disabled questions. Kept the class (no separate QuestionStore) to avoid a second source of truth.
- P4 `Services/QuestionValidator.cs`: C# port of `validate_questions.py --check` (format per round, optional `topics` column, Ingelijst alphabetical, Puzzel sought-word/concept rules, exact + near duplicates within file and against bank). `PreviewImport` = dry-run (changes nothing), `CommitImport` writes the valid rows to `<round>_import_<time>.csv` and reloads; rejected rows reported, bad header imports nothing; Puzzel renumbered after the existing puzzles.
- 20 new tests (`QuestionStoreTests`), 85 total green. No REST/UI yet (P5/P6). Not committed.

### Phase 12 — P5/P6 (2026-12-02)
- P5 `Controllers/QuestionAdminController.cs` (`api/questions/bank/...`: list, disable, import dry-run/commit, export), all host-machine only (`QuestionsController.IsHostMachine` made internal static); `CsvQuestionSource` registered as concrete singleton + `IQuestionSource` forward.
- P6 `wwwroot/admin/questions.html` + `js/admin-questions.js` (Dutch UI): tabs per round, filter, on/off checkbox, export link, CSV file/paste -> check -> import with per-row report. Verified in the browser against a dev server with a temp data dir (list, dry-run, commit 41 questions, disable persisted in disabled.json). 87 tests green.
- Scope cut: no per-question create/edit form (import covers adding; edit = disable + re-import). Postman not extended yet. Not committed.

### Phase 12 — documentation (2026-12-02)
- SETUP.md (Dutch): section 'Eigen vragen toevoegen of vragen uitzetten' (admin page, check/import/export, data folder, pointer to `questions/FORMAT.md`). Postman: folder 'Question management (host only)' (list, import dry-run, export, disable). README/CLAUDE.md/FORMAT.md already done earlier. Not committed.

### Phase 12 wrap-up (2026-12-02)
- 87 tests green, docs complete. Open before release: install check of Windows service/Mac data dir (`questions/` and `disabled.json` writable), P7 and per-question edit form deferred (backlog).

### v0.4.0 verification (2026-12-03)
- Windows (installed service): import, disable and storage in the ProgramData folder confirmed working by the developer. macOS data dir (`~/.local/share/SlimsteMensTimer`, port 5001) still to be tested.

### macOS data dir verified (2026-12-03)
- On macOS .NET resolves LocalApplicationData to `~/Library/Application Support`, so the data folder is `/Users/<user>/Library/Application Support/SlimsteMensTimer` (used.json found there on the osx-x64 v0.4.0 build). Earlier docs said `~/.local/share` (wrong for macOS; correct for Linux). No code change needed; docs/comments corrected.
- Import and disable confirmed working on the Intel Mac (osx-x64 v0.4.0) by the developer. Phase 12 verified on Windows and macOS x64; osx-arm64 still untested on real hardware.

### Play-test confirmation (2026-12-03)
- Developer confirmed: 3-6-9 blue outline and the Finale seen working in play; round logic (Open Deur/Puzzel/Ingelijst/Finale) judged correct. Phases 10c, 10c-2 and the 11a browser test marked complete in PLAN.md; status line updated to v0.4.0.

### Plan: Phase 12b (2026-12-03)
- Developer decisions: no database, no code signing (stay free), admin link on the front page unprotected, per-round reset of 'used' on the admin page, single-question entry/edit with optional topics, built-in questions edited as copy + disable original; topic weighting = Phase 13. Phase 12b (E1-E7) written into PLAN.md, target v0.5.0; nothing implemented.

### Phase 12b implemented (2026-12-03)
- E1 lobby footer link *Vragenbeheer*. E2 `CsvQuestionSource.ResetUsed(round)` + `POST bank/{round}/reset-used`; admin buttons per round / all rounds. E3 `POST/PUT/DELETE bank/{round}[/{key}]` + `POST bank/{round}/validate`. E4 `Create/Update/Delete/ValidateOne` in `CsvQuestionSource`: user questions in `<round>_handmatig.csv` (+ optional `topics` column; Puzzel topics in `<file>.topics.csv`), atomic rewrite, empty file removed, Puzzel number automatic/kept, edited question gets a new key. E5 built-in edit = copy + original disabled (load-time duplicate check ignores disabled questions). E6 admin form (fields per round, live validation, topic chips, Sorteer alfabetisch, delete). E7 12 new tests (`SingleQuestionTests`), 99 total green; Postman + README/SETUP/FORMAT/CLAUDE docs.
- Validator: empty `topics` cell now allowed (C# and Python). Fixed a flaky test (`Internal_Round369_...`: a 1-char answer like "4" can appear in any JSON) by only asserting on answers of 4+ chars.
- Browser-checked on a dev server with a temp data dir: create (Open Deur + topic), edit prefill, Puzzel form (3 x 5 fields, live OK). Not verified: Windows/macOS installs, edit of a built-in question in the UI. Not committed.

### Phase 12c (2026-12-04)
- Node 20 warning: `upload-artifact` v5 -> v7, `download-artifact` v5 -> v8.
- New CI job `package-linux` (`linux-x64` on ubuntu-latest, `linux-arm64` on ubuntu-24.04-arm): self-contained single file, port 5000, `installer/linux/start.sh`, native smoke test, `.tar.gz` attached to the release (second download step in the release job). Docs: README, SETUP (Dutch), RELEASING, CLAUDE.md. Not tried on real Linux hardware.

### Phase 13 T1-T5 implemented (2026-12-04)
- T1 import topics: `topics` column (Puzzel `topics1..3`), optional second file in topics-file format merged on question text (Puzzel: group name, else position + warning); `CommitImport` now stores topics (it dropped them before; Puzzel via `<file>.topics.csv`); export writes the topic columns; `POST import` also takes JSON `{csv, topics}`; admin page: second file picker, file warnings, topics column and a per-topic count overview. All five ChatGPT draft pairs import with topics (dry-run: 60/20/15/20/20 accepted).
- T2 seed topics loaded (`*.topics.csv` now copied by the csproj); override logic in `topics.json` now compares with the shipped topics (explicit "no topics" supported).
- T3 `TopicTally` + `Draw(round, asked, tally)` soft balancing, `GameSettings:TopicBalance`.
- T5 tests (`TopicTests`, 12 new, 112 total green), FORMAT.md (prompts with 16 topics, Puzzel columns, second-file rules), checker `--topics`, README/SETUP/CLAUDE/Postman/appsettings.example. T6 (cultuur re-tag) still open: separate diff for developer review.

### Phase 13 T6 done (2026-12-04)
- A reviewer pass proposed `cultuur` for 22 of ~300 built-in questions (3-6-9 7, Open Deur 3, Ingelijst 1, Finale 5, Puzzel 6 groups); the developer accepted all 22 and asked to fix the tag errors found on the way: Atomium + G4 (+ Nederland en België), Guggenheim + Mount Rushmore (+ wereld), Finale `set` (+ sport) and `schaal` (+ muziek), Puzzel 9 Wijn (+ eten en drinken). Only the `*.topics.csv` files changed; checker 0 errors, 112 tests green.

### Phase 14 implemented (2026-12-07)
- 3-6-9 now follows the printed rules: fixed quizmaster per question, n-1 candidate attempts, then the quizmaster's own attempt on a separate question (same index/tile; ✓ marks the tile with the drawn answer and he becomes candidate, ✗ leaves it empty and the circle continues with the quizmaster unchanged). After ✓ the new quizmaster is the candidate's right neighbour. `RoundContext.QuizmasterAttempt`, `RoundService.CorrectRound369`, controller `correct`/`nextturn` send `TurnAdvanced(..., quizmasterAttempt)`, scoreboard header shows "laatste kans voor de quizmaster", phone answer key includes the attempt. 10 new/rewritten 369 tests + 1 internal-mode test; 119 green. Not yet play-tested; not committed.

### Question bank extension (2026-12-25, Claude Code)
- New pop-culture questions (film, tv, music, books; audience 35-75) written and fact-checked; ChatGPT drafts reviewed for obscurity/difficulty/audience (all 15 puzzles and 17 of 20 Ingelijst lists dropped). Popculture needs no own label: existing topics film/tv, muziek, literatuur, cultuur.
- Merged into `questions/seed/`: 3-6-9 217, Open Deur 78, Puzzel 55, Ingelijst 55, Finale 108. Draft folder removed. Validator targets, test counts and `questions/README.md` updated. 119 tests green, checker 0 errors (60 topic-balance deviations, expected with the pop-culture focus).
- Released as v0.7.0 together with Phase 14 (3-6-9 rules; not play-tested yet at release time).

## Test findings Phase 15 (2026-12-27, testing still running)

1. No clock during the first Open Deur question. Not reproduced: candidate phone ticks after the 3-6-9 -> Open Deur change (headless Edge). Open: does this mean the tick sound on the scoreboard (autoplay block until a click?) or the Start button/score?
2. 3-6-9 review step only when nobody answered correctly (no review after a correct answer). Approved and implemented 2026-12-27.

## Round selection and Collectief Geheugen (2026-12-27)

- Committed Phase 15 so far as 9ed7e8a on main (not pushed).
- 15f-15j done; 15h trial batch (5 stories) waits for review, 15k not started.
- validate_questions.py reports one expected error until there are 60 stories.
- 15k (2026-12-27): 55 stories by five subagents (one per period), separate reviewer with web checks; validator 0 errors. Not committed.

## Handover (session stopped 2026-12-27)

- Built and automatically tested: Phase 15a-15k and the design changes; 155 tests, 118 Postman checks, validator 0 errors.
- Git: Phase 15a-15e + design committed as 9ed7e8a on main, NOT pushed. Everything after it (#34, #32, the 60 stories) is NOT committed.
- Waiting for the developer: test with `claude/TESTPLAN_fase15.md`, judge the four stories listed there.
- Test server stopped.

Test finding (developer): quizmaster's 'Volgende' during a running clock in Puzzel ends the whole question; expected: pass to the next candidate. Proposal: rename to 'Volgende speler' (= nextturn, guarded by candidateId). Waiting for approval.

Developer tested the plan: all OK except not tested yet: physical cards, section 6 (layout; the reported list repeated section 4 there). Stories closed (developer reviews all questions later).
Built on approval: quizmaster/scoreboard button is now "Volgende speler" (= nextturn, guarded by candidateId/questionIndex); scoreboard tiles follow the lobby's seating order. 155 tests, 118 Postman checks, REST smoke test OK. Not committed.

2026-12-27: developer confirmed all remaining tests (passing the turn, seating order, physical cards, layout). Phase 15 test complete; waiting for commit/release.

2026-12-27: #26 built (docs/HANDLEIDING.md, ? button + overlay on the three pages). Waiting for the developer's review.

2026-12-27: developer tested the manual (#26): works.

2026-12-27: #35 winner screen built.

2026-12-27: developer tested #35: OK; fanfare removed on request.

2026-12-27: winner screen ranking now shows the finalists' points from before the Finale (developer).

2026-12-27: difficulty review of the question bank; 17 Ingelijst and 2 Open Deur questions replaced, 3 story terms eased, independent review; validator 0 errors. Topic balance Ingelijst is less even (no 'eten en drinken'). Not committed.

2026-12-27: Belgian capitals question replaced by male animal names; question changes committed, not pushed.

2026-12-27: push and v0.9.0 on the developer's request; v1.0.0 after a game night with the installed build.

2026-12-27: code review (claude/CODE_REVIEW.md); Phase 16 planned, not started (developer play tests v0.9.0 first). No code changed.

2026-12-27: GitHub issues #6-#10 created for Phase 16; commit rule added to CLAUDE.md and PLAN.md.

2026-12-28: #33 step G1: five trial sets in questions/galerij/ (40 images, ~10 MB), checked on contact sheets; waiting for the developer's review. Not committed. Phase 16 and G2+ not started.

2026-12-28: #33 step G5: 35 more sets built (40 sets, 320 pictures, 36 MB) and checked by a separate reviewer; licences PD/CC0/BY/BY-SA, no NC. Awaiting the developer's review of questions/galerij/overzicht.html (open: ontdekkingsreizigers and zelfportretten may be too hard). Not committed.

2026-12-28: #33 developer review of the sets: replaced ontdekkingsreizigers, plaatsnamen and twee-betekenissen with tv-presentatoren, vogels and sportattributen; close-ups, zelfportretten and sterrenbeelden stay. Not committed.

2026-12-28: #33 step G5: the developer approved the 40 sets (good enough to continue). Not committed; G2 and later not started.

2026-12-28: Phase 16 (#6-#10) built: unused hub methods removed, score clamp, origin check instead of CORS, double-tap protection, backup of user files with skipped rows, self-reconnecting screens (js/connection.js). 173 tests pass; reconnect, double tap, stale turn and origin verified in headless Edge. Not pushed (issues close on push). Developer play test open.

2026-12-28: project paused by the developer. Sets and Phase 16 committed (3a0a060..6dfc03a), not pushed. No test server running. Open points: "Next" and "Te testen" in PLAN.md.

2027-01-01: v0.9.1 tagged, released. Developer tested v0.9.0: all functional changes OK; v0.9.1 (Phase 16) not tested yet. New rule: the candidate gets no 'Volgende speler' / 'Volgende vraag' button (double trigger with the quizmaster); only quizmaster and scoreboard/lobby pass the turn or continue. Developer: continue with De Galerij (#33). Plan presented, waiting for approval.

2027-01-01: approved. Step 1 done: the candidate has no button that moves the game on; quizmaster and scoreboard have "Volgende speler" in the Finale too. 173 tests, Finale checked in headless Edge. Next: shuffle answers (#36), then #33 G2.
2027-01-01: step 2 (#36) done: answers are shuffled at the draw, never alphabetical (Puzzel keeps concept-keyword links). 178 tests. Next: #33 G2.
2027-01-01: step 3, #33 G2 done: server part of De Galerij (round state, sets from galerij.csv, slideshow endpoints, neutral picture addresses). Off by default until G3. 186 tests, HTTP smoke test OK. Postman requests follow in G4. Nothing pushed.
2027-01-01: #33 G3 done: gallery screens (scoreboard, phones, lobby checkbox), round on by default (internal questions only). 186 tests; a full set played in headless Edge. Waiting for the developer test (together with the new button structure). Open: G4 (attribution page, Postman), G6 (packages); no release before those.
2027-01-01: developer play test (3 simulated players, Galerij + Finale only): OK. Gallery flow correct; quizmaster-only control of the game is nicer. Not tested: other rounds with the new buttons, real phones, v0.9.1 / Phase 16 points.
2027-01-01: #33 G4 and G6 done: attribution page /herkomst.html (list hidden until asked, it gives away answers), GET /api/gallery/credits, Postman folder De Galerij, pictures in all published packages (test publish win-x64: 320 pictures, 133 MB unpacked), CI smoke test checks the sets on macOS/Linux. Not run: the CI packaging jobs and the Inno Setup build. No tag or release. Next: difficulty review of all questions (#37), then the developer tags a version for a group test.
2027-01-01: difficulty review (#37) done by four subagents, reports in claude/review_difficulty/ (no data changed): 3-6-9 47/217, Open Deur 13/78, Finale 9/108, Puzzel 17/55, Ingelijst 15/55, Collectief Geheugen 22/60 (key terms), Galerij 17/40 sets. Waiting for the developer: which proposals to apply (then fact-check by a separate reviewer).
2027-01-01: developer reviewed the difficulty report. Applied (uncommitted): Puzzel 17, Open Deur 13, Finale 9, Collectief Geheugen 22, 3-6-9 14, plus fact-check fixes; framed-list rule added to FORMAT.md/README.md; validator 0 errors, 186 tests pass. Waiting for approval: claude/review_difficulty/nieuwe_voorstellen.md (28 x 3-6-9, 17 x Ingelijst). Still to do: gallery pictures (new and replacement sets; dieren fully replaced, provincial flags kept), then commit.
2027-01-01: applied nieuwe_voorstellen.md: 28 x 3-6-9 (r35 without "resusfactor") and 15 x Ingelijst (r30 and r48 reworded by developer). Open: replacements for ingelijst lines 39 and 44 (proposal pending), online fact check of the new rows, gallery pictures, commit.
2027-01-01: ingelijst lines 39 (Stratego) and 44 (punctuation marks) from developer suggestions; three fact-check fixes applied. All text replacements done, uncommitted. Open: gallery pictures, then commit.
2027-01-01: developer decided: no instruction visible for the candidate, quizmaster only (optional 10th column "instruction" in galerij.csv, built, uncommitted); meetinstrumenten answers = instrument names if the pictures are clear. Two subagents collect pictures into claude/review_gallery/ for review.
2027-01-02: #39 "Vraag overslaan" built (scoreboard only), 193 tests pass; uncommitted.

2027-01-02: gallery pictures approved and merged: 46 sets / 368 pictures (4 sets replaced, 6 added, single replacements; schilderij-details 8 kept to avoid a duplicate Great Wave; DDR picture kept). 193 tests pass. Quizmaster instruction line not yet seen in a browser. Released as v0.10.0 for a group test.
