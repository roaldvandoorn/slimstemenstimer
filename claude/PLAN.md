# De Slimste Mens Timer — Plan

## Status: Phase 11 — Puzzle-card Database (in prep)

---

## Phase 11 — Puzzle-card Database 🔨 In Preparation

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
