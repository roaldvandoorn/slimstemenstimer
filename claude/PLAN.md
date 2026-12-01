# De Slimste Mens Timer — Plan

## Status: Phase 10c implemented — awaiting browser smoke test, commit and `v0.1.4` tag; Phase 11 on hold

---

## Phase 10c — Round logic rework (OpenDeur / Puzzel / Ingelijst) ✅ Implemented (2026-11-30), browser test pending

Agreed rules (developer): N questions for N players; every player is quizmaster once; the first candidate of each question is the lowest-scoring player who has not yet started a question (re-evaluated per question, seat order breaks ties); quizmaster = seat before that candidate; candidates follow seat order; tiles persist within a question; a question ends when all answers are marked, by the last candidate's Klaar, or the quizmaster's manual Volgende; round ends after question N.

| # | Description | Status |
|---|-------------|--------|
| R1 | `RoundContext.CandidateOrder` + `RoundComplete`; shared algorithm in `RoundService` (`StartQuestion`, `EndQuestion`, `NextTurnQuestionRound`) | ✅ Done |
| R2 | `RoundController`: nextturn/nextquestion broadcast `RoundChanged` for the three rounds; 409 on Ingelijst removed; `nextquizmaster` removed; shared `BuildRoundPayload` | ✅ Done |
| R3 | Player page: Klaar back for Ingelijst candidate; Volgende panel for quizmaster in all three rounds; `roundComplete` → no role. Scoreboard: Volgende in all three rounds, "afgelopen" header | ✅ Done |
| R4 | xUnit project `SlimsteMensTimerServer.Tests` (23 tests, all green) | ✅ Done |
| R5 | Browser smoke test of OpenDeur / Puzzel / Ingelijst | ⏳ Developer |

### Phase 10c-2 — Finale rules ✅ Implemented (2026-12-01), browser test pending

Rules (developer): top-2 finalists; fixed random non-finalist quizmaster; lowest score starts each question; all 5 answers → next question; other finalist may give the remaining answers; both done → next question; correct answer = opponent −20, never any point gain; game ends when a finalist hits 0 (stalling by start/stop or letting the clock run is deliberate tactics, no question limit). Also: active 3-6-9 question gets the light-blue (#4DD0E1) outline.

| # | Description | Status |
|---|-------------|--------|
| F1 | `NextTurnFinale`: tiles persist, remaining answers to the other finalist, ends on 5 answers or 2 turns | ✅ Done |
| F2 | `marktile` in Finale: −20 for opponent, idempotent, game end at 0, auto next question on 5th answer | ✅ Done |
| F3 | `PUT score` rejects increases in Finale (409); +20 / Herstel disabled; clock stops silently when the server moves on | ✅ Done |
| F4 | 3-6-9: light-blue outline on the active question tile | ✅ Done |
| F5 | 8 finale tests (31 tests total, green) + REST check | ✅ Done |

Supersedes the Phase 10b S1/S2 behaviour for Ingelijst (Klaar hidden, 409 on nextturn), which was based on the wrong model.

---

## Phase 10b — Codex review fixes & Android cleanup ✅ Complete (2026-11-30)

| # | Description | Status |
|---|-------------|--------|
| S1 | Codex P1: no Klaar for Ingelijst candidate (`player.js`) | ✅ Done |
| S2 | Codex P1: `nextturn` returns 409 during Ingelijst (`RoundController`) | ✅ Done |
| S3 | Codex P2: `SetPlayerOrder` rejects duplicates via set equality (`SessionsController`) | ✅ Done |
| S4 | Remove `/api/appqr` + app-download block in lobby | ✅ Done |
| S5 | Move Delphi/Android sources + `deploy-android.yml` to `archive/android-app/` | ✅ Done |
| S6 | Update README, SETUP, RELEASING, CLAUDE.md for web-only | ✅ Done |
| S7 | Tag `v0.1.4` | ⏳ Developer (after local smoke test) |

Deviation from `codex_review_assessment.md`: the Ingelijst candidate keeps **Start/Stop**; only Klaar is hidden.
Reason: the candidate's clock runs during Ingelijst in the real game, and the round/quizmaster structure is
up for review before Phase 11 (developer suspects a logic error there).

---

## Phase 11 — Puzzle-card Database 🔨 Started (2026-12-01) — step 0: seed questions

### Step 0 — Seed question sets (`questions/seed/*.csv`)

| # | Description | Status |
|---|-------------|--------|
| Q1 | Pilot batch: 5 questions per round type, in the CSV import format of `PLAN_item1_puzzle_database.md` | ✅ Done — approved; fact-check recommendations applied (2026-12-01) |
| Q2 | Full set: 120 × 3-6-9, 40 × Open Deur, 30 × Puzzel, 40 × Ingelijst, 60 × Finale (incl. pilot) | ✅ Done — merged and committed `08d6451` (2026-12-01); validator 0/0/0 |

Q2 sub-steps (developer-approved plan, 2026-12-01):

| # | Description | Status |
|---|-------------|--------|
| Q2.1 | Topic list (15) with definitions in `questions/README.md`; pilot tagged (`questions/seed/<round>.topics.csv`); tag targets per round: 3-6-9 11 / Open Deur 4 / Puzzel 10 (per group) / Ingelijst 4 / Finale 6 per topic, tolerance ±max(1, 20%) | ✅ Done |
| Q2.2 | Drafts by 6 parallel subagents → `questions/seed/draft/` (3-6-9 split A/B by main topic; 54 + 61 questions) | ✅ Done (2026-12-01) — validator: 5 duplicate-question errors, Ingelijst tags below budget (eten 1, NL/BE 2, kunst 2) |
| Q2.3 | Reviewer subagent → `questions/seed/draft/REVIEW.md` | ✅ Done — 6 FOUT, 42 TWIJFEL, 12 TAG, 59 DUBBEL, 12 STIJL; many facts could not be web-verified (limit) |
| Q2.3b | Apply review fixes (tag-neutral replacements), extra fact-check of the unverified list, re-validate | ✅ Done — validator 0 errors / 0 warnings / 0 deviations; awaiting developer approval to merge (Q2.4) |
| Q2.4 | `questions/validate_questions.py` (checks + topic counts + deviation flags) | ✅ Written, tested on the pilot; to run on the drafts |
| Q2.5 | Developer reviews REVIEW.md + validator output; after approval merge drafts into `questions/seed/*.csv` and `*.topics.csv`, delete `draft/` | ⏳ |

Decisions (developer, 2026-12-01):
- Own, original questions in the board game's style — never copied from the physical cards.
- General knowledge in the broadest sense; no time-bound questions (current office holders etc.); major historical events are fine.
- Puzzel `questionText` = "Puzzel 1", "Puzzel 2", … — never a hint towards the solution. Numbering is continuous across batches.
- Ingelijst answers sorted alphabetically (as on the physical cards).
- Exclusions are stated in the question text (e.g. "Australië en Antarctica tellen niet mee"); non-obvious facts are verified with a web search.
- Accepted alternative answers go in the same field, separated by ` / ` (e.g. `Muggen / Luizen`). Open point for S3/S8: import keeps the field as-is; display shows it as-is.
- Open point for S3 (CSV import): dedup on `questionText` is unsafe for Puzzel ("Puzzel 1" from a later file would overwrite) — dedup Puzzel on concepts instead.
- Open point for S3: grid order of the 12 Puzzel concepts is not in the CSV — import/display must shuffle.

---

## Phase 11a — Questions in play: MVP straight from the CSVs 🔨 Implemented 2026-12-01 — awaiting developer browser test, commit

Developer decision (2026-12-01): first make the game actually *ask* questions; database/admin/import (Phase 11b = the original S1–S9 below) comes later. Questions are read from `questions/seed/*.csv`.

Behaviour (developer):
- **Quizmaster phone:** sees the question text and, instead of numbered tiles, the actual answers on the tiles (3-6-9: the single correct answer; Open Deur 4, Puzzel 3 keywords, Ingelijst 10, Finale 5). Marking a tile correct works as today.
- **Scoreboard:** shows the question text and numbered tiles. When the quizmaster marks a tile correct, that answer becomes visible on the scoreboard (in the tile). Unmarked answers are never sent to the scoreboard.
- **Candidates / other players' phones:** see the question text (Puzzel: the 12 concepts) but never the answers.

Design:
| # | Step | Notes |
|---|------|-------|
| M1 | `Question` model + `IQuestionSource` + `CsvQuestionSource` (singleton; reads CSVs once at start, UTF-8, quoted fields; files copied to output as `Content`, installer/zip include `questions/seed/`; path configurable in `appsettings.json` `GameSettings:QuestionsPath`) | per session, remembers used questions (no repeats within a game); random draw; Puzzel: 12 concepts shuffled, 3 keywords as answers; ` / ` alternatives kept: quizmaster sees all, scoreboard reveals the first one |
| M2 | `RoundService`: draw the next question at every question start (`StartQuestion`; 3-6-9 and Finale: on each advance) → `RoundContext.Question` (text, answers, concepts); answers-count replaces fixed tile counts where relevant; Finale: 5, 3-6-9: 1 | lazy drawing removes the 9N/9 inconsistency from the old plan; pool exhausted → clear used-set and continue (log warning) |
| M3 | API/payload: public round payload (`BuildRoundPayload`) gets `questionText`, `concepts`, `answerCount`, `revealedAnswers[]` (only marked tiles); **no** answers. New `GET /api/sessions/{id}/rounds/answers?playerId=` returns full answers only when `playerId` is the current quizmaster. `TileMarked` broadcast carries the revealed answer text | house-game security level: playerId is not a secret; acceptable, noted |
| M4 | Clients: `player.js` quizmaster view shows answers on tiles (fetch after `RoundChanged`/`QuestionAdvanced`), others see question text; `scoreboard.js` shows question text + numbered tiles, fills the tile on `TileMarked`; Puzzel grid of 12 concepts on scoreboard and phones | CSS for long Ingelijst/Finale answer text |
| M5 | Tests: `CsvQuestionSource` (all seed files load, counts 120/40/30/40/60, no repeats within a session, alternatives), RoundService question draw, payload never contains unmarked answers; Postman: new request for `rounds/answers`; REST smoke test | xUnit |
| M6 | Docs (CLAUDE.md REST list, SETUP/RELEASING if installer layout changes), browser test by developer | ✅ Docs done; ⏳ developer browser test |

Added by developer (2026-12-01):
- **M0 — Question-mode switch in the lobby.** `Session.QuestionMode` = `PhysicalCards` (current behaviour, default) | `Internal`. Chosen in the lobby before the game starts, applies to the whole game; `PUT /api/sessions/{id}/questionmode` (Lobby state only, else 409), included in `GET session`, `SessionChanged`-style broadcast so the lobby stays in sync. `PhysicalCards`: everything works exactly as today (numbered tiles, no questions, no `answers` endpoint). `Internal`: M2–M4 behaviour. The switch is disabled (with a hint) when the question files cannot be loaded. Tests: mode default, 409 after start, payload/behaviour per mode; Postman request.
- **Fresh set every game (no persistence needed).** Draws are random; in addition `CsvQuestionSource` keeps one **server-wide, in-memory** used-set per round type (not per session): it draws unused questions first and only resets a round's set when the pool is exhausted. Consecutive games on the same server run therefore get different questions (3-6-9 120, so ~13 games before a repeat), and after a server restart the order is random anyway. Not covered: after a restart the same question may reappear in the very next game (chance small); a `used.json` file could remove that — left to Phase 11b.

Out of scope for 11a: persistence of used questions across sessions, admin UI, import, lobby pool warning (→ 11b: `SqliteQuestionSource` replaces `CsvQuestionSource` via the same interface).

Open point for the developer: Puzzel — when a keyword is marked correct, should its 4 concepts also be highlighted/greyed in the 12-concept grid on the scoreboard? (default proposed: yes, simple highlight).

---

## Phase 11b (original) — Puzzle-card Database

Round/quizmaster review settled by the developer (2026-12-01); implementation S1–S9 follows after the seed questions.
Known plan corrections still to make: success criteria wrongly ticked; Round369 threshold 9N vs 9 inconsistent (S2 vs S7);
Finale question count undefined; CSV examples contain invented data; server test project must be created first.

SQLite question database: 5 question types, admin UI for management, CSV import with validation, "no repeat" heuristic.

See full plan: `PLAN_item1_puzzle_database.md`

### Steps (TBD — approval pending)
| # | Description | Status |
|---|-------------|--------|
| S1 | Database setup (SQLite, EF Core models) | Pending approval |
| S2 | Question service (CRUD, heuristic) | Pending approval |
| S3 | CSV import service (validation, dedup) | Pending approval |
| S4 | API endpoints (QuestionController) | Pending approval |
| S5 | Admin web UI (`/admin/questions`) | Pending approval |
| S6 | Lobby warning (pool status) | Pending approval |
| S7 | Round service integration | Pending approval |
| S8 | SignalR broadcast (questions on-screen) | Pending approval |
| S9 | Unit tests | Pending approval |

---

## Phase 10 — Rounds System (De Slimste Mens) ✅ Complete

Full round structure: 3-6-9, Open Deur, Puzzel, Ingelijst, Finale.
Role-aware player controls. Lobby drag-and-drop ordering. Round tile indicators on scoreboard.

See full plan: `archive/PLAN_phase10_rounds.md`

### Steps
| # | Description | Status |
|---|-------------|--------|
| S1 | Drag-and-drop player ordering in lobby | ✅ Done |
| S2 | Server model: RoundState + RoundContext | ✅ Done |
| S3 | New RoundController + round-control endpoints | ✅ Done |
| S4 | GameHub: new broadcast methods | ✅ Done |
| S5 | Scoreboard rework (round header + tile area) | ✅ Done |
| S6 | Player page rework: role-aware controls | ✅ Done |
| S7 | Round 3-6-9 auto-start + advancement logic | ✅ Done |
| S8 | Rounds OpenDeur, Puzzel, Ingelijst: start-flow + advancement | ✅ Done |
| S9 | Finale round | ✅ Done |
| S10 | Integration, polish, and state restore on rejoin | ✅ Done |
| S11 | Sound effect wiring for new rounds | ✅ Done |
| S12 | Final review + documentation | ✅ Done |

---

## Completed phases

| Phase | Description | Archive file |
|-------|-------------|--------------|
| Phase 1 | Android app (Delphi/FMX) | `archive/PLAN_phase1_android_app.md` |
| Phase 2 | Multiplayer extension (ASP.NET Core server + Delphi client) | `archive/PLAN_phase2_multiplayer.md` |
| Phase 3 | CI pipeline, GitHub Releases, Windows installer (Inno Setup) | `archive/PLAN_phase3_installer.md` |
| Phase 4 | Discoverability & polish (#17 #18 #19 #20) | `archive/PLAN_phase4_discoverability.md` |
| Phase 5 | Google Play deployment + installer improvements (#15 + icons/stop-service) | `archive/PLAN_phase5_google_play.md` |
| Phase 6 | Browser-based player client (#22) | `archive/PLAN_phase6_browser_player.md` |
| Phase 7 | Web app theme & artwork (quiz-show style, Canva assets, switchable themes) | `archive/PLAN_phase7_web_theme.md` |
| Phase 8 | Sound effects & answer buttons for scoreboard | `archive/PLAN_phase8_sound_effects.md` |
| Phase 8b | Player audio controls (✓/✗ buttons on player page) | `archive/PLAN_phase8b_player_audio.md` |
| Phase 9 | Rejoin / reconnect — localStorage resume + SignalR onreconnected | `archive/PLAN_phase9_rejoin.md` |
