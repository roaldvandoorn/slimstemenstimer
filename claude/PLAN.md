# De Slimste Mens Timer — Plan

## Status: v0.4.0 released (question management, verified on Windows and Intel Mac). v0.5.0 released (Phase 12b: single-question entry/edit, admin link, per-round reset of used); v0.5.1 released (Phase 12c: Linux builds, Node 24 actions); Phase 13 (topic weighting, topics on import, `cultuur` re-tag) released as v0.6.0; Phase 14 (3-6-9 rules) and the question bank extension (217/78/55/55/108) released as v0.7.0. Open: osx-arm64 untested on hardware, Windows code signing postponed.

**Play-test 2026-12-26:** a full game with 5 players. The game mechanics and the flow to the next questions and rounds are correct — **no changes to the round/turn logic** (developer).

**Next (saved 2026-12-28, project paused):** Phase 16 is built and committed, and the 40 picture sets of #33 are approved; 6 commits are **not pushed** (issues #6-#10 close on push). Open: (1) developer play test of v0.9.0 and Phase 16, see "Te testen" below; (2) push, when the developer says so; (3) v0.9.1 / v1.0.0 after the game night; (4) #33 G2-G4 and G6 (server, screens, attribution page and docs, installer), start only on the developer's word.

## Te testen (Fase 16 en v0.9.0, stand 2026-12-28)

- [ ] Telefoons op het thuisnetwerk kunnen deelnemen en punten geven (controle op herkomst, #7)
- [ ] Telefoon vergrendelen of wifi even uit: daarna klopt de stand weer (#10)
- [ ] Scorebord na een wifi-onderbreking: stand klopt; het tikgeluid start pas weer bij de volgende Start
- [ ] Dubbeltik op Goed/Fout telt een keer; snel achter elkaar goedkeuren voelt niet traag (slot van 0,7 s, #8)
- [ ] Lobby openen van een lopend spel gaat door naar het scorebord
- [ ] Spelopzet en nieuwe layouts van v0.9.0

**Worked out with the developer (2026-12-27):** #32 new round **Collectief Geheugen** (game flow, scoring and a first set of 60 stories all decided — see `claude/improvements.md`) and #34 **round selection in the lobby** (checkboxes, all on by default, Finale always on, lobby only). #32 depends on #34 and on the auto-scoring of Phase 15. #33 De Galerij is parked as an idea.

---

## #33 — De Galerij, plan approved 2026-12-27 (G1 and G5 done; G2-G4, G6 open)

| Stap | Inhoud | Test |
|---|---|---|
| G1 | Setformaat, herkomstbestand (maker, licentie, bron), 5 proefsets | ontwikkelaar beoordeelt |
| G2 | Server: ronde, plaatjes onder neutrale namen, stand van de diavoorstelling, Goed/Volgende, daarna de logica van Open Deur | xUnit: beurten, punten, niets verklappen |
| G3 | Scorebord en telefoons: plaatjes vooraf laden, antwoord alleen bij de quizmaster, overzicht en tussenscherm | browser en speeltest |
| G4 | Herkomstpagina, handleiding, CLAUDE.md, Postman | nalopen |
| G5 | Overige 35 sets, met aparte controle op herkenbaarheid, licentie en verklappende tekst in beeld | contactbladen voor de ontwikkelaar |
| G6 | Installer en pakketten met de plaatjes | release-build |

Omvang: 40 sets = 320 plaatjes, geschat 25–50 MB (afhankelijk van de resolutie). Uitsneden vragen een beeldbibliotheek (Pillow): eerst toestemming vragen.

Mechanics and decisions: `claude/ANALYSIS_galerij.md`. Phase 16 comes before G2; G2 and later start only when the developer says so.

Status 2026-12-28: the 40 sets are approved by the developer (G1 and G5 done). Next: G2, after Phase 16.

## Phase 16: robustness fixes from the code review (built 2026-12-28, awaiting play test)

Source: `claude/CODE_REVIEW.md` findings 1, 2, 3, 5, 6. Started on the developer's request. Game rules, turn order and the end of questions and rounds do not change. Target v0.9.1, then v1.0.0.

| Step | Issue | Finding | Change | Test |
|---|---|---|---|---|
| 16a | #6 | 6 | Remove unused hub methods `BroadcastRoundChanged`, `TileMarked`, `QuestionAdvanced`, `TurnAdvanced`; clamp `PUT score` to 0-1000 | xUnit for the clamp; game in the browser |
| 16b | #7 | 5 | Remove CORS; reject state-changing requests whose `Origin` is not the server's own (no `Origin` = allowed, so Postman keeps working) | curl with foreign / own / no origin; phones over LAN address; SignalR connects |
| 16c | #8 | 3 | Quizmaster's check/cross get the same tap lock as the candidate button; cross sends `forTurn()`, server checks it in 3-6-9 too | xUnit stale turn gives 409; double tap in the browser |
| 16d | #9 | 2 | A user question file with skipped rows is copied to `.bak` before it is rewritten; the admin page shows which rows were skipped | xUnit: `;` file and duplicate row survive a save and a delete |
| 16e | #10 | 1 | Scoreboard, lobby and phone: keep reconnecting, rejoin the group and reload the session after reconnect and on `visibilitychange` | stop/start the server and lock a phone during a game |

One commit per step, ending its message with `Fixes #<issue>` so GitHub closes the issue on the push to `main` (only when the step is done and tested; a partial step uses `Refs #<issue>`). `#` numbers in this table are GitHub issues, not `improvements.md` items.

After each step: tests, `claude/PROGRESS.md`; `docs/HANDLEIDING.md` and `CLAUDE.md` where behaviour changes.

## #35 — Winner screen, approved 2026-12-27 — built and tested

Scoreboard: after a natural end the last answers stay, with **Toon de winnaar** (physical cards: follows after 3 s); name, ranking (winner, other finalist, rest by score), no sound (developer). Not after **Beëindig spel**. Phones name the winner once the scoreboard does. No change to turns, scoring or round ends.

---

## #26 — Manual per screen, approved 2026-12-27

| # | Step | Status |
|---|---|---|
| 26a | `docs/HANDLEIDING.md` (Dutch), chapters Lobby / Scorebord / Telefoon: what the screen is, how to use it, which button when | ✅ |
| 26b | **?** button on each page → overlay with that chapter (`wwwroot/js/help.js`, own minimal Markdown rendering, no packages); served as `/handleiding.md`, copied next to the exe | ✅ |
| 26c | Test that every page has its chapter; links from README / SETUP | ✅ |

One source for app and repository; no screenshots.

---

## Phase 15 — Auto-score, review step, candidate buttons (#23–#25) — approved 2026-12-26, implemented 2026-12-26 (15a–15e), waiting for the developer's test. Release target v0.8.0

Analysis: `ANALYSIS_playtest_23-25.md`. **Who gets the turn, when a question is finished and when a round ends stay as they are** (developer). The only change in flow: the next question appears after "Volgende vraag" (15d), and in the Finale the turn passes on Klaar instead of Stop (15e).

| # | Step | Notes | Tests | Status |
|---|---|---|---|---|
| 15a | **Score changes as deltas**: `POST players/{pid}/score/adjust {delta}` under a lock; timer and ± buttons send deltas; `ScoreUpdated` stays leading | Needed first: `player.js` now PUTs absolute scores every second and could overwrite awarded points. `PUT score` stays for compatibility | clamp 0–1000, Finale refuses an increase, concurrent adjusts | ✅ 2026-12-26 |
| 15b | **Auto-score** in `marktile` / `correct`: 3-6-9 +10 on questions 3/6/9/12/15, Open Deur +20, Puzzel +30, Ingelijst +15 for the candidate at that moment; Finale only the existing −20 for the opponent. Award **before** the roles move / next starter is chosen. Scoring value shown on the scoreboard. ± buttons on the phones follow the round value (3-6-9 ±10, OD ±20, Puzzel ±30, Ingelijst ±15, Finale −20 only) | Idempotent per tile in all rounds; request carries `questionIndex`, stale → 409 | points per round/question, double tap, next starter sees new scores | ✅ 2026-12-26 |
| 15c | **Score correction**: tap a score tile on the scoreboard → dialog with the new score → OK | Host machine only (same check as question admin, else 403). May raise a score in the Finale; 0 for a finalist asks extra confirmation (ends the game) | host-only guard, limits, 0 in Finale | ✅ 2026-12-26 |
| 15d | **Review step** after every closed question, **including 3-6-9** (there only when nobody answered: before the quizmaster's own attempt and after it fails; changed after the play test 2026-12-27): scoreboard shows the remaining answers; button **"Volgende vraag"** on the scoreboard **and** the quizmaster's phone. The quizmaster may still mark a forgotten answer (points for the last candidate). Answers leave the screen when the next question starts | Server state + `POST rounds/continue`; `nextturn`/`nextquestion` → 409 while closed. Last question of a round: answers shown with the start-next-round button. Game end: remaining answers on the end screen. Physical cards: no review step | no answers before closing, double tap on the button, late mark, last question of round and game. Existing round tests get an extra "continue" step; their turn/starter assertions stay | ✅ 2026-12-26 |
| 15e | **Candidate buttons**: one button **Start** → **Stop** → **Klaar**; smaller **Hervatten** under it while stopped. No Hervatten in the Finale. The candidate stays active until Klaar. Short lock after a label change against double taps. Irrelevant buttons hidden | In the Finale, Klaar (not Stop) passes the turn. Pass without answering = Start, Stop, Klaar | browser check per round and role; docs, Postman | ✅ 2026-12-26 (labels: "Volgende speler" instead of Klaar) |

---

### Phase 15 extension — round selection (#34) and Collectief Geheugen (#32), approved 2026-12-27

Choices: the new round only with internal questions; the story is hidden at the first Start (back in the review step); ± buttons step with the value of the next correct answer; review step after every story.

| # | Step | Status |
|---|---|---|
| 15f | Round selection on the server | ✅ 2026-12-27 |
| 15g | Round selection in the lobby | ✅ 2026-12-27 |
| 15h | Trial batch of 5 stories + format and validator | ✅ approved 2026-12-27 with a closing question "Wat weet je van …?" per story |
| 15i | Round and scoring on the server | ✅ 2026-12-27 |
| 15j | Screens, question admin, docs, Postman | ✅ 2026-12-27 |
| 15k | The other 55 stories (subagents per topic group, separate reviewer, web fact-check) | ✅ 2026-12-27: 60 stories, reviewed and web-checked; waiting for the developer's review |

---

## Phase 14 — 3-6-9 rules fix (quizmaster fixed per question + bonus question) ✅ Implemented 2026-12-07 (R1–R7, 119 tests green), released in v0.7.0, play-tested OK 2026-12-26 (5 players)

Source: the printed game rules (round 1, "3-6-9"), supplied by the developer after a play-test. Play-test finding: with 4 players and everybody wrong on question 3, the first quizmaster ends up answering his own question with the answer already seen.

Rules (as read from the rulebook):
1. The quizmaster is fixed for the whole question; on ✗ only the turn moves to the left neighbour. The quizmaster changes only when a new question starts.
2. The quizmaster never answers his own question: n−1 attempts (candidates go left, quizmaster skipped).
3. ✓: the pion advances; the player who answered correctly gets the next question, read by his right neighbour (the new quizmaster).
4. Everybody wrong: the turn moves one place left (start +1, previous start becomes quizmaster); the pion advances.
5. Rulebook: on scoring questions (3, 6, 9, 12, 15) the quizmaster gets one chance on a new question, read by his right neighbour. **Developer decision 2026-12-06:** this is not a bonus; it is simply the quizmaster's own (n-th) attempt, equal to the other players, on **every** question. The question is different (read by the quizmaster's right neighbour), the question index/tile does not change: ✓ marks the tile (showing the answer of the question that was answered), ✗ leaves it empty (it was the last attempt).

After the quizmaster's attempt: ✓ → the quizmaster is candidate for the next question, his right neighbour is the new quizmaster. ✗ → the quizmaster stays, the turn moves one place on (the player left of the quizmaster = the player who started the question; invariant "quizmaster sits right of the candidate" holds) — pending confirmation.

Current code deviations: quizmaster moves with every ✗ (`NextTurnRound369`, lockstep); n attempts but all on the same question, so the first quizmaster answers last having seen the answer; no separate question for the quizmaster's attempt.

| # | Step | Notes | Status |
|---|---|---|---|
| R1 | `NextTurnRound369`: quizmaster stays fixed during the question, candidate skips the quizmaster, n−1 attempts | `RoundContext`: attempts counter against n−1 | ✅ |
| R2 | Quizmaster attempt (n-th attempt, every question): candidate = quizmaster, quizmaster = his right neighbour, a **new question is drawn** and replaces `ctx.Question`; question index unchanged | context flag (`QuizmasterAttempt`), payload + hub event | ✅ |
| R3 | Quizmaster ✓ marks the tile (revealed answer = answer of the drawn question), next question starts with the quizmaster as candidate; ✗ leaves the tile empty, next question: candidate = left neighbour of the quizmaster, quizmaster unchanged | to be confirmed (see below) | ✅ |
| R4 | Question pool: worst case 15 + 15 draws per game; lobby `needed` stays 15 (informational); a draw never blocks (pool exhausted → existing reset logic, never the same question twice in a game) | | ✅ |
| R5 | Scoreboard + `player.js`: show who is candidate / quizmaster during the quizmaster's attempt; the question text switches to the drawn question; the quizmaster panel (right neighbour) shows the answer | | ✅ |
| R6 | Tests: 4 players all wrong on Q3 (three attempts, then the quizmaster's attempt on another question, tile empty, next start), quizmaster ✓ (tile marked with the drawn answer, quizmaster becomes candidate), ✓ by the second/third candidate (new quizmaster = right neighbour), 3 players, no question twice | `RoundService` unit tests | ✅ |
| R7 | Docs: CLAUDE.md round section, README, SETUP | | ✅ |

Confirmed 2026-12-07: after a failed quizmaster attempt the next question starts with the player left of the quizmaster (the previous starter); the quizmaster stays.

---

## Phase 13 — Topic weighting and topics on import ✅ Implemented 2026-12-04 (T1–T6), committed, release v0.6.0 pending

Goal: a game does not draw the same topic twice in a round while the pool allows it, and imported questions can carry topics.

| # | Step | Notes |
|---|------|-------|
| T1 | **Import topics**: non-Puzzel keeps the optional last column `topics`; Puzzel gets optional `topics1,topics2,topics3` (one cell per group, `a;b`). The import also accepts a second file in the sidecar format (`questionText,topics` / `questionText,group,topics`, as ChatGPT generated it), merged on question text (Puzzel: + group). Unknown topic = error; sidecar line without a matching question = warning; questions without topics are imported ("N without topics, neutral in the weighting"). `CommitImport` now stores the topics (it dropped them before). Export writes the topic column(s) too | Admin page: two file pickers (or one multi-select); `POST import` accepts JSON `{csv, topics}` besides plain text ✅ Done 2026-12-04 |
| T2 | **Built-in topics loaded**: the seed `*.topics.csv` files are copied next to the exe and read at load time (key by question text; Puzzel by text + keyword); `topics.json` overrides win | `csproj` no longer excludes `*.topics.csv` ✅ Done 2026-12-04 |
| T3 | **Weighted draw**: `Session` keeps a topic tally per round (reset at round start) and per game. `Draw` picks randomly among the free questions with the lowest sum of round counts of their topics, ties broken by game counts; questions without topics count as neutral (tie with the best). Soft preference: never blocks a draw. `GameSettings:TopicBalance` (default true) switches it off | `IQuestionSource.Draw(round, asked, tally)` ✅ Done 2026-12-04 |
| T4 | **Admin overview**: per round, number of active questions per topic and without topic | computed in `admin-questions.js` ✅ Done 2026-12-04 |
| T5 | Tests, docs (README, SETUP, FORMAT.md incl. prompts with the 16 topics and the Puzzel columns, CLAUDE.md, Postman), checker `validate_questions.py --check` with the same formats | ✅ Done 2026-12-04 |
| T6 | **Re-tag with `cultuur`** (separate data change, after T1–T5): a reviewer pass over the ~300 built-in questions proposes `cultuur` where it fits (definition in `questions/README.md`); the developer reviews the diff before it is merged | ✅ Done 2026-12-04: 22 `cultuur` tags added (3-6-9 7, Open Deur 3, Ingelijst 1, Finale 5, Puzzel 6 groups) + 7 tag fixes (Atomium, G4, Guggenheim, Mount Rushmore, set, schaal, Puzzel 9 Wijn); reviewed by the developer |

---

## Phase 12b — Single-question entry/edit, admin conveniences 🔨 Implemented 2026-12-03 (E1–E7, browser-checked locally; not yet released) — release target v0.5.0

Decisions (developer, 2026-12-03): **no database** (CSV is the store; the optional "Phase 13 database" is dropped now that macOS builds exist); **no code signing** (must stay free); admin link on the front page needs no protection; topic weighting follows as Phase 13.

Design: a form in the existing admin page (`/admin/questions.html`), fields depend on the round type; live validation with the same rules as the import; user questions are stored as plain CSV in the data dir (no second storage format).

| # | Step | Notes |
|---|------|-------|
| E1 | **Link to the admin page** in the lobby footer (next to *Serverstatus*), shown always, not protected (the API stays host-only; from another device the page shows its "open on the host" notice) | Lobby is the front page (`index.html` redirects to it) | ✅ Done 2026-12-03 |
| E2 | **Reset "used" from the admin page**: per round and for all rounds, with confirmation, no lobby needed. Per-round reset is new on `IQuestionSource` (`ResetUsed(round?)`) + `POST /api/questions/bank/{round}/reset-used` (host only); the existing `POST /api/questions/reset` keeps working | Admin summary line refreshes after reset | ✅ Done 2026-12-03 |
| E3 | **Single-question API** (host only): `POST /api/questions/bank/{round}` (create), `PUT /api/questions/bank/{round}/{key}` (replace), `DELETE /api/questions/bank/{round}/{key}` (user questions only), `POST /api/questions/bank/{round}/validate` (single row → `RowReport`, the edited question excluded from the duplicate check). Body = JSON `{ fields: [...], topics: [...] }` in column order | Reuses `QuestionValidator.Validate` (one-row CSV) | ✅ Done 2026-12-03 |
| E4 | **Storage**: new questions append to `<data dir>/questions/<round>_manual.csv`; editing a user question rewrites its row in its own file (atomic temp + move); deleting removes the row; the optional `topics` column is kept in user files (Puzzel: per-group topics in a separate `<file>.topics.csv`, same format as the seed). `QuestionListItem` gains the file name and `Topics`. A changed question gets a new key, so its "used" mark disappears | Puzzel numbering: next free number; editing keeps its number | ✅ Done 2026-12-03 |
| E5 | **Editing a built-in question** = create a modified copy in `_manual.csv` + disable the original (so updates never overwrite it and it can be undone by deleting the copy and enabling the original). The form says so | Seed files stay read-only | ✅ Done 2026-12-03 |
| E6 | **Form UI** (admin page): *Nieuwe vraag* / *Bewerk* / *Verwijder* (confirm); fields per round (3-6-9 1 answer; Open Deur 4; Finale 5; Ingelijst 10 + *Sorteer alfabetisch*; Puzzel 3 × keyword + 4 concepts); live validation (errors block saving, near-duplicates warn); optional topic checkboxes (16 topics; Puzzel per group) | Dutch UI, same look as the rest | ✅ Done 2026-12-03 |
| E7 | Tests (single-row validate incl. self-exclusion, create/edit/delete round trip + restart, built-in edit copy + disable, topics persisted, per-round reset, host-only guard), Postman, README/SETUP/FORMAT.md (the topics column in user files), check Windows + macOS, release | | ✅ Done 2026-12-03 |

Open for later (not in 12b): **Phase 13 — topic weighting**: use the `topics` tags so a game does not draw the same topic twice in a round (balance per round); needs topics on all questions, which the seed already has and E6 makes possible for new ones. Also part of Phase 13: review and re-tag the existing questions with the new topic `cultuur` (added in 12b, 16 topics; no question carries it yet).

---

## Phase 11b — Don't repeat questions across restarts ✅ Released as v0.3.1 (2026-12-01)

Goal: consecutive games never start with questions you have already had, also after a server restart or reinstall, without a database. Builds on `CsvQuestionSource` (Phase 11a); no new packages.

| # | Step | Notes |
|---|------|-------|
| N1 | **Data directory** `GameSettings:DataPath`. Default: Windows `%ProgramData%\SlimsteMensTimer`, macOS/Linux `~/Library/Application Support/SlimsteMensTimer (macOS; ~/.local/share on Linux)` (`Environment.SpecialFolder.LocalApplicationData`). Created on demand; if it cannot be written the server logs a warning and keeps working in memory only | Must be outside the install folder (Program Files is read-only for normal use; the Windows service runs as LocalSystem, so ProgramData works). Installer/uninstaller leave the folder alone. Foundation for Phase 12 |
| N2 | **`used.json`**: `{ "<round>": { "<question key>": "<last used, UTC>" } }`. Question key = stable hash of round + text + answers (so editing the CSVs does not mix questions up; Puzzel text "Puzzel N" alone is not unique enough). Load at startup, drop keys of questions that no longer exist; save after each draw (write temp file + rename); a corrupt/missing file = start empty | Keeps the "last used" timestamp so Phase 12 can apply the original "unless older than a year" idea |
| N3 | **No repeats inside one game when the pool wraps.** Today an exhausted pool clears the used-set, so the question just asked could come straight back. Draw takes the session's own asked-set into account (`Session.AskedKeys`); only if even that leaves nothing, repeat | Practically only relevant for small pools (Finale is unlimited) |
| N4 | **Lobby pool status.** `GET /api/questions/status` (counts per round: total, still unused, needed per game: 3-6-9 15, Open Deur/Puzzel/Ingelijst = number of players, Finale at least 5) and a hint under the "Vragen" switch when a round has fewer unused questions than needed ("Open Deur: nog 3 nieuwe vragen — daarna herhalingen") | Information only, never blocks the start |
| N5 | **Reset button** (host only, localhost-only check): `POST /api/questions/reset` clears `used.json`; lobby link "Gebruikte vragen wissen" | Only when asked to start over |
| N6 | Tests (key stability, load/save, corrupt file, per-session asked-set, pool-needed calculation), Postman, docs (README/SETUP: where the data lives, how to reset), release | xUnit; check the Windows service can write to ProgramData; mac smoke test unchanged |

Decisions (developer, 2026-12-01): small phase, released as patch **v0.3.1** (v0.4.0 is reserved for Phase 12); the pool-status hint is shown in the lobby only. Order of work: N1 → N6, then release. Question-format documentation and duplicate detection are **not** part of this phase: there are no user-supplied question lists yet, so they belong to Phase 12.

---

## Phase 12 — Question management (admin UI, import, edit) 🔨 Implemented 2026-12-02 (P1–P6, P8 docs/tests) — release target v0.4.0

Replaces the original "Phase 11b — Puzzle-card Database" (SQLite, 9 steps; kept in `PLAN_item1_puzzle_database.md` for reference, now **superseded**). The original plan's open corrections are resolved: the wrongly ticked success criteria are gone with the rewrite; the 9N-vs-9 threshold disappeared with lazy drawing (11a); Finale draws a question per question without limit; the CSV examples are replaced by the real seed files; the server test project exists.

### Storage decision — is SQLite still the right choice?

New facts since the original plan: (1) the product now ships for **Windows and macOS** (osx-x64, osx-arm64) and possibly Linux; (2) the question bank is **small** (about 290 now, a few thousand at most) and **document-shaped** (arrays of answers/concepts); (3) a CSV pipeline, validator and seed files already exist and are human-editable; (4) a single host edits, no concurrent users.

| Option | For | Against |
|--------|-----|---------|
| **A. CSV files stay the store** (built-in `questions/seed/` read-only + user questions/overrides as CSV in the data dir; `used.json` from 11b for usage) | No new package, no native code; identical on Windows/macOS; Excel/git friendly; the validator rules port 1:1; backup = copy a folder; fits `IQuestionSource` | No ad-hoc queries; rewriting a CSV per edit (fine at this size); needs own ids (content hash) |
| **B. SQLite** (`Microsoft.Data.Sqlite`, no EF) | Standard, queryable, transactions | **Native library per platform** (win-x64, osx-x64, osx-arm64): single-file publish leaves it next to the exe, macOS needs the dylib signed too, CI/installer/smoke tests grow; EF Core + migrations would be heavy for about 1000 rows; data no longer human-editable |
| **C. LiteDB** | Pure managed, one file, documents fit | New dependency with slow maintenance; not human-editable; little gain over A at this size |

**Recommendation: A.** SQLite was a good default for a Windows-only server; with a Mac build and such a small, document-shaped data set its main cost (native binaries per platform) outweighs the benefit. `IQuestionSource` stays the seam: if the bank ever outgrows files (tens of thousands of questions, several editors) a `SqliteQuestionSource` can replace it without touching the game logic. **A database is therefore better treated as an optional later phase (13), not as part of this one.** Adding any package needs the developer's explicit permission.

### Steps (proposal)

| # | Step | Notes |
|---|------|-------|
| P1 | **Question format documentation** `questions/FORMAT.md` (English, own file in the repo; linked from `README.md` and `questions/README.md`). Contents: (1) general CSV rules (UTF-8 without BOM, comma separated, RFC 4180 quoting, exact header row, no empty fields, no leading/trailing or double spaces, ` / ` for accepted alternatives, one question per row); (2) **one section per round type with a column table** (name, meaning, example, rules) and a real example row: 3-6-9 `questionText,correctAnswer`; Open Deur `questionText,answer1..answer4`; Puzzel `questionText` = "Puzzel N" (continuous numbering) + 3 groups of `answerG,conceptG-1..4` (12 concepts unique over the whole file/bank, the sought word must not be part of a concept — show only the rest, e.g. klier/pad for "Schild"; grid order is shuffled by the server); Ingelijst `questionText,answer1..answer10` (exactly 10, alphabetical, exclusions stated in the question text); Finale `questionText,answer1..answer5`; (3) the optional topic file / `topics` column (the 15 topics with definitions, balancing targets); (4) the house style rules already decided (own original questions, never copied from the physical cards; general knowledge in the broadest sense; no time-bound facts; facts must be checkable); (5) the duplicate rules of P2 and how to validate; (6) **example prompts** for Claude or other AI models: a generation prompt with placeholders (`{ROUND}`, `{COUNT}`, `{TOPICS}`, the exact header, the rules above, "output only the CSV, no commentary") for each round type, plus a second *review prompt* (fact-check, duplicate and style pass) and a warning that AI output must be fact-checked before use | Documentation only; the examples use rows from the existing seed files. Written first so the rules are defined once and the validator/import follow them | ✅ Done 2026-12-02 (`questions/FORMAT.md`) |
| P2 | **Duplicate detection for newly supplied CSV files** — extend `questions/validate_questions.py` with `--check <file> [--round <name>]`: validates the new file's format and reports duplicates **inside the new file** and **against the existing bank** (`questions/seed/*.csv`), per row with the matching existing question. Rules (documented in `FORMAT.md`): exact duplicate = same normalized `questionText` (casefold, accents/punctuation/extra spaces removed) *or* same normalized answer set (order-independent); Puzzel = same normalized `questionText` is **not** a duplicate (always "Puzzel N") — compare keywords and concepts instead (any shared concept or keyword is an error, as today); *near-duplicate* warning = at least 70% overlap of the normalized answers (list rounds) or the same normalized answer with at least 60% shared question words (3-6-9). Exit code 1 on exact duplicates, warnings do not fail. Tested with small fixture files; no new packages (Python 3 standard library) | Simple on purpose. The same rules are ported to C# in P4 as the import dry-run, so the host does not need Python | ✅ Done 2026-12-02 (`validate_questions.py --check`) |
| P3 | `QuestionStore`: built-in seed (read-only) + user CSVs in `<DataPath>/questions/`; stable id = content hash; built-in questions can be *disabled* (`disabled.json`) but not deleted; implements `IQuestionSource` | Uses the data dir from 11b N1 | ✅ Done 2026-12-02 |
| P4 | Validation + import service in C# (port of `validate_questions.py` and of the P2 duplicate rules: column counts, whitespace, Ingelijst exactly 10 answers + alphabetical, Puzzel 3x4 unique concepts and *sought word not part of a concept*, duplicates and near-duplicates against the bank and within the file) with a **dry-run** report per row | Original rule kept: invalid rows skipped and reported, never half-imported | ✅ Done 2026-12-02 |
| P5 | REST: list/filter per round, create/update/disable, import (dry-run + commit), export CSV, stats | Localhost-only for writes (`RemoteIpAddress` is loopback), same as the reset endpoint | ✅ Done 2026-12-02 (create/edit of single questions not built; import + disable + export cover it) |
| P6 | Admin page `/admin/questions.html` (list per round, edit form per question type, import with report, export; link to `FORMAT.md`) | Same look as lobby; Dutch UI | ✅ Done 2026-12-02 (create/edit of single questions not built; import + disable + export cover it) |
| P7 | Optional: use the topic tags (`*.topics.csv`) so a game does not draw the same topic twice in a round | Only if wanted; tags would live in the user CSV format |
| P8 | Tests (store, import validation, duplicate rules, disable), Postman, docs, check Windows + macOS packages (data dir, permissions), release | |

Decisions (developer, 2026-12-01): storage option A (CSV files; a database only as optional Phase 13), user questions use the same CSV format as the seed (one extra optional column `topics`), localhost-only admin page is enough. The import format and duplicate rules are the ones documented in `questions/FORMAT.md` (P1/P2).

---

## Phase 10c — Round logic rework (OpenDeur / Puzzel / Ingelijst) ✅ Complete (implemented 2026-11-30, verified in play-tests by the developer)

Agreed rules (developer): N questions for N players; every player is quizmaster once; the first candidate of each question is the lowest-scoring player who has not yet started a question (re-evaluated per question, seat order breaks ties); quizmaster = seat before that candidate; candidates follow seat order; tiles persist within a question; a question ends when all answers are marked, by the last candidate's Klaar, or the quizmaster's manual Volgende; round ends after question N.

| # | Description | Status |
|---|-------------|--------|
| R1 | `RoundContext.CandidateOrder` + `RoundComplete`; shared algorithm in `RoundService` (`StartQuestion`, `EndQuestion`, `NextTurnQuestionRound`) | ✅ Done |
| R2 | `RoundController`: nextturn/nextquestion broadcast `RoundChanged` for the three rounds; 409 on Ingelijst removed; `nextquizmaster` removed; shared `BuildRoundPayload` | ✅ Done |
| R3 | Player page: Klaar back for Ingelijst candidate; Volgende panel for quizmaster in all three rounds; `roundComplete` → no role. Scoreboard: Volgende in all three rounds, "afgelopen" header | ✅ Done |
| R4 | xUnit project `SlimsteMensTimerServer.Tests` (23 tests, all green) | ✅ Done |
| R5 | Browser smoke test of OpenDeur / Puzzel / Ingelijst | ✅ Done (play-tests; start-player fix in v0.2.0) |

### Phase 10c-2 — Finale rules ✅ Complete (implemented 2026-12-01, Finale and 3-6-9 blue outline seen in play-tests)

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

## Phase 11a — Questions in play: MVP straight from the CSVs ✅ Released in v0.2.0 (fixes v0.2.1); macOS build v0.3.0

Developer decision (2026-12-01): first make the game actually *ask* questions; persistence (Phase 11b) and admin/import (Phase 12) come later. Questions are read from `questions/seed/*.csv`.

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
| M6 | Docs (CLAUDE.md REST list, SETUP/RELEASING if installer layout changes), browser test by developer | ✅ Done (play-tests) |

Added by developer (2026-12-01):
- **M0 — Question-mode switch in the lobby.** `Session.QuestionMode` = `PhysicalCards` (current behaviour, default) | `Internal`. Chosen in the lobby before the game starts, applies to the whole game; `PUT /api/sessions/{id}/questionmode` (Lobby state only, else 409), included in `GET session`, `SessionChanged`-style broadcast so the lobby stays in sync. `PhysicalCards`: everything works exactly as today (numbered tiles, no questions, no `answers` endpoint). `Internal`: M2–M4 behaviour. The switch is disabled (with a hint) when the question files cannot be loaded. Tests: mode default, 409 after start, payload/behaviour per mode; Postman request.
- **Fresh set every game (no persistence needed).** Draws are random; in addition `CsvQuestionSource` keeps one **server-wide, in-memory** used-set per round type (not per session): it draws unused questions first and only resets a round's set when the pool is exhausted. Consecutive games on the same server run therefore get different questions (3-6-9 120, so ~13 games before a repeat), and after a server restart the order is random anyway. Not covered: after a restart the same question may reappear in the very next game (chance small); a `used.json` file could remove that — left to Phase 11b.

Out of scope for 11a: persistence of used questions across sessions, lobby pool warning (→ Phase 11b), admin UI and import (→ Phase 12).

Open point for the developer: Puzzel — when a keyword is marked correct, should its 4 concepts also be highlighted/greyed in the 12-concept grid on the scoreboard? (default proposed: yes, simple highlight).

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
