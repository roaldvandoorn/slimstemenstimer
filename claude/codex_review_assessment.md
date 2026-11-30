# Codex Code Review — Assessment & Fix Plan

> **Status (2026-11-30): APPLIED** in Phase 10b — see `PROGRESS.md`.
> Deviation: in Step 1 only Klaar was hidden for the Ingelijst candidate; Start/Stop was kept (the candidate's clock
> runs in Ingelijst in the real game). Step 3 keeps the count check alongside `SetEquals`, because `SetEquals` alone
> accepts duplicate payloads like `[p1,p1,p2,p3]` for 3 players.

## Context

Codex performed a review-only audit of the ASP.NET Core server and browser client. It identified two bugs. This plan assesses each finding (rebuttal or admission) and proposes fixes.

---

## Finding [P1] — Ingelijst turns never advance

**Codex claim:** `RoundService.NextTurn` has no `Ingelijst` branch, so pressing "Klaar" during Ingelijst silently does nothing.

**Assessment: ADMITTED — but the fix location differs from Codex's recommendation.**

The bug is real. During Ingelijst, a candidate IS assigned (`InitialiseStandardRound` calls `SetLowestScoreCandidateAndQuizmaster`). In `player.js` `setRole`, the candidate branch enables Klaar for any non-Round369 round:

```javascript
case 'candidate':
    if (currentRound !== 'Round369') {   // Ingelijst passes this check
        startEn = true;
        klaarEn = true;  // Klaar IS shown and enabled
    }
```

The candidate sees the Klaar button, presses it, the server's `RoundService.NextTurn` switch falls through to `_ => false`, and nothing changes.

**Why Codex's server-side fix is wrong:** Ingelijst uses a completely different progression mechanism — `nextquizmaster` — which advances the *quizmaster* slot while keeping the candidate the same. There is no concept of "candidate's turn ends" in Ingelijst; the quizmaster drives progression via "Volgende". Wiring `nextturn` to also call `NextQuizmaster` would create two ways to advance and cause confusion.

**Correct fix:** Two-part:
1. **Client (player.js):** Exclude Ingelijst from the candidate's Klaar/Start logic — the candidate has no active role during Ingelijst.
2. **Server (RoundController):** Return `409 Conflict` when `nextturn` is called during Ingelijst, so any future client bug gives an explicit error instead of silently doing nothing.

---

## Finding [P2] — SetPlayerOrder allows duplicate IDs

**Codex claim:** Validation in `SessionsController.SetPlayerOrder` checks length and that all IDs are known, but does not reject duplicates. A payload like `[p1, p1, p2]` passes if there are 3 players, leaving `p3` permanently excluded.

**Assessment: ADMITTED — straightforward defensive fix.**

Current validation (`Controllers/SessionsController.cs`):
```csharp
request.Order.Count == validIds.Count &&
request.Order.All(validIds.Contains)
```

A payload of `[p1, p1, p2]` where `validIds = {p1, p2, p3}` has count 3 == 3 and all IDs are valid — it passes. `p3` disappears from rotation permanently.

**Fix:** Replace the two-condition check with a set-equality check, which implicitly handles duplicates, missing IDs, and unknown IDs in one expression:

```csharp
new HashSet<string>(request.Order).SetEquals(validIds)
```

---

## Files to Modify

| File | Change |
|------|--------|
| `wwwroot/js/player.js` | In `setRole` candidate branch: add `&& currentRound !== 'Ingelijst'` guard so candidate gets no Klaar/Start during Ingelijst |
| `Controllers/RoundController.cs` | In `NextTurn` action: add early `if (session.Round.Round == RoundState.Ingelijst) return Conflict(...)` before calling `_rounds.NextTurn` |
| `Controllers/SessionsController.cs` | In `SetPlayerOrder`: replace current length+contains check with `new HashSet<string>(request.Order).SetEquals(validIds)` |

---

## Implementation Steps

### Step 1 — player.js: hide Klaar and Start from Ingelijst candidates

In `setRole` (`wwwroot/js/player.js`), change:
```javascript
case 'candidate':
    if (currentRound !== 'Round369') {
        startEn = true;
        klaarEn = true;
    }
    break;
```
to:
```javascript
case 'candidate':
    if (currentRound !== 'Round369' && currentRound !== 'Ingelijst') {
        startEn = true;
        klaarEn = true;
    }
    break;
```

### Step 2 — RoundController: guard nextturn against Ingelijst

In `NextTurn` (`Controllers/RoundController.cs`), add after the Active-state check:
```csharp
if (session.Round.Round == RoundState.Ingelijst)
    return Conflict(new { error = "nextturn is not valid during Ingelijst. Use nextquizmaster." });
```

### Step 3 — SessionsController: fix SetPlayerOrder duplicate check

In `SetPlayerOrder` (`Controllers/SessionsController.cs`), replace:
```csharp
if (request.Order.Count != validIds.Count || !request.Order.All(validIds.Contains))
    return BadRequest(...);
```
with:
```csharp
if (!new HashSet<string>(request.Order).SetEquals(validIds))
    return BadRequest(new { error = "Order must be a permutation of the current player IDs." });
```

---

## Verification

1. **P1 client fix:** Start a session, begin Ingelijst. Confirm the candidate player sees no Klaar button and no Start/Stop timer. Confirm the quizmaster sees the Ingelijst tile grid and Volgende button. Confirm Volgende still advances the quizmaster correctly.
2. **P1 server fix:** POST to `/api/sessions/{id}/rounds/nextturn` while in Ingelijst → expect `409 Conflict` with the error message.
3. **P2 fix:** POST to `/api/sessions/{id}/setplayerorder` (or equivalent) with a payload containing duplicate IDs → expect `400 Bad Request`. POST with a valid permutation → expect `200 OK`.
