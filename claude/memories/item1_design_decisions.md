---
name: item1-puzzle-database-design
description: Item #1 question database design decisions and constraints
metadata:
  type: project
---

# Item #1: Puzzle-card Database — Design Decisions

**Date:** 2026-08-30  
**Status:** Plan written, awaiting implementation approval

## Question Structure (Per Round Type)

Discovery established that question formats are NOT uniform. Each round has distinct structure:

| Round | Questions per Session | Answer Structure | Points | Notes |
|-------|------------------------|-------------------|--------|-------|
| **Round369** | 9N (N = candidates) | 1 correct answer (string) | +20 (questions 3/6/9 only) | Mondeling; quizmaster marks ✓/✗; round-robin within ronde |
| **OpenDeur** | N | 4 correct answers (array) | +40 per answer | Mondeling; quizmaster marks each good answer; timer running; can repeat question round-robin until all candidates tried or all 4 answers given |
| **Puzzel** | N | 3 answers + 4 concepts each | +40 per answer | Grid UI (3x4 = 12 concepts); quizmaster marks answer → concepts auto-marked; round-robin same grid until all tried or all 3 answers |
| **Ingelijst** | N | 10 correct answers (array) | +20 per answer | Mondeling; timer running; round-robin until all tried or all 10 answers |
| **Finale** | ??? | 5 correct answers (array) | -20 opponent | Top 2 finalists only; alternating; ends when opponent reaches 0 |

**Key insight:** Questions are **open** (mondeling), not multiple-choice. Quizmaster sees all correct answers and marks which one(s) the candidate said.

## Storage & Access Control

- **SQLite embedded** (locally installed, not cloud)
- **Initial state:** Empty `.db` bundled; host fills via web admin UI
- **Admin access:** Localhost-only (`/admin/questions`); host is sole editor
- **No metadata:** No difficulty, category, author tags — random question order only
- **No initial seeding:** Waiting for physical card digitization (future phase)

## Deduplication & "No Repeat" Heuristic

- **Dedup on import:** Same questionText + roundType = update if answers differ, else skip
- **Repeat prevention:** Don't use question if others available in pool, unless >1 year since LastUsedAt
- **Pool tracking:** Per-session `QuestionUsage` table logs which questions used
- **Exhaustion:** If pool depleted, repeat anyway (no error)
- **Reset:** Manual only — "Reset all usage" button in admin UI (no scheduled reset)

## Display & UI Integration

- **Round369 (candidate view):** Question text only
- **Round369 (quizmaster view):** Question + correct answer
- **OpenDeur/Ingelijst:** All see question; quizmaster sees all answers
- **Puzzel:** Quizmaster sees 3 answer texts + sees grid (concepts displayed, not pre-mapped UI)
- **Finale:** All see question; quizmaster sees all 5 answers

Questions broadcast via SignalR `RoundChanged` event.

## Pool Warning (Embedded Mode Disable)

If `<9N` questions for Round369 (or `<N` for other rounds), warn host:
- Display banner in lobby: "Not enough questions. Physical cards recommended."
- Disable embedded mode (force physical cards if too few questions)
- Threshold: 0 questions = definite disable

## CSV Import Validation

Strict validation with row-skip on error:
- Check header columns (must match round type)
- Check column count per row
- Check non-empty questionText
- Skip invalid rows, report errors in ImportResult
- Dedup by questionText (same text + different answers = update; same text + same answers = skip)

**Out of scope for this phase:**
- CSV export/backup
- Bulk question seeding (depends on physical card digitization)

## Future Work (Out of Scope)

- **Score correction mid-game** (undo/retract answer marking)
- **CSV export**
- **Question preview/testing**
- **Difficulty rating** (not part of design)
- **Category filtering**
