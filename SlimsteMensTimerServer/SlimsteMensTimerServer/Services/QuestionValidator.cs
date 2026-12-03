using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>Result for one data row of a question file.</summary>
public record RowReport(int Line, string Text, IReadOnlyList<string> Fields,
                        IReadOnlyList<string> Errors, IReadOnlyList<string> Warnings,
                        IReadOnlyList<string>? Topics = null)
{
    public bool Ok => Errors.Count == 0;
}

/// <summary>Result of validating a whole file (dry-run). Rows with errors are never imported.</summary>
public record ImportReport(RoundState Round, IReadOnlyList<string> FileErrors, IReadOnlyList<RowReport> Rows)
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
        RoundState.Finale    => ["questionText", .. Enumerable.Range(1, 5).Select(i => $"answer{i}")],
        RoundState.Puzzel    => ["questionText", .. Enumerable.Range(1, 3).SelectMany(g =>
                                    new[] { $"answer{g}" }.Concat(Enumerable.Range(1, 4).Select(i => $"concept{g}-{i}")))],
        _ => throw new ArgumentException("Not a question round", nameof(round)),
    };

    public static string FileStem(RoundState round) => round switch
    {
        RoundState.Round369 => "round369", RoundState.OpenDeur => "opendeur", RoundState.Puzzel => "puzzel",
        RoundState.Ingelijst => "ingelijst", RoundState.Finale => "finale", _ => throw new ArgumentException(null, nameof(round)),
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

    /// <summary>Validates CSV text for a round against the bank (the existing questions of that round).</summary>
    public static ImportReport Validate(RoundState round, string csvText, IReadOnlyList<Question> bank)
    {
        var fileErrors = new List<string>();
        var reports = new List<RowReport>();
        var header = Header(round);
        var parsed = CsvQuestionSource.ParseCsv(csvText.TrimStart('﻿'));
        if (csvText.StartsWith('﻿')) fileErrors.Add("File starts with a BOM; save as UTF-8 without BOM");
        if (parsed.Count == 0) { fileErrors.Add("Empty file"); return new ImportReport(round, fileErrors, reports); }

        var head = parsed[0];
        bool withTopics = head.SequenceEqual(header.Append("topics"));
        if (!withTopics && !head.SequenceEqual(header))
        {
            fileErrors.Add($"Header must be: {string.Join(",", header)}[,topics]");
            return new ImportReport(round, fileErrors, reports);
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
            int cols = header.Length + (withTopics ? 1 : 0);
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
            string[] tags = [];
            if (withTopics)
            {
                tags = raw[^1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                foreach (var t in tags.Where(t => !Topics.Contains(t))) errors.Add($"unknown topic '{t}'");
            }

            var text = fields[0];
            var rest = fields.Skip(1).ToList();
            if (errors.Count == 0)
            {
                if (round == RoundState.Ingelijst)
                {
                    var keys = rest.Select(a => First(a).ToLowerInvariant()).ToList();
                    if (!keys.SequenceEqual(keys.OrderBy(k => k, StringComparer.Ordinal))) errors.Add("Ingelijst answers are not alphabetical");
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
            reports.Add(new RowReport(line, text, fields, errors, warnings, tags));
        }

        if (reports.Count == 0) fileErrors.Add("No data rows");
        return new ImportReport(round, fileErrors, reports);
    }

    private static string Trunc(string s) => s.Length > 50 ? s[..50] + "…" : s;
}
