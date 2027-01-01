# Question file format

How to write question lists for the *internal question mode* of the De Slimste Mens server — by hand, or with Claude or another AI model. The bank that ships with the server lives in `questions/seed/`; the rules below are the same ones its files follow. (The Dutch style guide for the built-in bank is [`README.md`](README.md).)

Questions are written **in Dutch**; this document is in English.

> **Always run the checker before adding a file** (see [Checking a file](#checking-a-file)). It validates the format and reports duplicates inside the file and against the existing bank.

---

## 1. General CSV rules

| Rule | Detail |
|------|--------|
| Encoding | UTF-8, **no BOM** |
| Separator | comma (`,`); fields containing a comma, quote or line break are wrapped in double quotes (RFC 4180); a quote inside a field is doubled (`""`). Wrapping every field in quotes is allowed and recommended |
| Header | exactly the header row of the round (below), first line, same spelling and order |
| One question per row | no blank lines, no comments |
| No empty fields | every column of every row is filled |
| Whitespace | no leading/trailing spaces, no double spaces |
| Alternatives | accepted alternative answers in the **same field**, separated by ` / ` (space, slash, space): `Muggen / Luizen`. The first alternative is the one shown on the scoreboard. A `/` without spaces is not a separator (`film/tv`) |
| Answers | short keywords or phrases, not sentences; correct Dutch spelling (Groene Boekje) |
| Optional last column(s) | `topics` (Puzzel: `topics1,topics2,topics3`, one per group): zero or more topics from the list in section 4, separated by `;` (e.g. `kunst;Nederland en België`); a cell may be empty. Topics can also come in a second file, see section 4 |

File names: start with the round name so the checker can recognise the round — `round369…`, `opendeur…`, `puzzel…`, `ingelijst…`, `finale…` (e.g. `opendeur_dieren.csv`) — or pass `--round`.

---

## 2. Columns per round

### 3-6-9 — `questionText,correctAnswer`

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | the question | short, one unambiguous answer; occasionally a calculation or a translation. Exceptions are stated in the question text |
| `correctAnswer` | the answer | one answer (alternatives with ` / ` allowed) |

```csv
questionText,correctAnswer
"Welk metaal is bij kamertemperatuur vloeibaar?","Kwik"
"Een trein rijdt 120 kilometer per uur. Hoeveel kilometer legt hij af in 25 minuten?","50 kilometer"
```

A game uses 15 questions of this round.

### Open Deur — `questionText,answer1..answer4`

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | open question ("Wat weet je over …?", "Welke vier …?") | |
| `answer1`…`answer4` | exactly **4** answers | all different; order is free; each answer is a keyword the candidates can name |

```csv
questionText,answer1,answer2,answer3,answer4
"Wie zijn de vier evangelisten uit het Nieuwe Testament?","Matteüs","Marcus","Lucas","Johannes"
"Wat weet je over de Titanic?","IJsberg","1912","Southampton","Onzinkbaar"
```

### Puzzel — `questionText,answer1,concept1-1..concept1-4,answer2,concept2-1..concept2-4,answer3,concept3-1..concept3-4`

A puzzle has **3 groups** ("connecting words"); each group has **4 concepts** that all relate to its connecting word. The 12 concepts are shown to the players in a shuffled grid; they must find the three connecting words.

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | always `Puzzel N` | never a hint. Numbers in a new file are only placeholders (renumbered on import) |
| `answerG` (G = 1..3) | the connecting word ("the sought word") | alternatives with ` / ` allowed |
| `conceptG-1`…`conceptG-4` | four concepts of group G | see below |

Rules:

- All 12 concepts and the 3 connecting words are **unique** — within the puzzle, within the file and across the whole bank. A concept belongs to exactly one group.
- **The sought word must not be part of a concept.** If the connecting word is *Schild*, the concepts *Schildklier* and *Schildpad* are not allowed because the grid would give the answer away; use *klier* and *pad* instead. If no good Dutch word remains, replace the concept (or the whole puzzle).
- Red herrings are welcome: concepts that seem to fit another group (but fit exactly one).
- Wordplay and wide associations are fine; the connection must still be defensible.
- **Topics for Puzzel** are given per group: three optional extra columns `topics1,topics2,topics3` after `concept3-4` (group 1, 2, 3; each cell `a;b`, may be empty), or a second topics file (section 4).

```csv
questionText,answer1,concept1-1,concept1-2,concept1-3,concept1-4,answer2,concept2-1,concept2-2,concept2-3,concept2-4,answer3,concept3-1,concept3-2,concept3-3,concept3-4
"Puzzel 1","Oranje","Sinaasappel","Koningsdag","Wortel","Elftal","Bank","Rente","Kluis","Overval","Sofa","Napoleon","Waterloo","Elba","Corsica","Austerlitz"
```

### Ingelijst — `questionText,answer1..answer10`

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | a list question ("Noem de tien …") | only lists that are fixed (no ranking that changes); state exclusions in the question, e.g. "(Australië en Antarctica tellen niet mee.)". The question never enumerates exactly as many items as there are answers (no "Welk X hoort bij a, b, …, j?"), because the candidates could just work through the list |
| `answer1`…`answer10` | exactly **10** answers | **alphabetical** in the file (case-insensitive, sorted on the first alternative; the game shuffles them), all different |

```csv
questionText,answer1,answer2,answer3,answer4,answer5,answer6,answer7,answer8,answer9,answer10
"Wat zijn de eerste tien elementen van het periodiek systeem?","Beryllium","Boor / Borium","Fluor","Helium","Koolstof","Lithium","Neon","Stikstof","Waterstof","Zuurstof"
```

### Finale — `questionText,answer1..answer5`

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | mostly "Wat weet je over …?" or "In welke context ken je het woord '…'?" | |
| `answer1`…`answer5` | exactly **5** answers | all different; each is a keyword, free order |

```csv
questionText,answer1,answer2,answer3,answer4,answer5
"Wat weet je over Rembrandt?","Nachtwacht","Leiden","Zelfportret","Saskia","Clair-obscur"
```

---

### Collectief Geheugen — `questionText,answer1..answer5`

| Column | Meaning | Rules |
|--------|---------|-------|
| `questionText` | a story of 4-6 sentences about a major historical event, read aloud by the quizmaster, ending with "Wat weet je van …?" that names the subject | no key term or accepted alternative may occur in it (case-insensitive) |
| `answer1`…`answer5` | exactly **5** key terms | all different; ` / ` for alternatives |

File name starts with `collectiefgeheugen`.

---

## 3. Duplicate rules

The checker compares every row with the other rows of the file **and** with the existing bank (`questions/seed/<round>.csv`).

| Finding | Rule | Result |
|---------|------|--------|
| Duplicate question | same `questionText` after normalising (lower case, accents, punctuation and extra spaces removed) | **error** |
| Duplicate answer set | same set of answers (order-independent, first alternative, normalised) as another row — Open Deur, Ingelijst, Finale | **error** |
| Near-duplicate (list rounds) | at least 70% of the answers of the shorter list also occur in another row | warning |
| Near-duplicate (3-6-9) | same normalised answer and at least 60% shared words in the question | warning |
| Puzzel | `questionText` is always "Puzzel N" and is **not** compared; instead any concept or connecting word that occurs elsewhere (in the file or the bank) is an **error** | **error** |

Warnings need a human look: sometimes two questions legitimately ask something similar, usually one should go.

---

## 4. Topics (optional, but recommended)

Topics make the game draw varied questions: within one round the game prefers a question whose topic has not come up yet. Questions without topics are still drawn, they just count as neutral. Use exactly these 16 spellings, 1–2 per question (3 is rare), separated by `;`:

`geschiedenis`, `aardrijkskunde`, `natuur`, `wetenschap`, `techniek`, `taal`, `sport`, `muziek`, `film/tv`, `literatuur`, `kunst`, `religie/mythologie`, `eten en drinken`, `cultuur`, `Nederland en België`, `wereld`

Definitions per topic are in [`README.md`](README.md). Only tag the core subject of the question.

**Two ways to supply topics** (the import on the admin page and `validate_questions.py --check` accept both):

1. **One file with an extra column** (preferred): `topics` as last column (Puzzel: `topics1,topics2,topics3`), see the examples per round.
2. **A second file** next to the question file (the layout the built-in bank uses): `<name>.topics.csv` with the header `questionText,topics` (Puzzel: `questionText,group,topics`, 3 rows per puzzle, `group` = the connecting word). Rows are matched on the exact `questionText` (Puzzel: also on the connecting word; if the names differ, the position in the file is used and the import warns). On the admin page choose both files; with `--check` use `--topics <file>`.

A topics file row without a matching question is a warning, an unknown topic is an error.

---

## 5. House style

- **Original questions** in the spirit of the game; never copy questions or answers from the physical cards or from other quizzes.
- **General knowledge in the broadest sense**, mixed easy and hard — answerable by a well-informed player at a living-room table.
- **Not time-bound**: no answers that can change (current office holders, records, "the newest …"). Big historical events are fine.
- **Facts must be checkable**; when in doubt, rephrase or drop the question.
- Exceptions (things that deliberately do not count) are stated in the question.

---

## 6. Checking a file

Needs Python 3 (standard library only).

```powershell
python questions/validate_questions.py --check my_questions.csv
python questions/validate_questions.py --check my_questions.csv --round opendeur
```

`--round` is one of `round369`, `opendeur`, `puzzel`, `ingelijst`, `finale`; without it the round is taken from the file name. The exit code is 1 when there are errors (format problems, exact duplicates); warnings do not fail.

---

## 7. Example prompts for AI models

Replace the `{placeholders}`. **AI output must always be fact-checked** before use: models invent plausible-looking answers. Run the checker afterwards.

### 7.1 Generation prompt (Open Deur example)

```text
You write quiz questions in Dutch for the board game "De Slimste Mens".

Task: write {COUNT} new questions for the round "Open Deur" about general knowledge
(spread them over these topics: {TOPICS}).

Output ONLY a CSV file (UTF-8, no commentary, no code fences) with exactly this header:
questionText,answer1,answer2,answer3,answer4,topics

Rules:
- Every field in double quotes; one question per line; no empty fields.
- Each question is an open question ("Wat weet je over ...?" or "Welke vier ...?") with exactly
  4 different short answers (keywords, no sentences).
- Accepted alternatives of one answer go in the same field, separated by " / ".
- "topics" contains 1 or 2 of: geschiedenis, aardrijkskunde, natuur, wetenschap, techniek, taal,
  sport, muziek, film/tv, literatuur, kunst, religie/mythologie, eten en drinken, cultuur,
  Nederland en België, wereld (separated by ";"). Put them in the LAST COLUMN of the same CSV;
  never in a separate file.
- Original questions, never copied from existing quizzes. Not time-bound (no current office
  holders, records, "newest ..."). Only facts you are certain of; mix easy and hard.
- Do not repeat these existing questions: {A_FEW_EXISTING_QUESTIONS_OR_TOPICS}
```

Adapt per round — replace the round name, `{COUNT}`, the **exact header** and the round-specific rules:

| Round | Header | Round-specific rule line |
|-------|--------|--------------------------|
| 3-6-9 | `questionText,correctAnswer,topics` | one short question with one unambiguous answer; occasionally a calculation or translation |
| Open Deur | `questionText,answer1,answer2,answer3,answer4,topics` | exactly 4 answers |
| Ingelijst | `questionText,answer1,...,answer10,topics` | exactly 10 answers, sorted alphabetically (case-insensitive), only fixed lists; state exclusions in the question |
| Finale | `questionText,answer1,...,answer5,topics` | "Wat weet je over ...?" or "In welke context ken je het woord '...'?", exactly 5 keywords |

### 7.2 Generation prompt (Puzzel)

```text
You write puzzles in Dutch for the board game "De Slimste Mens", round "Puzzel".
A puzzle has 3 connecting words ("answers"), each with 4 concepts that relate to it. Players see
the 12 concepts shuffled and must find the three connecting words.

Write {COUNT} puzzles. Output ONLY a CSV file (UTF-8, no commentary, no code fences) with exactly
this header:
questionText,answer1,concept1-1,concept1-2,concept1-3,concept1-4,answer2,concept2-1,concept2-2,concept2-3,concept2-4,answer3,concept3-1,concept3-2,concept3-3,concept3-4,topics1,topics2,topics3

Rules:
- questionText is "Puzzel 1", "Puzzel 2", ... (never a hint).
- topics1, topics2, topics3 hold, for group 1, 2 and 3, 1 or 2 of: geschiedenis, aardrijkskunde,
  natuur, wetenschap, techniek, taal, sport, muziek, film/tv, literatuur, kunst,
  religie/mythologie, eten en drinken, cultuur, Nederland en België, wereld (separated by ";").
  They are the LAST THREE COLUMNS of the same CSV; never a separate file.
- All 15 words of a puzzle are different, and no word is used in more than one puzzle.
- A concept must NOT contain its connecting word (for "Schild" do not use "Schildpad"; use
  "pad" instead, or choose another concept).
- Include some red herrings: concepts that seem to fit another group but fit exactly one.
- Wordplay and wide associations are allowed, but every connection must be defensible.
- Only facts you are certain of. Dutch spelling.
```

### 7.3 Review prompt (second pass, preferably with a different model)

```text
Below is a CSV file with quiz questions for "De Slimste Mens" (Dutch). Review it critically:

1. Fact-check every answer. For each doubtful or wrong row: row number, the problem, a fix.
2. Find questions with more than one defensible answer set, or ambiguous wording.
3. Find questions whose answer can change over time.
4. Find duplicates and near-duplicates within the file.
5. Check the format: exact header, no empty fields, correct number of answers, " / " for
   alternatives, Ingelijst sorted alphabetically, Puzzel concepts not containing their
   connecting word.

Report as a list per row; do not rewrite rows that are fine. Then output a corrected CSV with the
same header containing only the rows you changed.

{CSV}
```

Finish with `validate_questions.py --check`; only a file without errors (and with warnings you have looked at) should go into the bank.
