# Analysis — play-test items #23–#25 (2026-12-26)

Status: decisions taken (developer, 2026-12-26); plan = Phase 15 in `PLAN.md`. No code changed yet.
Constraint: turn passing, end of a question and end of a round stay as they are.

## #23 — when answers disappear (v0.7.0)

| Round | Trigger | Event(s) | Scoreboard | Quizmaster phone |
|---|---|---|---|---|
| 3-6-9 | ✓ | TileMarked, TurnAdvanced, QuestionAdvanced | answer is **never** shown (`renderRound369Tiles` draws numbers only) | gone at once |
| 3-6-9 | last candidate ✗, or quizmaster attempt ✗ | TurnAdvanced, QuestionAdvanced | question replaced, answer never shown | gone / replaced |
| OD / Puzzel / Ingelijst | last tile marked | TileMarked, then RoundChanged | **last answer practically invisible** | gone |
| same | last Klaar / Volgende | RoundChanged | tiles reset, unfound answers never shown | gone |
| same, last question of round | any of the above | RoundChanged (`roundComplete`) | tiles stay, question text hidden | gone |
| Finale | 5th answer, or second finalist stops | RoundChanged | tiles reset | replaced |
| Finale | finalist at 0 | ScoreUpdated, GameEnded | everything hidden | game over |

Cause: the server closes a question and opens the next one in the same request.

Chosen: **review step** (developer's proposal) instead of a "previous question" recap: a moment to talk about the answers, and nothing distracting next to the new question. Cost: one tap per question, a new server state, round tests need a "continue" step. Invariant change: answers become public once a question is closed, never before.

## #24 — candidate buttons (v0.7.0)

Start/Stop and Klaar are visible together in OD/Puzzel/Ingelijst; "⏸ Stop" means pause there but ends the turn in the Finale.

Chosen: Start → Stop → Klaar on one button, smaller Hervatten under it, none in the Finale (it would give free thinking time). The server already moves the turn only on Klaar in the question rounds; in the Finale the client must stop calling `nextturn` on Stop.

## #25 — auto-score

- Server-side, for `CandidateId` at the moment of marking, before the roles move; `StartQuestion` then sees the new scores (rule unchanged).
- Lost-update risk: `player.js` PUTs absolute scores every second → deltas first (15a).
- Idempotent per tile; stale `questionIndex` → 409.
- A tap after a mid-question Klaar still scores for the next candidate → host correction (score tile on the scoreboard). A Finale penalty that ends the game cannot be undone.
