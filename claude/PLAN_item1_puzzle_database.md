# De Slimste Mens Timer — Plan Item #1: Puzzle-card Database

**Status:** SUPERSEDED (2026-12-01) — see `PLAN.md`: Phase 11a (done), 11b (persist used questions) and Phase 12 (question management). The SQLite/EF Core design below is kept for reference only; storage is re-evaluated in Phase 12.  
**Branch:** `feature/puzzle-database` (create & work in this branch)

---

## Overview

Implement a question database system to display questions on-screen during gameplay, replacing the current "placeholder indicators" with actual question text and answer tracking. The system supports 5 question types (Round369, OpenDeur, Puzzel, Ingelijst, Finale), each with a different structure. Initial database is empty; the host fills it manually via web admin UI or CSV import. Questions are embedded locally (SQLite) — no central server.

---

## Constraints & Requirements

| # | Requirement | Notes |
|----|-------------|-------|
| R1 | Question types | 5 types: Round369 (1 answer), OpenDeur (4), Puzzel (3+4 concepts), Ingelijst (10), Finale (5) |
| R2 | No central database | All questions embedded via SQLite, installed with server |
| R3 | Initial state | Empty .db bundled; host fills via admin UI or CSV import |
| R4 | No metadata | No difficulty, category, or author tags — random questions only |
| R5 | No repeat heuristic | Don't repeat question if others available, unless >1 year old; manual reset only |
| R6 | Pool exhaustion | If pool depleted, repeat anyway (no error) |
| R7 | Simultaneous sessions | Two groups can receive same question in parallel |
| R8 | Offline fallback | If <N questions available, disable embedded; warn host, allow physical cards only |
| R9 | Host-only admin | Admin UI (`/admin/questions`) localhost-only; host is single editor |
| R10 | CSV validation | Strict: skip invalid rows, report errors, deduplicate (update if answers differ, else skip) |
| R11 | Score correction (future) | Out of scope for this phase; plan for later |

---

## Database Schema (SQLite)

### Questions Table (Entity Framework Core: Table-per-Hierarchy)

```sql
CREATE TABLE Questions (
  Id TEXT PRIMARY KEY,                    -- GUID
  RoundType TEXT NOT NULL,                -- Discriminator: 'Round369', 'OpenDeur', 'Puzzel', 'Ingelijst', 'Finale'
  QuestionText TEXT NOT NULL,
  CreatedAt TEXT NOT NULL,                -- ISO 8601 datetime
  LastUsedAt TEXT,                        -- ISO 8601 datetime (NULL = never used)
  UsageCount INTEGER NOT NULL DEFAULT 0,
  
  -- Round369-specific
  CorrectAnswer TEXT,                     -- Only for Round369
  
  -- OpenDeur, Ingelijst, Finale
  CorrectAnswersJson TEXT,                -- JSON array: ["answer1", "answer2", ...]
  
  -- Puzzel-specific
  ConceptsJson TEXT,                      -- JSON array: [concept1, concept2, ..., concept12]
  PuzzelAnswersJson TEXT                  -- JSON: [{text: "answer1", concepts: [...]}, ...]
);

CREATE TABLE QuestionUsage (
  Id INTEGER PRIMARY KEY AUTOINCREMENT,
  QuestionId TEXT NOT NULL,               -- FK to Questions.Id
  SessionId TEXT,                         -- FK to Sessions.Id (nullable for offline)
  UsedAt TEXT NOT NULL,                   -- ISO 8601 datetime
  DisplayOrder INTEGER,                   -- 1st question of Round369, 2nd question, etc.
  FOREIGN KEY (QuestionId) REFERENCES Questions(Id)
);
```

### EF Core Models (C#)

```csharp
public abstract class Question {
  public Guid Id { get; set; }
  public RoundType RoundType { get; set; }
  public string QuestionText { get; set; }
  public DateTime CreatedAt { get; set; }
  public DateTime? LastUsedAt { get; set; }
  public int UsageCount { get; set; }
}

public class Round369Question : Question {
  public string CorrectAnswer { get; set; }
}

public class OpenDeurQuestion : Question {
  public List<string> CorrectAnswers { get; set; } // 4 items
}

public class PuzzelQuestion : Question {
  public List<string> Concepts { get; set; }       // 12 items
  public List<PuzzelAnswer> Answers { get; set; }  // 3 items
}

public class PuzzelAnswer {
  public string Text { get; set; }
  public List<string> Concepts { get; set; }       // 4 items
}

public class IngelijstQuestion : Question {
  public List<string> CorrectAnswers { get; set; } // 10 items
}

public class FinaleQuestion : Question {
  public List<string> CorrectAnswers { get; set; } // 5 items
}

public class QuestionUsage {
  public int Id { get; set; }
  public Guid QuestionId { get; set; }
  public Guid? SessionId { get; set; }
  public DateTime UsedAt { get; set; }
  public int? DisplayOrder { get; set; }
}
```

---

## CSV Import Formats

Each round type has a specific CSV format. Headers are required.

### Round369
```
questionText,correctAnswer
"Wat is de hoofdstad van Nederland?","Amsterdam"
"Wat is 2+2?","4"
```

### OpenDeur
```
questionText,answer1,answer2,answer3,answer4
"4 werelddelen","Afrika","Azië","Europa","Amerika"
"4 Nederlandse koningen","Willem I","Willem II","Willem III","Lodewijk Napoleon"
```

### Puzzel
```
questionText,answer1,concept1-1,concept1-2,concept1-3,concept1-4,answer2,concept2-1,concept2-2,concept2-3,concept2-4,answer3,concept3-1,concept3-2,concept3-3,concept3-4
"Nederlandse regering","Kabinet","Rutte","Balkenende","Kok","Parlement","Kamer","Senaat","Kamerlid","Fractie","Koningshuis","Willem-Alexander","Beatrix","Máxima","Constantijn"
```

### Ingelijst
```
questionText,answer1,answer2,answer3,answer4,answer5,answer6,answer7,answer8,answer9,answer10
"Piet Hein schepen","Zilverbloem","Amsterdam","Lindenkaarten","Goudmunt","Robijn","Onyx","Diamant","Smaragd","Parel","Koraal"
```

### Finale
```
questionText,answer1,answer2,answer3,answer4,answer5
"De Slimste Mens presentatoren","Matthijs van Nieuwkerk","Paul de Leeuw","Bert van Leeuwen","Jeroen Pauw","Gert-Jan Segers"
```

### Validation Rules

| Rule | Action | Example |
|------|--------|---------|
| Missing header | Skip file, report error | No "questionText" column → error |
| Wrong column count | Skip row, report error | Round369 with 4 columns instead of 2 → skip row |
| Empty questionText | Skip row, report warning | "" in questionText → skip |
| Duplicate questionText | Check CorrectAnswers (if different → update; if same → skip) | "What is X?" imported twice → dedup logic |
| Wrong roundType | Report error | CSV says "OpenDeur" but has only 2 answers → error |

### Import Result
```json
{
  "successful": 10,
  "skipped": 2,
  "updated": 1,
  "errors": [
    "Row 5: Wrong column count for Round369 (expected 2, got 3)",
    "Row 8: Empty questionText"
  ]
}
```

---

## Implementation Steps

### **S1: Database Setup**
- Create SQLite file: `questions.db` (empty, no schema initially)
- Add EF Core DbContext: `QuestionDbContext` (DbSet<Question>, DbSet<QuestionUsage>)
- Create migration 001: schema from models above
- Seed: empty (host adds questions later)
- Update `Program.cs`: register DbContext with SQLite connection string

**Files:**
- `SlimsteMensTimerServer/Models/Question.cs` (all 5 derived classes)
- `SlimsteMensTimerServer/Models/QuestionUsage.cs`
- `SlimsteMensTimerServer/Data/QuestionDbContext.cs`
- `SlimsteMensTimerServer/Migrations/001_InitialCreate.cs`
- `SlimsteMensTimerServer/questions.db` (bundled empty file)

---

### **S2: Question Service (Business Logic)**

Create `QuestionService` with methods:
- `GetRandomQuestions(roundType, count, sessionId)` — fetch N random questions for a round, respecting "no repeat" heuristic; returns list in play order
- `MarkQuestionUsed(questionId, sessionId, displayOrder)` — log usage to QuestionUsage table
- `GetAllQuestions(roundType)` — fetch all (admin only)
- `CheckPoolWarning(roundType)` — return true if <N questions available for round type
- `GetPoolStats()` — return total per round, usage stats, last-used dates

**Question Fetching per Round**
- **Round369**: On round start, fetch 9N questions (N = candidate count). Store in `SessionStore.RoundQuestions` as `List<Guid>`. Advance index on each question end.
- **OpenDeur/Puzzel/Ingelijst/Finale**: On round start, fetch N questions (1 per candidate). Store order in `SessionStore.RoundQuestions`.

**Heuristic: "No repeat unless >1 year old or pool exhausted"**
```
1. Fetch all questions of type X
2. Get questions used in this session from SessionStore.RoundQuestions (by questionId)
3. Pool = all - used in this session
4. If Pool.count >= N: return N random from pool where LastUsedAt is NULL or >365 days old
5. Else if Pool.count > 0: return all Pool (randomized)
6. Else: return N random from all questions (pool exhausted, repeat)
7. Log each returned question to QuestionUsage(questionId, sessionId, usedAt, displayOrder)
```

**Files:**
- `SlimsteMensTimerServer/Services/QuestionService.cs`

---

### **S3: CSV Import Service**

Create `CsvImportService` with methods:
- `ValidateAndImportAsync(file, roundType)` — parse CSV, validate, deduplicate, insert/update
- `DetectDuplicates(questionText, roundType)` — find existing question
- `CompareAnswers(existingQuestion, newQuestion)` — check if answers differ

**Validation:**
- Parse CSV header (must match expected columns for roundType)
- For each row:
  - Check questionText not empty
  - Check correct column count
  - Validate answer count matches roundType
  - Detect duplicate (same questionText + roundType)
    - If duplicate + different answers → UPDATE
    - If duplicate + same answers → SKIP
  - If valid → INSERT or UPDATE
- Return ImportResult (successful, skipped, updated, errors)

**Files:**
- `SlimsteMensTimerServer/Services/CsvImportService.cs`

---

### **S4: API Endpoints (QuestionsController)**

New `Controllers/QuestionsController.cs`:

```csharp
[ApiController]
[Route("api/questions")]
public class QuestionsController : ControllerBase {
  
  // Public: fetch questions for a round
  [HttpGet("{roundType}/{count}")]
  public async Task<IActionResult> GetQuestions(string roundType, int count, 
    [FromQuery] Guid? sessionId) { ... }
  
  // Admin only (localhost or auth)
  [HttpPost("import")]
  public async Task<IActionResult> ImportCsv([FromForm] IFormFile file, 
    [FromForm] string roundType) { ... }
  
  [HttpGet("admin")]
  public async Task<IActionResult> ListAll([FromQuery] string? roundType = null) { ... }
  
  [HttpPost("admin")]
  public async Task<IActionResult> CreateQuestion([FromBody] CreateQuestionDto dto) { ... }
  
  [HttpPut("admin/{id}")]
  public async Task<IActionResult> UpdateQuestion(Guid id, [FromBody] UpdateQuestionDto dto) { ... }
  
  [HttpDelete("admin/{id}")]
  public async Task<IActionResult> DeleteQuestion(Guid id) { ... }
  
  [HttpPost("admin/reset-usage")]
  public async Task<IActionResult> ResetAllUsage() { ... }
  
  [HttpGet("admin/stats")]
  public async Task<IActionResult> GetStats() { ... }
}
```

**Authentication/Authorization:**
- `GET /api/questions/{roundType}/{count}` — public (all clients)
- `POST/PUT/DELETE /api/questions/admin/*` — localhost only (middleware: reject if not 127.0.0.1)

**Files:**
- `SlimsteMensTimerServer/Controllers/QuestionsController.cs`
- `SlimsteMensTimerServer/Dtos/CreateQuestionDto.cs`
- `SlimsteMensTimerServer/Dtos/UpdateQuestionDto.cs`

---

### **S5: Admin Web UI (`/admin/questions`)**

New HTML page: `SlimsteMensTimerServer/wwwroot/admin/questions.html`

**Features:**
- List view: all questions, filterable by round type (table)
- Add new: form with fields per round type (dynamic form based on selection)
- Edit: click row → modal with edit form
- Delete: confirm dialog
- CSV import: drag-drop or file picker
- Reset usage: button "Reset all usage" + confirm
- Stats: footer showing "Total: N, Round369: X, OpenDeur: Y, ..." + "Last used: ..."

**UI Behavior:**
- Round type dropdown: changes form fields dynamically
  - Round369: 1 text input (answer)
  - OpenDeur: 4 text inputs (answer1-4)
  - Puzzel: 3 answers + 4 concepts per answer (nested form)
  - Ingelijst: 10 text inputs
  - Finale: 5 text inputs
- CSV import: show file picker, display ImportResult (successful/skipped/errors)
- Error handling: toast/banner for API errors

**Access Control:**
- Redirect `/admin/*` to `/admin/login` if not authenticated (but implement simple localhost check via backend)
- Or: middleware allows only 127.0.0.1

**Files:**
- `SlimsteMensTimerServer/wwwroot/admin/questions.html`
- `SlimsteMensTimerServer/wwwroot/js/admin-questions.js`
- `SlimsteMensTimerServer/wwwroot/css/admin-questions.css`

---

### **S6: Lobby Warning Banner**

Update `SlimsteMensTimerServer/wwwroot/lobby.html`:

- On lobby load: call `GET /api/questions/admin/stats` to check if questions available
- If <N questions for each round type: display warning banner
  ```
  ⚠️ Not enough questions available. 
  Physical cards recommended. 
  Embedded questions disabled.
  ```
- Disable "Start Game" button OR show as secondary action (physical cards mode)
- Add link to admin UI: "Manage questions"

**Threshold:** For N candidates, need:
- Round369: 9N questions
- OpenDeur: N questions
- Puzzel: N questions
- Ingelijst: N questions
- Finale: "safe" if ≥5 (or 2N for margin)

If any round has 0 questions: warn + disable embedded mode.

**Files:**
- Update `SlimsteMensTimerServer/wwwroot/lobby.html`
- Update `SlimsteMensTimerServer/wwwroot/js/lobby.js`

---

### **S7: Round Service Integration**

Update `SlimsteMensTimerServer/Services/RoundService.cs` and `Session.cs`:

**New field in `Session` model:**
```csharp
public class Session {
  // ... existing fields ...
  public List<Guid> RoundQuestionIds { get; set; } = new(); // Questions for current round (9 for Round369, 1 for others)
  public int CurrentQuestionIndex { get; set; } = 0;        // Which question in RoundQuestionIds
}
```

**On round start (`InitialiseRound369`, `InitialiseNamedRound`)**:
1. Determine N (question count needed: 9 for Round369, 1 for others)
2. Call `QuestionService.GetRandomQuestions(roundType, N, sessionId)`
3. Store result in `session.RoundQuestionIds`
4. Set `session.CurrentQuestionIndex = 0`
5. Broadcast `RoundChanged` with `CurrentQuestion` (see S8)

**On question advance** (called by `NextQuestion` endpoint):
1. Increment `CurrentQuestionIndex`
2. If `CurrentQuestionIndex < RoundQuestionIds.Count`:
   - Fetch `RoundQuestionIds[CurrentQuestionIndex]` from DB
   - Broadcast `RoundChanged` with new question
3. Else:
   - Round ended; proceed to next round per game flow

**On round end**:
- Auto-logged via QuestionUsage (S2 already marks when fetched)

**Files:**
- Update `SlimsteMensTimerServer/Services/RoundService.cs`
- Update `SlimsteMensTimerServer/Models/Session.cs` (add `RoundQuestionIds`, `CurrentQuestionIndex`)

---

### **S8: SignalR Broadcast (Questions)**

Update `SlimsteMensTimerServer/Hubs/GameHub.cs`:

**New broadcast payload:**
```csharp
public class RoundChangedPayload {
  public RoundContext RoundContext { get; set; }
  public QuestionPayload CurrentQuestion { get; set; } // New field
}

// Polymorphic payload (type varies per round)
public abstract class QuestionPayload {
  public Guid QuestionId { get; set; }
  public string RoundType { get; set; }
  public string QuestionText { get; set; }
}

public class Round369QuestionPayload : QuestionPayload {
  public string CorrectAnswer { get; set; }
}

public class OpenDeurQuestionPayload : QuestionPayload {
  public List<string> CorrectAnswers { get; set; } // 4 items
}

public class PuzzelQuestionPayload : QuestionPayload {
  public List<string> Concepts { get; set; }      // 12 items (order: as displayed)
  public List<PuzzelAnswerPayload> Answers { get; set; } // 3 items
}

public class PuzzelAnswerPayload {
  public string Text { get; set; }
  public List<string> Concepts { get; set; }      // 4 items (mapped to grid)
}

public class IngelijstQuestionPayload : QuestionPayload {
  public List<string> CorrectAnswers { get; set; } // 10 items
}

public class FinaleQuestionPayload : QuestionPayload {
  public List<string> CorrectAnswers { get; set; } // 5 items
}
```

**Question display rules (client-side, role-based):**
| Round | Candidate/Player View | Quizmaster View | Lobby View |
|-------|----------------------|-----------------|-----------|
| Round369 | Question text only | Question + correct answer | Question text only |
| OpenDeur | Question + all 4 answers | Question + all 4 answers | Question + all 4 answers |
| Puzzel | 3x4 grid (concepts) | 3 answer texts + grid | 3x4 grid (concepts) |
| Ingelijst | Question + all 10 answers | Question + all 10 answers | Question + all 10 answers |
| Finale | Question + all 5 answers | Question + all 5 answers | Question + all 5 answers |

**Implementation:**
- `RoundService.InitialiseRound369/NamedRound()` fetches question by ID and converts to appropriate payload
- `GameHub.BroadcastRoundChanged()` sends `RoundChangedPayload` to session group
- Browser clients (player.js, scoreboard.js, lobby.js) receive payload, detect role, display accordingly

**Files:**
- Update `SlimsteMensTimerServer/Hubs/GameHub.cs`
- Create `SlimsteMensTimerServer/Models/QuestionPayload.cs` (all payload types)
- Update `SlimsteMensTimerServer/Services/RoundService.cs` (add method: `BuildQuestionPayload(Question)`)
- Update browser JS:
  - `SlimsteMensTimerServer/wwwroot/js/player.js` (display per role)
  - `SlimsteMensTimerServer/wwwroot/js/scoreboard.js` (quizmaster view)
  - `SlimsteMensTimerServer/wwwroot/js/lobby.js` (display questions)

---

### **S9: Unit Tests**

Create `SlimsteMensTimerServer.Tests/QuestionServiceTests.cs`:

- Test `GetRandomQuestions()`: no repeat heuristic
- Test `MarkQuestionUsed()`: logging
- Test CSV import: valid/invalid rows, deduplication
- Test pool exhaustion: repeats after pool empty
- Test `CheckPoolWarning()`: threshold check

**Files:**
- `SlimsteMensTimerServer.Tests/QuestionServiceTests.cs`
- `SlimsteMensTimerServer.Tests/CsvImportServiceTests.cs`

---

## Testing Checklist

- [ ] Empty database bundled with installer
- [ ] Admin UI accessible at `http://localhost:5000/admin/questions`
- [ ] Add single Round369 question via form → saved to DB
- [ ] CSV import (Round369): valid file → success; invalid → skip with error report
- [ ] CSV import (Puzzel): correct column count → success
- [ ] Deduplication: same question twice → second marked as skip
- [ ] Deduplication: same question, different answer → update
- [ ] Pool warning: if <N questions → banner in lobby, embedded disabled
- [ ] Pool exhaustion: used all N questions, next round repeats
- [ ] Heuristic: >1 year old question → eligible for reuse
- [ ] Reset usage: "Reset all" button → UsageCount=0, LastUsedAt=NULL
- [ ] Question appears on-screen: Round369 (candidate + quizmaster views), OpenDeur, Puzzel (grid), Ingelijst, Finale
- [ ] Simultaneous sessions: two groups get different questions (or same, both work)
- [ ] Offline fallback: if disabled, physical cards mode allowed (no code change, just UI state)

---

## Rollout & Deployment

- **Branch:** Create and work in `feature/puzzle-database`
- **Commit frequency:** Commit after each step completion (S1, S2, etc.)
- **PR:** Single PR from `feature/puzzle-database` → `main` after all steps + tests pass
- **Installer:** Include `questions.db` (empty) in release package
- **Documentation:** Update SETUP.md / README with admin UI instructions

---

## Known Unknowns & Future Work

| Item | Status | Notes |
|------|--------|-------|
| Score correction (mid-game) | Out of scope | Implement in later phase if needed |
| CSV export | Out of scope | Can add later for backup |
| Bulk question seeding | Out of scope | Waiting for initial question sourcing |
| Question preview | Out of scope | Can add to admin UI later |
| Difficulty/category/tags | Out of scope | Per R4, not needed |

---

## Success Criteria

- [x] SQLite database created, EF Core migrations work
- [x] Questions can be added/edited/deleted via admin UI
- [x] CSV import works with validation + deduplication
- [x] Questions appear on-screen during game (all round types)
- [x] "No repeat" heuristic working (pool tracking)
- [x] Pool warning in lobby when <N questions
- [x] Reset usage works
- [x] Unit tests pass
- [x] Installer includes empty `questions.db`
