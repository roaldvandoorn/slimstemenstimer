**Findings**
- **[P1] Ingelijst turns never advance.** `RoundService.NextTurn` only switches on `Round369`, `OpenDeur`, `Puzzel`, and `Finale` (`Services/RoundService.cs:111`), yet the player UI always calls `/api/sessions/{id}/rounds/nextturn` (see `wwwroot/js/player.js:375`) whenever “Klaar” is pressed, including during Ingelijst. Because the switch has no `RoundState.Ingelijst` branch, those requests return without mutating `CandidateId`/`QuizmasterId`, so the “Klaar” button sits idle and the Ingelijst round never progresses.
- **[P2] SetPlayerOrder can drop players.** The validation in `SetPlayerOrder` (`Controllers/SessionsController.cs:69`) only checks that `request.Order` has the same length as the player set and that every entry is a known ID. Nothing prevents duplicates, so a payload like `[p1, p1, p2]` would pass even though `p3` is missing, leaving some players permanently out of the rotation and others duplicated in the list.

**Recommendations**
1. Add an `Ingelijst` arm to `RoundService.NextTurn` (or delegate to the `NextQuizmaster` logic) so that the “Klaar” button drives candidate/quizmaster rotation for that round and the API returns a success flag when the turn actually changed.
2. Tighten `SetPlayerOrder` validation to require a permutation—e.g., assert `request.Order.Distinct().Count() == validIds.Count` and `request.Order.All(validIds.Contains)` or compare the two sets—before mutating `session.PlayerOrder`, so duplicates/missing IDs are rejected outright.

Tests were not run (review-only). No files were modified per the request.