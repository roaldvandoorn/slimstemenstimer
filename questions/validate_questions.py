#!/usr/bin/env python3
"""Validates the seed question sets (questions/seed/*.csv) and their topic overviews.

Default: validates seed/ plus every draft in seed/draft/ (seed/draft/<round>*.csv, topics in
<same name>.topics.csv). With --seed-only only questions/seed/ is checked (use after merging).

Checks per round:
  - header and number of columns, empty fields, stray whitespace
  - Ingelijst: exactly 10 answers, alphabetical (case-insensitive, character order, on the first
    alternative before " / ")
  - Puzzel: a concept must not contain the sought word of its group
  - Puzzel: continuous numbering "Puzzel N", a concept belongs to one group only
  - duplicate questions / answer sets across ALL files and rounds
  - every question (Puzzel: every group) is in the topic overview, with valid topics
Then prints a topic count per round (Puzzel: per group) and flags topics that deviate from the
average by more than max(1, 20% of the average).

Exit code 1 when there are errors; deviations are only reported (use --strict to fail on them).

Checking a NEW question file before adding it (see FORMAT.md):
    python validate_questions.py --check my_questions.csv [--round opendeur] [--topics my_questions.topics.csv]
Validates the format (an optional trailing "topics" column is allowed) and reports duplicates
inside the file and against the existing bank (seed/*.csv). Exit code 1 on format errors or exact
duplicates; near-duplicates are warnings.
"""
import csv
import re
import unicodedata
import statistics
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SEED = ROOT / "seed"
DRAFT = SEED / "draft"

TOPICS = [
    "geschiedenis", "aardrijkskunde", "natuur", "wetenschap", "techniek", "taal", "sport",
    "muziek", "film/tv", "literatuur", "kunst", "religie/mythologie", "eten en drinken", "cultuur",
    "Nederland en België", "wereld",
]

# round -> (file stem, expected header, target number of questions (Puzzel: puzzles))
ROUNDS = {
    "3-6-9":     ("round369", ["questionText", "correctAnswer"], 217),
    "Open Deur": ("opendeur", ["questionText"] + [f"answer{i}" for i in range(1, 5)], 78),
    "Puzzel":    ("puzzel", ["questionText"] + [c for g in (1, 2, 3)
                              for c in [f"answer{g}"] + [f"concept{g}-{i}" for i in range(1, 5)]], 55),
    "Ingelijst": ("ingelijst", ["questionText"] + [f"answer{i}" for i in range(1, 11)], 55),
    "Finale":    ("finale", ["questionText"] + [f"answer{i}" for i in range(1, 6)], 108),
    "Collectief Geheugen": ("collectiefgeheugen", ["questionText"] + [f"answer{i}" for i in range(1, 6)], 60),
}
# Stories about historical events: an equal spread over the topics does not apply
NO_TOPIC_BALANCE = {"Collectief Geheugen"}


def check_story(where, text, answers):
    """Collectief Geheugen: 4-6 sentences, a closing question and no key term in either."""
    closing = re.search(r"Wat weet je van [^?!]+\?$", text)
    if not closing:
        err(f"{where}: the story must end with 'Wat weet je van ...?'")
    story = text[:closing.start()] if closing else text
    for answer in answers:
        for alt in answer.split(" / "):
            if alt.strip().casefold() in text.casefold():
                err(f"{where}: the story contains the key term {alt.strip()!r}")
    sentences = len(re.findall(r"[.!?](?:\s|$)", story))
    if not 4 <= sentences <= 6:
        warn(f"{where}: story has {sentences} sentences (4-6 expected)")

errors: list[str] = []
warnings: list[str] = []


def err(msg):
    errors.append(msg)


def warn(msg):
    warnings.append(msg)


def read_csv(path: Path):
    with path.open(encoding="utf-8", newline="") as f:
        raw = f.read()
    if raw.startswith("﻿"):
        err(f"{path.name}: BOM at start of file")
        raw = raw.lstrip("﻿")
    rows = list(csv.reader(raw.splitlines()))
    return rows


def files_for(stem: str, seed_only: bool):
    """Question files (seed first, then drafts) for a round."""
    files = [SEED / f"{stem}.csv"]
    if not seed_only and DRAFT.exists():
        files += sorted(p for p in DRAFT.glob(f"{stem}*.csv") if not p.name.endswith(".topics.csv"))
    return [p for p in files if p.exists()]


def sort_key(answer: str) -> str:
    return answer.split(" / ")[0].casefold()


def check_fields(path, rows, header):
    if not rows:
        err(f"{path.name}: empty file")
        return []
    if rows[0] != header:
        err(f"{path.name}: header differs from expected ({len(rows[0])} vs {len(header)} columns)")
    data = []
    for n, row in enumerate(rows[1:], start=2):
        if len(row) != len(header):
            err(f"{path.name} line {n}: {len(row)} columns, expected {len(header)}")
            continue
        for col, val in zip(header, row):
            if val.strip() == "":
                err(f"{path.name} line {n}: empty field {col}")
            elif val != val.strip():
                err(f"{path.name} line {n}: leading/trailing whitespace in {col}: {val!r}")
            elif "  " in val:
                warn(f"{path.name} line {n}: double space in {col}: {val!r}")
            if "/" in val and " / " not in val and col != "questionText" and "film/tv" not in val:
                warn(f"{path.name} line {n}: '/' without spaces in {col}: {val!r} (alternatives use ' / ')")
        data.append((n, row))
    return data


def load_topics(path: Path, puzzel: bool):
    """Returns {key: set(topics)}; key = questionText, or (questionText, group) for Puzzel."""
    header = ["questionText", "group", "topics"] if puzzel else ["questionText", "topics"]
    if not path.exists():
        return None
    rows = read_csv(path)
    if not rows or rows[0] != header:
        err(f"{path.name}: header must be {','.join(header)}")
        return {}
    out = {}
    for n, row in enumerate(rows[1:], start=2):
        if len(row) != len(header):
            err(f"{path.name} line {n}: {len(row)} columns, expected {len(header)}")
            continue
        key = (row[0], row[1]) if puzzel else row[0]
        tags = [t.strip() for t in row[-1].split(";") if t.strip()]
        if not tags:
            err(f"{path.name} line {n}: no topics")
        if len(tags) > 3:
            warn(f"{path.name} line {n}: {len(tags)} topics (1-2 expected, 3 rare)")
        if len(set(tags)) != len(tags):
            err(f"{path.name} line {n}: duplicate topic in {tags}")
        for t in tags:
            if t not in TOPICS:
                err(f"{path.name} line {n}: unknown topic {t!r}")
        if key in out:
            err(f"{path.name} line {n}: duplicate topic row for {key}")
        out[key] = tags
    return out


# ---- checking a new file -------------------------------------------------------------------

STEM_TO_ROUND = {stem: rnd for rnd, (stem, _h, _t) in ROUNDS.items()}
NEAR_ANSWER_OVERLAP = 0.7   # list rounds: shared answers / answers of the smaller list
NEAR_WORD_OVERLAP = 0.6     # 3-6-9: shared question words / words of the shorter question


def norm(text: str) -> str:
    """casefold, accents/punctuation/extra spaces removed"""
    t = unicodedata.normalize("NFKD", text.casefold())
    t = "".join(c for c in t if not unicodedata.combining(c))
    return " ".join(re.sub(r"[^0-9a-z]+", " ", t).split())


def norm_answers(answers) -> frozenset:
    return frozenset(norm(a.split(" / ")[0]) for a in answers)


def words(text: str) -> set:
    return {w for w in norm(text).split() if len(w) > 2}


def read_bank_rows(rnd: str):
    """[(file, line, row)] of the existing bank for a round (seed only)."""
    stem, header, _ = ROUNDS[rnd]
    path = SEED / f"{stem}.csv"
    out = []
    if path.exists():
        for n, row in enumerate(read_csv(path)[1:], start=2):
            if len(row) == len(header):
                out.append((path.name, n, row))
    return out


def resolve_round(path: Path, rnd):
    if rnd is None:
        for stem, name in STEM_TO_ROUND.items():
            if path.stem.lower().startswith(stem):
                return name
        print(f"Cannot tell the round from {path.name}; use --round "
              f"({', '.join(s for s, _, _ in ROUNDS.values())})")
        sys.exit(2)
    for r, (stem, _h, _t) in ROUNDS.items():
        if rnd.lower() in (stem, r.lower()):
            return r
    print("Unknown --round")
    sys.exit(2)


def check_new_file(path: Path, rnd_arg):
    rnd = resolve_round(path, rnd_arg)
    stem, header, _ = ROUNDS[rnd]
    rows = read_csv(path)
    # optional topic column(s): "topics", for Puzzel "topics1,topics2,topics3" (one per group)
    extra = ["topics1", "topics2", "topics3"] if rnd == "Puzzel" else ["topics"]
    if rows and rows[0] == header + extra:
        # validate them, then treat the rest as a normal file
        k = len(extra)
        for n, row in enumerate(rows[1:], start=2):
            if len(row) == len(header) + k:
                for cell in row[-k:]:
                    for t in [t.strip() for t in cell.split(";") if t.strip()]:
                        if t not in TOPICS:
                            err(f"{path.name} line {n}: unknown topic {t!r}")
        rows = [r[:-k] if len(r) == len(header) + k else r for r in rows]
    # optional second file with topics (the format ChatGPT tends to produce): --topics <file>
    if "--topics" in sys.argv:
        tpath = Path(sys.argv[sys.argv.index("--topics") + 1])
        theader = ["questionText", "group", "topics"] if rnd == "Puzzel" else ["questionText", "topics"]
        trows = read_csv(tpath)
        if not trows or trows[0] != theader:
            err(f"{tpath.name}: header must be {','.join(theader)}")
        else:
            known = {r[0] for r in rows[1:] if r}
            for n, row in enumerate(trows[1:], start=2):
                if len(row) != len(theader):
                    err(f"{tpath.name} line {n}: {len(row)} columns, expected {len(theader)}")
                    continue
                if row[0] not in known:
                    warn(f"{tpath.name} line {n}: no matching question for {row[0][:60]!r}")
                for t in [t.strip() for t in row[-1].split(";") if t.strip()]:
                    if t not in TOPICS:
                        err(f"{tpath.name} line {n}: unknown topic {t!r}")
    data = check_fields(path, rows, header)
    puzzel = rnd == "Puzzel"
    bank = read_bank_rows(rnd)

    bank_q = {}          # normalised question -> (file, line)
    bank_sets = []       # (answer set, file, line, question)
    bank_concepts = {}   # normalised concept/keyword -> (file, line)
    for f, n, row in bank:
        if puzzel:
            for g in range(3):
                for c in row[1 + g * 5: 6 + g * 5]:
                    bank_concepts.setdefault(norm(c), (f, n))
        else:
            bank_q.setdefault(norm(row[0]), (f, n))
            bank_sets.append((norm_answers(row[1:]), f, n, row[0]))

    seen_q, seen_sets, seen_concepts = {}, [], {}
    near = 0
    for n, row in data:
        q, rest = row[0], row[1:]
        where = f"{path.name} line {n}"
        if rnd == "Ingelijst":
            keys = [sort_key(a) for a in rest]
            if keys != sorted(keys):
                err(f"{where}: Ingelijst answers not alphabetical")
        if rnd == "Collectief Geheugen":
            check_story(where, q, rest)
        if puzzel:
            if not q.startswith("Puzzel ") or not q[7:].isdigit():
                err(f"{where}: questionText must be 'Puzzel N', got {q!r}")
            row_concepts = []
            for g in range(3):
                block = rest[g * 5: g * 5 + 5]
                keyword, concepts = block[0], block[1:]
                for alt in keyword.split(" / "):
                    for c in concepts:
                        if alt.strip().casefold() in c.casefold():
                            err(f"{where}: concept {c!r} contains the sought word {alt!r}")
                for c in [keyword] + concepts:
                    k = norm(c)
                    if k in bank_concepts:
                        f, bn = bank_concepts[k]
                        err(f"{where}: Puzzel concept/keyword {c!r} already in the bank ({f} line {bn})")
                    elif k in seen_concepts:
                        err(f"{where}: Puzzel concept/keyword {c!r} also on line {seen_concepts[k]} of this file")
                    seen_concepts.setdefault(k, n)
                    row_concepts.append(k)
            if len(set(row_concepts)) != len(row_concepts):
                err(f"{where}: a concept/keyword occurs twice in this puzzle")
            continue

        nq = norm(q)
        if nq in bank_q:
            err(f"{where}: duplicate question, already in the bank ({bank_q[nq][0]} line {bank_q[nq][1]})")
        elif nq in seen_q:
            err(f"{where}: duplicate question, also on line {seen_q[nq]} of this file")
        seen_q.setdefault(nq, n)

        aset = norm_answers(rest)
        if rnd != "3-6-9" and len(aset) != len(rest):
            err(f"{where}: duplicate answers in this row")
        candidates = list(bank_sets) + [(s2, path.name, sn, sq) for s2, sn, sq in seen_sets]
        for s2, f, bn, bq in candidates:
            ref = f"{f} line {bn}" if f != path.name else f"line {bn} of this file"
            if aset == s2:
                if rnd == "3-6-9":
                    a, b = words(q), words(bq)
                    if a and b and len(a & b) / min(len(a), len(b)) >= NEAR_WORD_OVERLAP:
                        warn(f"{where}: near-duplicate of {ref}: same answer and similar question ({bq[:50]!r})")
                        near += 1
                elif norm(bq) != nq:
                    err(f"{where}: same answer set as {ref} ({bq[:50]!r})")
            elif rnd != "3-6-9" and len(aset & s2) / min(len(aset), len(s2)) >= NEAR_ANSWER_OVERLAP:
                warn(f"{where}: near-duplicate of {ref}: {len(aset & s2)} of {min(len(aset), len(s2))} answers shared ({bq[:50]!r})")
                near += 1
        seen_sets.append((aset, n, q))

    print(f"Checked {path.name} as {rnd}: {len(data)} rows, bank has {len(bank)}")
    for title, items in (("WARNINGS", warnings), ("ERRORS", errors)):
        if items:
            print(f"{title} ({len(items)}):")
            for i in items:
                print("  - " + i)
    print(f"Result: {len(errors)} errors, {len(warnings)} warnings (near-duplicates: {near})")
    sys.exit(1 if errors else 0)


def main():
    if "--check" in sys.argv:
        i = sys.argv.index("--check")
        rnd = sys.argv[sys.argv.index("--round") + 1] if "--round" in sys.argv else None
        check_new_file(Path(sys.argv[i + 1]), rnd)
    seed_only = "--seed-only" in sys.argv
    strict = "--strict" in sys.argv
    global_questions = defaultdict(list)    # normalised question text -> [(round, file)]
    global_answersets = defaultdict(list)   # frozenset of answers -> [(round, file, line)]
    global_concepts = defaultdict(list)     # puzzel concept/keyword -> [(file, line)]
    deviations = []
    summaries = []

    for rnd, (stem, header, target) in ROUNDS.items():
        puzzel = rnd == "Puzzel"
        counts = Counter()
        n_items = 0          # questions (Puzzel: puzzles)
        n_units = 0          # tag units (questions; Puzzel: groups)
        puzzel_numbers = []
        for path in files_for(stem, seed_only):
            data = check_fields(path, read_csv(path), header)
            topics_path = path.with_name(path.stem + ".topics.csv")
            tmap = load_topics(topics_path, puzzel)
            if tmap is None:
                err(f"{path.name}: topic overview {topics_path.name} is missing")
                tmap = {}
            seen_keys = set()
            for n, row in data:
                n_items += 1
                q, rest = row[0], row[1:]
                global_questions[q.casefold()].append((rnd, path.name))

                if rnd == "Ingelijst":
                    keys = [sort_key(a) for a in rest]
                    if keys != sorted(keys):
                        err(f"{path.name} line {n}: Ingelijst answers not alphabetical")
                    if len({k for k in keys}) != len(keys):
                        err(f"{path.name} line {n}: duplicate answers in list")
                if rnd == "Collectief Geheugen":
                    check_story(f"{path.name} line {n}", q, rest)
                if rnd in ("Open Deur", "Finale", "Collectief Geheugen") and len({a.casefold() for a in rest}) != len(rest):
                    err(f"{path.name} line {n}: duplicate answers in row")
                if rnd in ("Open Deur", "Ingelijst", "Finale", "Collectief Geheugen"):
                    global_answersets[frozenset(a.casefold() for a in rest)].append((rnd, path.name, n))

                if puzzel:
                    if not q.startswith("Puzzel ") or not q[7:].isdigit():
                        err(f"{path.name} line {n}: questionText must be 'Puzzel N', got {q!r}")
                    else:
                        puzzel_numbers.append(int(q[7:]))
                    groups = {}
                    for g in (0, 1, 2):
                        block = rest[g * 5: g * 5 + 5]
                        keyword, concepts = block[0], block[1:]
                        groups[keyword] = concepts
                        # The board shows the concepts: the sought word must not be part of one
                        # (Schildklier/Schildpad for 'Schild'); show only the rest instead (klier/pad).
                        for alt in keyword.split(" / "):
                            for c in concepts:
                                if alt.strip().casefold() in c.casefold():
                                    err(f"{path.name} line {n}: concept {c!r} contains the sought word {alt!r}")
                        for c in [keyword] + concepts:
                            global_concepts[c.casefold()].append((path.name, n))
                    all_concepts = [c.casefold() for cs in groups.values() for c in cs]
                    if len(set(all_concepts)) != len(all_concepts):
                        err(f"{path.name} line {n}: a concept occurs in more than one group")
                    # topic rows: exactly the three groups of this puzzle
                    primaries = []
                    for keyword in groups:
                        key = (q, keyword)
                        seen_keys.add(key)
                        if key not in tmap:
                            err(f"{path.name} line {n}: group {keyword!r} missing in {topics_path.name}")
                        else:
                            counts.update(tmap[key])
                            primaries.append(tmap[key][0])
                            n_units += 1
                    if len(set(primaries)) != len(primaries):
                        warn(f"{path.name} line {n}: groups of {q} share their main topic {primaries}")
                else:
                    seen_keys.add(q)
                    if q not in tmap:
                        err(f"{path.name} line {n}: question not in {topics_path.name}: {q[:60]!r}")
                    else:
                        counts.update(tmap[q])
                        n_units += 1
            for key in tmap:
                if key not in seen_keys:
                    err(f"{topics_path.name}: topic row without question: {key}")

        if puzzel and puzzel_numbers != list(range(1, len(puzzel_numbers) + 1)):
            err(f"Puzzel: numbering not continuous from 1: {puzzel_numbers}")

        total_tags = sum(counts.values())
        mean = total_tags / len(TOPICS) if total_tags else 0
        tol = max(1.0, 0.2 * mean)
        flagged = {} if rnd in NO_TOPIC_BALANCE else {t: counts[t] for t in TOPICS if abs(counts[t] - mean) > tol}
        for t, c in flagged.items():
            deviations.append(f"{rnd}: {t} = {c} (average {mean:.1f}, tolerance ±{tol:.1f})")
        summaries.append((rnd, n_items, target, n_units, total_tags, mean, tol, counts))
        if n_items != target:
            msg = f"{rnd}: {n_items} {'puzzles' if puzzel else 'questions'}, target {target}"
            err(msg)

    # duplicates across all files and rounds
    for q, where in global_questions.items():
        if len(where) > 1 and not q.startswith("puzzel "):
            err(f"duplicate question {q[:70]!r} in {where}")
    for aset, where in global_answersets.items():
        if len(where) > 1:
            err(f"duplicate answer set {sorted(aset)[:3]}... in {where}")
    for c, where in global_concepts.items():
        if len(where) > 1:
            err(f"Puzzel concept/keyword {c!r} used more than once: {where}")

    # ---- report ----
    print("=== Topic counts per round (tags; Puzzel per group) ===")
    width = max(len(t) for t in TOPICS)
    header = "topic".ljust(width) + "".join(f"  {r[:9]:>9}" for r in ROUNDS)
    print(header)
    for t in TOPICS:
        cells = []
        for rnd, n_items, target, n_units, total, mean, tol, counts in summaries:
            c = counts[t]
            mark = "*" if abs(c - mean) > tol else " "
            cells.append(f"{c:>8}{mark}")
        print(t.ljust(width) + "".join(f"  {c:>9}" for c in cells))
    print("-" * len(header))
    for label, idx in (("items", 1), ("target", 2), ("tag units", 3), ("tags", 4)):
        print(label.ljust(width) + "".join(f"  {s[idx]:>9}" for s in summaries))
    print("avg/topic".ljust(width) + "".join(f"  {s[5]:>9.1f}" for s in summaries))
    print("(* = deviates more than max(1, 20% of the average) from the round average)\n")

    if deviations:
        print(f"DEVIATIONS ({len(deviations)}):")
        for d in deviations:
            print("  - " + d)
        print()
    if warnings:
        print(f"WARNINGS ({len(warnings)}):")
        for w in warnings:
            print("  - " + w)
        print()
    if errors:
        print(f"ERRORS ({len(errors)}):")
        for e in errors:
            print("  - " + e)
        print()
    print(f"Result: {len(errors)} errors, {len(warnings)} warnings, {len(deviations)} deviations")
    sys.exit(1 if errors or (strict and deviations) else 0)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
