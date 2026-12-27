using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>Result for one data row of a question file.</summary>
public record RowReport(int Line, string Text, IReadOnlyList<string> Fields,
                        IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings,
                        IReadOnlyList<string>? Topics = null,
                        IReadOnlyList<IReadOnlyList<string>>? TopicGroups = null)   // Puzzel: one list per group; Topics = their union
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>Result of validating a whole file (dry-run). Rows with errors are never imported.</summary>
public record ImportReport(RoundState Round, IReadOnlyList<string> FileErrors, IReadOnlyList<RowReport> Rows,
                           IReadOnlyList<string>? FileWarnings = null)
{
    public int Accepted => FileErrors.Count == 0 ? Rows.Count(r => r.Ok) : 0;
    public int Rejected => Rows.Count - Accepted;
}

/// <summary>
/// C# port of questions/validate_questions.py --check (rules documented in questions/FORMAT.md):
/// format per round, duplicates within the file and against the existing bank.
/// </summary>
public static class QuestionValidator
{
    public const double NearAnswerOverlap = 0.7;   // list rounds
    public const double NearWordOverlap   = 0.6;   // 3-6-9

    public static readonly string[] Topics =
    [
        "geschiedenis", "aardrijkskunde", "natuur", "wetenschap", "techniek", "taal", "sport",
        "muziek", "film/tv", "literatuur", "kunst", "religie/mythologie", "eten en drinken",
        "cultuur", "Nederland en België", "wereld",
    ];

    public static string[] Header(RoundState round) => round switch
    {
        RoundState.Round369  => ["questionText", "correctAnswer"],
        RoundState.OpenDeur  => ["questionText", .. Enumerable.Range(1, 4).Select(i => $"answer{i}")],
        RoundState.Ingelijst => ["questionText", .. Enumerable.Range(1, 10).Select(i => $"answer{i}")],
        RoundState.Finale or RoundState.CollectiefGeheugen
                             => ["questionText", .. Enumerable.Range(1, 5).Select(i => $"answer{i}")],
        RoundState.Puzzel    => ["questionText", .. Enumerable.Range(1, 3).SelectMany(g =>
                                    new[] { $"answer{g}" }.Concat(Enumerable.Range(1, 4).Select(i => $"concept{g}-{i}")))],
        _ => throw new ArgumentException("Not a question round", nameof(round)),
    };

    public static string FileStem(RoundState round) => round switch
    {
        RoundState.Round369 => "round369", RoundState.OpenDeur => "opendeur", RoundState.Puzzel => "puzzel",
        RoundState.Ingelijst => "ingelijst", RoundState.Finale => "finale",
        RoundState.CollectiefGeheugen => "collectiefgeheugen", _ => throw new ArgumentException(null, nameof(round)),
    };

    /// <summary>casefold, accents/punctuation/extra spaces removed.</summary>
    public static string Normalize(string text)
    {
        var d = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return string.Join(' ', Regex.Replace(sb.ToString(), "[^0-9a-z]+", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string First(string answer) => answer.Split(" / ")[0];
    private static HashSet<string> AnswerSet(IEnumerable<string> a) => a.Select(x => Normalize(First(x))).ToHashSet();
    private static HashSet<string> Words(string t) => Normalize(t).Split(' ').Where(w => w.Length > 2).ToHashSet();

    /// <summary>Extra topic column(s) a question file may carry: <c>topics</c>, or for Puzzel <c>topics1..3</c> (one per group).</summary>
    public static string[] TopicColumns(RoundState round) =>
        round == RoundState.Puzzel ? ["topics1", "topics2", "topics3"] : ["topics"];

    public static string[] TopicsFileHeader(RoundState round) =>
        round == RoundState.Puzzel ? ["questionText", "group", "topics"] : ["questionText", "topics"];

    private static string[] SplitTopics(string cell) =>
        cell.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Validates CSV text for a round against the bank (the existing questions of that round).
    /// <paramref name="topicsCsv"/> is an optional second file in the "topics file" format
    /// (<c>questionText,topics</c> / Puzzel: <c>questionText,group,topics</c>); its topics are merged into
    /// rows that have no topics of their own.
    /// </summary>
    public static ImportReport Validate(RoundState round, string csvText, IReadOnlyList<Question> bank, string? topicsCsv = null)
    {
        var fileErrors = new List<string>();
        var reports = new List<RowReport>();
        var header = Header(round);
        var parsed = CsvQuestionSource.ParseCsv(csvText.TrimStart('﻿'));
        if (csvText.StartsWith('﻿')) fileErrors.Add("File starts with a BOM; save as UTF-8 without BOM");
        if (parsed.Count == 0) { fileErrors.Add("Empty file"); return new ImportReport(round, fileErrors, reports); }

        var topicCols = TopicColumns(round);
        var head = parsed[0];
        bool withTopics = head.SequenceEqual(header.Concat(topicCols));
        if (!withTopics && !head.SequenceEqual(header))
        {
            fileErrors.Add($"Header must be: {string.Join(",", header)}[,{string.Join(",", topicCols)}]");
            return new ImportReport(round, fileErrors, reports);
        }

        // optional second file with topics (sidecar format), merged on question text (Puzzel: + group)
        var fileWarnings = new List<string>();
        var sidecar = new Dictionary<string, List<SideTopics>>();
        if (!string.IsNullOrWhiteSpace(topicsCsv))
        {
            var tp = CsvQuestionSource.ParseCsv(topicsCsv.TrimStart('\uFEFF'));
            var tHeader = TopicsFileHeader(round);
            if (tp.Count == 0 || !tp[0].SequenceEqual(tHeader))
            {
                fileErrors.Add($"Topics file header must be: {string.Join(",", tHeader)}");
                return new ImportReport(round, fileErrors, reports);
            }
            for (int i = 1; i < tp.Count; i++)
            {
                var r = tp[i];
                if (r.Count == 1 && r[0].Length == 0) continue;
                if (r.Count != tHeader.Length) { fileWarnings.Add($"topics file line {i + 1}: {r.Count} columns, expected {tHeader.Length}; skipped"); continue; }
                var key = r[0].Trim();
                if (!sidecar.TryGetValue(key, out var list)) sidecar[key] = list = new();
                list.Add(new SideTopics(round == RoundState.Puzzel ? r[1].Trim() : "", SplitTopics(r[^1]), i + 1));
            }
        }

        var puzzel = round == RoundState.Puzzel;
        var bankQ = bank.Select(q => Normalize(q.Text)).ToHashSet();
        var bankSets = bank.Select(q => (Set: AnswerSet(q.Answers), q.Text)).ToList();
        var bankConcepts = puzzel
            ? bank.SelectMany(q => q.Answers.Concat(q.Concepts)).Select(Normalize).ToHashSet()
            : new HashSet<string>();
        var seenQ = new Dictionary<string, int>();
        var seenSets = new List<(HashSet<string> Set, int Line, string Text)>();
        var seenConcepts = new Dictionary<string, int>();

        for (int i = 1; i < parsed.Count; i++)
        {
            var raw = parsed[i];
            int line = i + 1;
            if (raw.Count == 1 && raw[0].Length == 0) continue;   // blank line
            var errors = new List<string>();
            var warnings = new List<string>();
            int cols = header.Length + (withTopics ? topicCols.Length : 0);
            if (raw.Count != cols)
            {
                reports.Add(new RowReport(line, raw.FirstOrDefault() ?? "", raw, [$"{raw.Count} columns, expected {cols}"], []));
                continue;
            }

            var fields = raw.Take(header.Length).ToList();
            for (int c = 0; c < fields.Count; c++)
            {
                if (fields[c].Trim().Length == 0) errors.Add($"empty field {header[c]}");
                else if (fields[c] != fields[c].Trim()) errors.Add($"leading/trailing whitespace in {header[c]}");
                else if (fields[c].Contains("  ")) warnings.Add($"double space in {header[c]}");
            }
            // topics: from the row itself, else from the second file
            var groupTags = new List<string[]>();
            if (withTopics)
                foreach (var cell in raw.Skip(header.Length)) groupTags.Add(SplitTopics(cell));
            else
                for (int g = 0; g < topicCols.Length; g++) groupTags.Add([]);
            if (sidecar.TryGetValue(fields[0].Trim(), out var side) && groupTags.All(g => g.Length == 0))
            {
                if (round != RoundState.Puzzel)
                {
                    groupTags[0] = side.SelectMany(x => x.Tags).Distinct().ToArray();
                    foreach (var x in side) x.Used = true;
                }
                else
                {
                    for (int g = 0; g < 3; g++)
                    {
                        var kw = fields[1 + g * 5];
                        var alts = kw.Split(" / ").Select(a => Normalize(a)).ToHashSet();
                        var hit = side.FirstOrDefault(x => !x.Used && alts.Contains(Normalize(x.Group)));
                        if (hit is null && side.Count == 3 && !side[g].Used)
                        {
                            hit = side[g];   // names differ (typo?): fall back to the position in the file
                            warnings.Add($"topics file: group '{hit.Group}' matched '{kw}' by position");
                        }
                        if (hit is null) continue;
                        hit.Used = true;
                        groupTags[g] = hit.Tags;
                    }
                }
            }
            string[] tags = groupTags.SelectMany(g => g).Distinct().ToArray();
            foreach (var t in tags.Where(t => !Topics.Contains(t))) errors.Add($"unknown topic '{t}'");

            var text = fields[0];
            var rest = fields.Skip(1).ToList();
            if (errors.Count == 0)
            {
                if (round == RoundState.Ingelijst)
                {
                    var keys = rest.Select(a => First(a).ToLowerInvariant()).ToList();
                    if (!keys.SequenceEqual(keys.OrderBy(k => k, StringComparer.Ordinal))) errors.Add("Ingelijst answers are not alphabetical");
                }

                // The story must not give a key term away
                if (round == RoundState.CollectiefGeheugen)
                {
                    if (!Regex.IsMatch(text, @"Wat weet je van [^?!]+\?$"))
                        errors.Add("the story must end with a question 'Wat weet je van ...?'");
                    foreach (var alt in rest.SelectMany(a => a.Split(" / ")))
                        if (text.Contains(alt.Trim(), StringComparison.OrdinalIgnoreCase))
                            errors.Add($"the story contains the key term '{alt.Trim()}'");
                }

                if (puzzel)
                {
                    if (!Regex.IsMatch(text, @"^Puzzel \d+$")) errors.Add("questionText must be 'Puzzel N'");
                    var rowConcepts = new List<string>();
                    for (int g = 0; g < 3; g++)
                    {
                        var keyword = rest[g * 5];
                        var concepts = rest.Skip(g * 5 + 1).Take(4).ToList();
                        foreach (var alt in keyword.Split(" / "))
                            foreach (var c in concepts.Where(c => c.Contains(alt.Trim(), StringComparison.OrdinalIgnoreCase)))
                                errors.Add($"concept '{c}' contains the sought word '{alt}'");
                        foreach (var c in concepts.Prepend(keyword))
                        {
                            var k = Normalize(c);
                            if (bankConcepts.Contains(k)) errors.Add($"concept/keyword '{c}' already in the bank");
                            else if (seenConcepts.TryGetValue(k, out var other)) errors.Add($"concept/keyword '{c}' also on line {other} of this file");
                            seenConcepts.TryAdd(k, line);
                            rowConcepts.Add(k);
                        }
                    }
                    if (rowConcepts.Distinct().Count() != rowConcepts.Count) errors.Add("a concept/keyword occurs twice in this puzzle");
                }
                else
                {
                    var nq = Normalize(text);
                    if (bankQ.Contains(nq)) errors.Add("duplicate question, already in the bank");
                    else if (seenQ.TryGetValue(nq, out var other)) errors.Add($"duplicate question, also on line {other} of this file");
                    seenQ.TryAdd(nq, line);

                    var set = AnswerSet(rest);
                    if (round != RoundState.Round369 && set.Count != rest.Count) errors.Add("duplicate answers in this row");

                    foreach (var (s2, t2, where) in bankSets.Select(b => (b.Set, b.Text, "the bank"))
                                 .Concat(seenSets.Select(s => (s.Set, s.Text, $"line {s.Line} of this file"))))
                    {
                        if (set.SetEquals(s2))
                        {
                            if (round == RoundState.Round369)
                            {
                                var a = Words(text); var b = Words(t2);
                                if (a.Count > 0 && b.Count > 0 && (double)a.Intersect(b).Count() / Math.Min(a.Count, b.Count) >= NearWordOverlap)
                                    warnings.Add($"near-duplicate of {where}: same answer and similar question ({Trunc(t2)})");
                            }
                            else if (Normalize(t2) != nq) errors.Add($"same answer set as {where} ({Trunc(t2)})");
                        }
                        else if (round != RoundState.Round369 && s2.Count > 0 && set.Count > 0)
                        {
                            int shared = set.Intersect(s2).Count();
                            if ((double)shared / Math.Min(set.Count, s2.Count) >= NearAnswerOverlap)
                                warnings.Add($"near-duplicate of {where}: {shared} of {Math.Min(set.Count, s2.Count)} answers shared ({Trunc(t2)})");
                        }
                    }
                    seenSets.Add((set, line, text));
                }
            }
            reports.Add(new RowReport(line, text, fields, errors, warnings, tags,
                round == RoundState.Puzzel ? groupTags.Select(g => (IReadOnlyList<string>)g).ToList() : null));
        }

        if (reports.Count == 0) fileErrors.Add("No data rows");
        foreach (var (text, list) in sidecar)
            foreach (var x in list.Where(x => !x.Used))
                fileWarnings.Add(round == RoundState.Puzzel
                    ? $"topics file line {x.Line}: no matching question/group for '{text}' / '{x.Group}'"
                    : $"topics file line {x.Line}: no matching question for '{Trunc(text)}'");
        var untagged = reports.Count(r => r.Ok && (r.Topics?.Count ?? 0) == 0);
        if (untagged > 0) fileWarnings.Add($"{untagged} question(s) without topics (they count as neutral in the topic balancing)");
        return new ImportReport(round, fileErrors, reports, fileWarnings);
    }

    private sealed class SideTopics(string group, string[] tags, int line)
    {
        public string Group { get; } = group;
        public string[] Tags { get; } = tags;
        public int Line { get; } = line;
        public bool Used { get; set; }
    }

    private static string Trunc(string s) => s.Length > 50 ? s[..50] + "…" : s;
}
