using System.Text;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>Source of questions for the internal question mode.</summary>
public interface IQuestionSource
{
    /// <summary>True when every round has at least one question loaded.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Draws a random question for the round. Unused questions come first; the used-set of a
    /// round is reset only when its pool is exhausted. Null when the round has no questions.
    /// </summary>
    Question? Draw(RoundState round);
}

/// <summary>
/// Reads questions/seed-style CSV files (round369.csv, opendeur.csv, puzzel.csv, ingelijst.csv,
/// finale.csv) once at startup. The used-set is server-wide and in memory, so consecutive games
/// on the same server run get different questions.
/// </summary>
public class CsvQuestionSource : IQuestionSource
{
    private static readonly (RoundState Round, string File)[] Files =
    [
        (RoundState.Round369,  "round369.csv"),
        (RoundState.OpenDeur,  "opendeur.csv"),
        (RoundState.Puzzel,    "puzzel.csv"),
        (RoundState.Ingelijst, "ingelijst.csv"),
        (RoundState.Finale,    "finale.csv"),
    ];

    private readonly Dictionary<RoundState, List<Question>> _pools = new();
    private readonly Dictionary<RoundState, HashSet<int>> _used = new();
    private readonly Random _random;
    private readonly object _lock = new();

    public CsvQuestionSource(string directory, ILogger<CsvQuestionSource>? logger = null, Random? random = null)
    {
        _random = random ?? Random.Shared;

        foreach (var (round, file) in Files)
        {
            var path = Path.Combine(directory, file);
            var pool = new List<Question>();
            try
            {
                if (File.Exists(path))
                    pool = Load(round, path);
                else
                    logger?.LogWarning("Question file not found: {Path}", path);
            }
            catch (Exception ex)
            {
                logger?.LogError(ex, "Could not read question file {Path}", path);
            }
            _pools[round] = pool;
            _used[round]  = new HashSet<int>();
        }

        logger?.LogInformation("Question bank: {Counts}",
            string.Join(", ", _pools.Select(p => $"{p.Key}={p.Value.Count}")));
    }

    public bool IsAvailable => _pools.Values.All(p => p.Count > 0);

    public int Count(RoundState round) => _pools.TryGetValue(round, out var p) ? p.Count : 0;

    public Question? Draw(RoundState round)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var pool) || pool.Count == 0) return null;
            var used = _used[round];
            if (used.Count >= pool.Count) used.Clear();   // pool exhausted: start over

            var free = Enumerable.Range(0, pool.Count).Where(i => !used.Contains(i)).ToList();
            var pick = free[_random.Next(free.Count)];
            used.Add(pick);
            return Shuffled(round, pool[pick]);
        }
    }

    // Puzzel: the 12 concepts are stored per group; the board shows them in random order.
    private Question Shuffled(RoundState round, Question q)
    {
        if (round != RoundState.Puzzel) return q;
        var idx = Enumerable.Range(0, q.Concepts.Count).OrderBy(_ => _random.Next()).ToList();
        return q with
        {
            Concepts      = idx.Select(i => q.Concepts[i]).ToList(),
            ConceptGroups = idx.Select(i => q.ConceptGroups[i]).ToList(),
        };
    }

    // ── CSV loading ──────────────────────────────────────────────────────────

    private static List<Question> Load(RoundState round, string path)
    {
        var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8)).Skip(1).Where(r => r.Count > 1).ToList();
        var result = new List<Question>();
        foreach (var r in rows)
        {
            switch (round)
            {
                case RoundState.Round369:
                    result.Add(new Question(r[0], [r[1]], [], []));
                    break;
                case RoundState.Puzzel:
                {
                    // questionText, then 3 × [keyword, concept1..4]
                    var answers = new List<string>();
                    var concepts = new List<string>();
                    var groups = new List<int>();
                    for (int g = 0; g < 3; g++)
                    {
                        answers.Add(r[1 + g * 5]);
                        for (int c = 1; c <= 4; c++)
                        {
                            concepts.Add(r[1 + g * 5 + c]);
                            groups.Add(g);
                        }
                    }
                    result.Add(new Question(r[0], answers, concepts, groups));
                    break;
                }
                default:
                    result.Add(new Question(r[0], r.Skip(1).ToList(), [], []));
                    break;
            }
        }
        return result;
    }

    /// <summary>Minimal RFC 4180 parser: quoted fields, "" escapes, commas and newlines in quotes.</summary>
    public static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(ch);
            }
            else if (ch == '"') inQuotes = true;
            else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (ch == '\n' || ch == '\r')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = new List<string>();
            }
            else field.Append(ch);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }
}
