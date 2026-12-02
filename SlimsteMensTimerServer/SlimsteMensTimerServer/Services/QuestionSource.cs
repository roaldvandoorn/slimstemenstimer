using System.Text;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>One question in the admin list.</summary>
public record QuestionListItem(string Key, string Text, IReadOnlyList<string> Answers,
    IReadOnlyList<string> Concepts, string Origin, bool Disabled, bool Used);

/// <summary>How many questions of a round exist and how many have not been used yet.</summary>
public record QuestionPool(int Total, int Unused);

/// <summary>Source of questions for the internal question mode.</summary>
public interface IQuestionSource
{
    /// <summary>True when every round has at least one question loaded.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Draws a random question for the round. Questions never used (server-wide, also across
    /// restarts) and not yet asked in this game come first. When those run out, the used-set of
    /// the round is reset; questions already asked in this game are only repeated as a last resort.
    /// Null when the round has no questions.
    /// </summary>
    Question? Draw(RoundState round, ISet<string>? askedThisGame = null);

    /// <summary>Pool size and number of unused questions of a round.</summary>
    QuestionPool GetPool(RoundState round);

    /// <summary>Forgets which questions have been used (also on disk).</summary>
    void ResetUsed();

    /// <summary>True when the used-set is stored on disk (survives restarts).</summary>
    bool IsPersistent { get; }
}

/// <summary>
/// Reads questions/seed-style CSV files (round369.csv, opendeur.csv, puzzel.csv, ingelijst.csv,
/// finale.csv) once at startup. The used-set is server-wide; with a data directory it is kept in
/// used.json so consecutive games differ even after a restart.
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

    private const string UsedFileName = "used.json";
    private const string DisabledFileName = "disabled.json";

    private readonly string _directory;
    private readonly string? _userDir;
    private readonly string? _disabledPath;
    private readonly HashSet<string> _disabled = new();
    private readonly Dictionary<string, string> _origin = new();   // question key -> "seed" or user file name

    private readonly Dictionary<RoundState, List<Question>> _pools = new();
    private readonly Dictionary<RoundState, Dictionary<string, DateTime>> _used = new();
    private readonly Random _random;
    private readonly ILogger<CsvQuestionSource>? _logger;
    private readonly string? _usedPath;
    private readonly object _lock = new();
    private bool _persistFailed;

    public CsvQuestionSource(string directory, ILogger<CsvQuestionSource>? logger = null,
                             Random? random = null, string? dataDirectory = null)
    {
        _random = random ?? Random.Shared;
        _logger = logger;

        _directory = directory;
        if (!string.IsNullOrWhiteSpace(dataDirectory))
        {
            _userDir = Path.Combine(dataDirectory, "questions");
            _disabledPath = Path.Combine(dataDirectory, DisabledFileName);
        }
        foreach (var (round, _) in Files) _used[round] = new Dictionary<string, DateTime>();
        LoadPools();
        LoadDisabled();

        if (!string.IsNullOrWhiteSpace(dataDirectory))
        {
            _usedPath = Path.Combine(dataDirectory, UsedFileName);
            try
            {
                Directory.CreateDirectory(dataDirectory);
                LoadUsed();
            }
            catch (Exception ex)
            {
                _persistFailed = true;
                logger?.LogWarning(ex, "Data directory {Dir} is not usable; used questions are kept in memory only", dataDirectory);
            }
        }
    }

    public bool IsAvailable => _pools.Values.All(p => p.Any(q => !_disabled.Contains(q.Key)));

    public bool IsPersistent => _usedPath is not null && !_persistFailed;

    public int Count(RoundState round) => _pools.TryGetValue(round, out var p) ? p.Count : 0;

    public QuestionPool GetPool(RoundState round)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var pool)) return new QuestionPool(0, 0);
            var active = pool.Where(q => !_disabled.Contains(q.Key)).ToList();
            return new QuestionPool(active.Count, active.Count(q => !_used[round].ContainsKey(q.Key)));
        }
    }

    public Question? Draw(RoundState round, ISet<string>? askedThisGame = null)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var all)) return null;
            var pool = all.Where(q => !_disabled.Contains(q.Key)).ToList();
            if (pool.Count == 0) return null;
            var used = _used[round];

            List<int> Free() => Enumerable.Range(0, pool.Count)
                .Where(i => !used.ContainsKey(pool[i].Key)
                            && (askedThisGame is null || !askedThisGame.Contains(pool[i].Key)))
                .ToList();

            var free = Free();
            if (free.Count == 0)
            {
                // Pool exhausted: start over, but not with a question of this very game
                used.Clear();
                _logger?.LogInformation("Question pool of {Round} exhausted, used-set reset", round);
                free = Free();
                if (free.Count == 0) free = Enumerable.Range(0, pool.Count).ToList();
            }

            var pick = pool[free[_random.Next(free.Count)]];
            used[pick.Key] = DateTime.UtcNow;
            SaveUsed();
            return Shuffled(round, pick);
        }
    }

    public void ResetUsed()
    {
        lock (_lock)
        {
            foreach (var u in _used.Values) u.Clear();
            SaveUsed();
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

    // ── pools: built-in seed + user files in <data dir>/questions ─────────────

    private void LoadPools()
    {
        lock (_lock)
        {
            _origin.Clear();
            foreach (var (round, file) in Files)
            {
                var pool = new List<Question>();
                var path = Path.Combine(_directory, file);
                try
                {
                    if (File.Exists(path)) pool = Load(round, path);
                    else _logger?.LogWarning("Question file not found: {Path}", path);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Could not read question file {Path}", path);
                }
                foreach (var q in pool) _origin[q.Key] = "seed";

                if (_userDir is not null && Directory.Exists(_userDir))
                {
                    var stem = QuestionValidator.FileStem(round);
                    foreach (var userFile in Directory.GetFiles(_userDir, stem + "*.csv").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        if (userFile.EndsWith(".topics.csv", StringComparison.OrdinalIgnoreCase)) continue;
                        try
                        {
                            var report = QuestionValidator.Validate(round, File.ReadAllText(userFile, Encoding.UTF8), pool);
                            if (report.FileErrors.Count > 0)
                                _logger?.LogWarning("User question file {File} skipped: {Errors}", userFile, string.Join("; ", report.FileErrors));
                            foreach (var row in report.Rows)
                            {
                                if (!row.Ok)
                                {
                                    _logger?.LogWarning("{File} line {Line} skipped: {Errors}", Path.GetFileName(userFile), row.Line, string.Join("; ", row.Errors));
                                    continue;
                                }
                                if (report.FileErrors.Count > 0) continue;
                                var q = ToQuestion(round, row.Fields);
                                pool.Add(q);
                                _origin[q.Key] = Path.GetFileName(userFile);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogError(ex, "Could not read user question file {File}", userFile);
                        }
                    }
                }
                _pools[round] = pool;
            }
        }
        _logger?.LogInformation("Question bank: {Counts}",
            string.Join(", ", _pools.Select(p => $"{p.Key}={p.Value.Count}")));
    }

    /// <summary>Questions of a round as listed in the admin UI.</summary>
    public IReadOnlyList<QuestionListItem> List(RoundState round)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var pool)) return [];
            return pool.Select(q => new QuestionListItem(q.Key, q.Text, q.Answers, q.Concepts,
                _origin.GetValueOrDefault(q.Key, "seed"), _disabled.Contains(q.Key),
                _used[round].ContainsKey(q.Key))).ToList();
        }
    }

    /// <summary>Disables (or enables) a question. Built-in questions can be disabled, never deleted.</summary>
    public bool SetDisabled(RoundState round, string key, bool disabled)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var pool) || pool.All(q => q.Key != key)) return false;
            if (disabled) _disabled.Add(key); else _disabled.Remove(key);
            SaveDisabled();
            return true;
        }
    }

    /// <summary>Validates a CSV file against the current bank without changing anything.</summary>
    public ImportReport PreviewImport(RoundState round, string csvText)
    {
        lock (_lock)
            return QuestionValidator.Validate(round, csvText, _pools.GetValueOrDefault(round) ?? []);
    }

    /// <summary>
    /// Imports the valid rows of a CSV file as a new user file (<c>&lt;data dir&gt;/questions/&lt;round&gt;_import_&lt;time&gt;.csv</c>).
    /// A file with file-level errors (bad header) imports nothing; rows with errors are skipped and reported.
    /// Puzzel numbers are renumbered to continue after the existing puzzles.
    /// </summary>
    public (ImportReport Report, string? File) CommitImport(RoundState round, string csvText)
    {
        if (_userDir is null) throw new InvalidOperationException("No data directory configured");
        lock (_lock)
        {
            var report = QuestionValidator.Validate(round, csvText, _pools.GetValueOrDefault(round) ?? []);
            var good = report.FileErrors.Count == 0 ? report.Rows.Where(r => r.Ok).ToList() : [];
            if (good.Count == 0) return (report, null);

            var rows = good.Select(r => r.Fields.ToList()).ToList();
            if (round == RoundState.Puzzel)
            {
                int next = (_pools[round].Select(q => int.TryParse(q.Text.Replace("Puzzel ", ""), out var n) ? n : 0)
                                          .DefaultIfEmpty(0).Max()) + 1;
                foreach (var r in rows) r[0] = $"Puzzel {next++}";
            }

            Directory.CreateDirectory(_userDir);
            var name = $"{QuestionValidator.FileStem(round)}_import_{DateTime.UtcNow:yyyyMMddHHmmssfff}.csv";
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", QuestionValidator.Header(round).Select(CsvEscape)));
            foreach (var r in rows) sb.AppendLine(string.Join(",", r.Select(CsvEscape)));
            File.WriteAllText(Path.Combine(_userDir, name), sb.ToString(), new UTF8Encoding(false));
            LoadPoolsUnlocked();
            return (report, name);
        }
    }

    private void LoadPoolsUnlocked() => LoadPools();   // Monitor is re-entrant

    private static string CsvEscape(string f) => "\"" + f.Replace("\"", "\"\"") + "\"";

    private void LoadDisabled()
    {
        if (_disabledPath is null || !File.Exists(_disabledPath)) return;
        try
        {
            var keys = System.Text.Json.JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_disabledPath));
            if (keys is not null) foreach (var k in keys) _disabled.Add(k);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Could not read {Path}; no questions are disabled", _disabledPath);
        }
    }

    private void SaveDisabled()
    {
        if (_disabledPath is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_disabledPath)!);
            var tmp = _disabledPath + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(_disabled.Order().ToList()));
            File.Move(tmp, _disabledPath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Could not write {Path}", _disabledPath);
        }
    }

    // ── used.json ────────────────────────────────────────────────────────────

    // { "OpenDeur": { "<question key>": "<last used, UTC>" }, ... }
    private void LoadUsed()
    {
        if (_usedPath is null || !File.Exists(_usedPath)) return;
        try
        {
            var data = System.Text.Json.JsonSerializer
                .Deserialize<Dictionary<string, Dictionary<string, DateTime>>>(File.ReadAllText(_usedPath));
            if (data is null) return;
            foreach (var (name, keys) in data)
            {
                if (!Enum.TryParse<RoundState>(name, out var round) || !_pools.TryGetValue(round, out var pool))
                    continue;
                var existing = pool.Select(q => q.Key).ToHashSet();
                foreach (var (key, at) in keys)
                    if (existing.Contains(key)) _used[round][key] = at;   // drop questions that no longer exist
            }
            _logger?.LogInformation("Used questions restored: {Counts}",
                string.Join(", ", _used.Select(u => $"{u.Key}={u.Value.Count}")));
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Could not read {Path}; starting with an empty used-set", _usedPath);
        }
    }

    // Atomic: write a temp file, then replace. Failure is logged once and never breaks the game.
    private void SaveUsed()
    {
        if (_usedPath is null || _persistFailed) return;
        try
        {
            var data = _used.ToDictionary(u => u.Key.ToString(), u => u.Value);
            var tmp = _usedPath + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(data));
            File.Move(tmp, _usedPath, overwrite: true);
        }
        catch (Exception ex)
        {
            _persistFailed = true;
            _logger?.LogWarning(ex, "Could not write {Path}; used questions are kept in memory only", _usedPath);
        }
    }

    /// <summary>Stable identity of a question: hash of round, text, answers and concepts.</summary>
    public static string MakeKey(RoundState round, string text, IEnumerable<string> answers, IEnumerable<string> concepts)
    {
        var raw = string.Join("\u001f", new[] { round.ToString(), text }.Concat(answers).Append("|").Concat(concepts));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(raw)))[..16];
    }

    // ── CSV loading ──────────────────────────────────────────────────────────

    private static List<Question> Load(RoundState round, string path)
        => ParseCsv(File.ReadAllText(path, Encoding.UTF8)).Skip(1).Where(r => r.Count > 1)
            .Select(r => ToQuestion(round, r)).ToList();

    private static Question ToQuestion(RoundState round, IReadOnlyList<string> r)
    {
        switch (round)
        {
            case RoundState.Round369:
                return new Question(r[0], [r[1]], [], [], MakeKey(round, r[0], [r[1]], []));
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
                return new Question(r[0], answers, concepts, groups, MakeKey(round, r[0], answers, concepts));
            }
            default:
                var list = r.Skip(1).ToList();
                return new Question(r[0], list, [], [], MakeKey(round, r[0], list, []));
        }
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
