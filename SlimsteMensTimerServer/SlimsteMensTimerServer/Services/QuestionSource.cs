using System.Text;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>One question in the admin list.</summary>
public record QuestionListItem(string Key, string Text, IReadOnlyList<string> Answers,
    IReadOnlyList<string> Concepts, string Origin, bool Disabled, bool Used,
    IReadOnlyList<IReadOnlyList<string>> Topics);

/// <summary>Outcome of creating/updating a single question.</summary>
public record SaveResult(RowReport Report, string? Key, bool Saved);

/// <summary>How many questions of a round exist and how many have not been used yet.</summary>
public record QuestionPool(int Total, int Unused);

/// <summary>
/// How often each topic was drawn in the current round and in the whole game; used to prefer topics that
/// have not come up yet (soft preference, see <see cref="CsvQuestionSource.Draw"/>).
/// </summary>
public class TopicTally
{
    public Dictionary<string, int> Round { get; } = new();
    public Dictionary<string, int> Game { get; } = new();

    public void StartRound() => Round.Clear();

    public void Add(IEnumerable<string> topics)
    {
        foreach (var t in topics.Distinct())
        {
            Round[t] = Round.GetValueOrDefault(t) + 1;
            Game[t] = Game.GetValueOrDefault(t) + 1;
        }
    }
}

/// <summary>Something in a user question file that was not loaded. Line 0 = the whole file.</summary>
public record SkippedRow(string File, int Line, string Errors);

/// <summary>Who made a picture of De Galerij and under which licence (attribution page).</summary>
public record PictureCredit(string Answer, string Author, string License, string LicenseUrl, string Source);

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
    Question? Draw(RoundState round, ISet<string>? askedThisGame = null, TopicTally? tally = null);

    /// <summary>Disables (or enables) a question; a disabled question is never drawn. False = unknown.</summary>
    bool SetDisabled(RoundState round, string key, bool disabled);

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
        (RoundState.CollectiefGeheugen, "collectiefgeheugen.csv"),
        (RoundState.Galerij,   GalleryFile),
        (RoundState.Finale,    "finale.csv"),
    ];

    private const string GalleryFile = "galerij.csv";
    private const string UsedFileName = "used.json";
    private const string DisabledFileName = "disabled.json";

    private readonly string _directory;
    private readonly string? _userDir;
    private readonly string? _disabledPath;
    private readonly HashSet<string> _disabled = new();
    private string? _topicOverridesPath;   // <data dir>/topics.json: topics of built-in questions (key -> tags)
    private Dictionary<string, List<List<string>>> _topicOverrides = new();
    private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<string>>> _seedTopics = new();   // as shipped, before overrides
    private readonly Dictionary<string, string> _origin = new();   // question key -> "seed" or user file name
    private readonly Dictionary<string, List<SkippedRow>> _skipped = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<IReadOnlyList<string>>> _topics = new();   // user questions: tags (Puzzel: per group)

    private readonly Dictionary<RoundState, List<Question>> _pools = new();
    private readonly Dictionary<RoundState, Dictionary<string, DateTime>> _used = new();
    private readonly Random _random;
    private readonly ILogger<CsvQuestionSource>? _logger;
    private readonly string? _usedPath;
    private readonly object _lock = new();
    private readonly List<PictureCredit> _credits = new();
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
            _topicOverridesPath = Path.Combine(dataDirectory, "topics.json");
            try
            {
                if (File.Exists(_topicOverridesPath))
                    _topicOverrides = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, List<List<string>>>>(
                        File.ReadAllText(_topicOverridesPath)) ?? new();
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Could not read {Path}; no topics for built-in questions", _topicOverridesPath);
            }
        }
        foreach (var (round, _) in Files) _used[round] = new Dictionary<string, DateTime>();
        LoadDisabled();   // before the pools: disabled built-in questions do not count as duplicates of their edited copy
        LoadPools();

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

    // Without picture sets the other rounds still work; De Galerij is then skipped
    public bool IsAvailable => _pools.Where(p => p.Key != RoundState.Galerij)
        .All(p => p.Value.Any(q => !_disabled.Contains(q.Key)));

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

    /// <summary>The makers of the pictures of De Galerij, as listed in galerij.csv.</summary>
    public IReadOnlyList<PictureCredit> PictureCredits { get { lock (_lock) return _credits.ToList(); } }

    /// <summary>When true, <see cref="Draw"/> prefers questions whose topics have not come up yet in the round.</summary>
    public bool TopicBalance { get; set; } = true;

    private IReadOnlyList<string> TopicsOf(string key) =>
        _topics.TryGetValue(key, out var groups) ? groups.SelectMany(g => g).Distinct().ToList() : [];

    /// <summary>
    /// Among the candidate indexes, keeps those with the lowest topic score: the sum over the question's topics of
    /// how often each was drawn this round (ties: in this game). Questions without topics count as neutral, they tie
    /// with the best-scoring tagged question. Never empties the list.
    /// </summary>
    private List<int> Balanced(List<Question> pool, List<int> candidates, TopicTally tally)
    {
        var scored = candidates.Select(i =>
        {
            var topics = TopicsOf(pool[i].Key);
            return (Index: i, Tagged: topics.Count > 0,
                    Round: topics.Sum(t => tally.Round.GetValueOrDefault(t)),
                    Game: topics.Sum(t => tally.Game.GetValueOrDefault(t)));
        }).ToList();
        var tagged = scored.Where(x => x.Tagged).ToList();
        if (tagged.Count == 0) return candidates;
        var best = tagged.Min(x => (x.Round, x.Game));
        return scored.Where(x => !x.Tagged || (x.Round, x.Game) == best).Select(x => x.Index).ToList();
    }

    public Question? Draw(RoundState round, ISet<string>? askedThisGame = null, TopicTally? tally = null)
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

            var candidates = TopicBalance && tally is not null ? Balanced(pool, free, tally) : free;
            var pick = pool[candidates[_random.Next(candidates.Count)]];
            tally?.Add(TopicsOf(pick.Key));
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

    // The order in play is random (#36): the answers, never in alphabetical order, and for Puzzel
    // also the 12 concepts, which are stored per group. The stored question and its key do not change.
    private Question Shuffled(RoundState round, Question q)
    {
        var order = Permutation(q.Answers.Count);
        while (q.Answers.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1
               && IsAlphabetical(order.Select(i => q.Answers[i])))
            order = Permutation(q.Answers.Count);
        var drawn = q with { Answers = order.Select(i => q.Answers[i]).ToList() };
        if (q.Pictures is not null)   // the pictures keep their answers
            return drawn with { Pictures = order.Select(i => q.Pictures[i]).ToList() };
        if (round != RoundState.Puzzel) return drawn;

        var idx = Permutation(q.Concepts.Count);
        return drawn with
        {
            Concepts      = idx.Select(i => q.Concepts[i]).ToList(),
            ConceptGroups = idx.Select(i => order.IndexOf(q.ConceptGroups[i])).ToList(),   // keywords moved too
        };
    }

    private List<int> Permutation(int count) => Enumerable.Range(0, count).OrderBy(_ => _random.Next()).ToList();

    private static bool IsAlphabetical(IEnumerable<string> answers)
        => answers.SequenceEqual(answers.OrderBy(a => a, StringComparer.OrdinalIgnoreCase));

    // ── pools: built-in seed + user files in <data dir>/questions ─────────────

    private void LoadPools()
    {
        lock (_lock)
        {
            _origin.Clear();
            _skipped.Clear();
            _topics.Clear();
            _seedTopics.Clear();
            foreach (var (round, file) in Files)
            {
                if (round == RoundState.Galerij)
                {
                    _pools[round] = LoadGallery();
                    foreach (var q in _pools[round]) _origin[q.Key] = "seed";
                    continue;
                }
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
                LoadSeedTopics(round, pool);

                if (_userDir is not null && Directory.Exists(_userDir))
                {
                    var stem = QuestionValidator.FileStem(round);
                    foreach (var userFile in Directory.GetFiles(_userDir, stem + "*.csv").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    {
                        if (userFile.EndsWith(".topics.csv", StringComparison.OrdinalIgnoreCase)) continue;
                        try
                        {
                            var puzzelTopics = round == RoundState.Puzzel ? ReadPuzzelTopics(userFile) : new();
                            var report = QuestionValidator.Validate(round, File.ReadAllText(userFile, Encoding.UTF8), pool.Where(q => !_disabled.Contains(q.Key)).ToList());
                            if (report.FileErrors.Count > 0)
                            {
                                _logger?.LogWarning("User question file {File} skipped: {Errors}", userFile, string.Join("; ", report.FileErrors));
                                Skip(userFile, 0, report.FileErrors);
                            }
                            foreach (var row in report.Rows)
                            {
                                if (!row.Ok)
                                {
                                    _logger?.LogWarning("{File} line {Line} skipped: {Errors}", Path.GetFileName(userFile), row.Line, string.Join("; ", row.Errors));
                                    Skip(userFile, row.Line, row.Errors);
                                    continue;
                                }
                                if (report.FileErrors.Count > 0) continue;
                                var q = ToQuestion(round, row.Fields);
                                pool.Add(q);
                                _origin[q.Key] = Path.GetFileName(userFile);
                                if (round == RoundState.Puzzel)
                                {
                                    var groups = row.TopicGroups is { Count: 3 } own && own.Any(g => g.Count > 0)
                                        ? own.ToList()
                                        : Enumerable.Range(0, 3)
                                            .Select(g => (IReadOnlyList<string>)puzzelTopics.GetValueOrDefault((q.Text, q.Answers[g]), []))
                                            .ToList();
                                    if (groups.Any(g => g.Count > 0)) _topics[q.Key] = groups;
                                }
                                else if (row.Topics is { Count: > 0 })
                                    _topics[q.Key] = [row.Topics];
                            }
                        }
                        catch (Exception ex)
                        {
                            Skip(userFile, 0, [ex.Message]);
                            _logger?.LogError(ex, "Could not read user question file {File}", userFile);
                        }
                    }
                }
                _pools[round] = pool;
            }
            foreach (var (key, tags) in _topicOverrides)
                if (_origin.GetValueOrDefault(key) == "seed")
                {
                    if (tags.Any(g => g.Count > 0)) _topics[key] = tags.Select(g => (IReadOnlyList<string>)g).ToList();
                    else _topics.Remove(key);   // an explicit "no topics"
                }
        }
        _logger?.LogInformation("Question bank: {Counts}",
            string.Join(", ", _pools.Select(p => $"{p.Key}={p.Value.Count}")));
    }

    /// <summary>
    /// The picture sets of De Galerij: <c>galerij/galerij.csv</c> (next to the seed files, or beside
    /// their folder in the repository), one row per picture: <c>set,theme,nr,answer,file,…</c>; an
    /// optional tenth column <c>instruction</c> (first row of a set) is read to the quizmaster.
    /// A set needs exactly 8 pictures that exist; anything else is left out.
    /// </summary>
    private List<Question> LoadGallery()
    {
        var folder = new[] { Path.Combine(_directory, "galerij"), Path.Combine(_directory, "..", "galerij") }
            .Select(Path.GetFullPath)
            .FirstOrDefault(f => File.Exists(Path.Combine(f, GalleryFile)));
        if (folder is null)
        {
            _logger?.LogWarning("No picture sets found for De Galerij");
            return [];
        }

        var pool = new List<Question>();
        _credits.Clear();
        try
        {
            var rows = ParseCsv(File.ReadAllText(Path.Combine(folder, GalleryFile), Encoding.UTF8))
                .Skip(1).Where(r => r.Count > 4);
            foreach (var set in rows.GroupBy(r => r[0]))
            {
                var answers = set.Select(r => r[3]).ToList();
                var pictures = set.Select(r => Path.GetFullPath(Path.Combine(folder, r[4]))).ToList();
                if (answers.Count != RoundService.GalleryPictures || !pictures.All(File.Exists))
                {
                    _logger?.LogWarning("Picture set {Set} skipped: it needs {Count} existing pictures",
                        set.Key, RoundService.GalleryPictures);
                    continue;
                }
                _credits.AddRange(set.Where(r => r.Count > 8).Select(r =>
                    new PictureCredit(RoundService.FirstAlternative(r[3]), r[5], r[6], r[7], r[8])));
                var theme = set.First()[1];
                pool.Add(new Question(theme, answers, [], [],
                    MakeKey(RoundState.Galerij, set.Key, answers, []), pictures,
                    set.First().Count > 9 && set.First()[9].Length > 0 ? set.First()[9] : null));
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Could not read the picture sets in {Folder}", folder);
        }
        return pool;
    }

    /// <summary>
    /// Topics of the built-in questions: <c>&lt;stem&gt;.topics.csv</c> next to the seed file
    /// (<c>questionText,topics</c>; Puzzel: <c>questionText,group,topics</c>). Missing file = no topics.
    /// </summary>
    private void LoadSeedTopics(RoundState round, List<Question> pool)
    {
        var path = Path.Combine(_directory, QuestionValidator.FileStem(round) + ".topics.csv");
        if (!File.Exists(path)) return;
        try
        {
            var rows = ParseCsv(File.ReadAllText(path, Encoding.UTF8)).Skip(1).Where(r => r.Count > 1).ToList();
            static IReadOnlyList<string> Tags(string cell) => cell
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(t => QuestionValidator.Topics.Contains(t)).ToList();
            if (round == RoundState.Puzzel)
            {
                var map = rows.Where(r => r.Count == 3).ToDictionary(r => (r[0], r[1]), r => Tags(r[2]));
                foreach (var q in pool)
                {
                    var groups = Enumerable.Range(0, 3)
                        .Select(g => map.GetValueOrDefault((q.Text, q.Answers[g]), []))
                        .ToList();
                    if (groups.Any(g => g.Count > 0)) { _topics[q.Key] = groups; _seedTopics[q.Key] = groups; }
                }
            }
            else
            {
                var map = rows.Where(r => r.Count == 2).GroupBy(r => r[0]).ToDictionary(g => g.Key, g => Tags(g.Last()[1]));
                foreach (var q in pool)
                    if (map.TryGetValue(q.Text, out var tags) && tags.Count > 0) { _topics[q.Key] = [tags]; _seedTopics[q.Key] = [tags]; }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Could not read topics file {Path}", path);
        }
    }

    /// <summary>Questions of a round as listed in the admin UI.</summary>
    public IReadOnlyList<QuestionListItem> List(RoundState round)
    {
        lock (_lock)
        {
            if (!_pools.TryGetValue(round, out var pool)) return [];
            return pool.Select(q => new QuestionListItem(q.Key, q.Text, q.Answers, q.Concepts,
                _origin.GetValueOrDefault(q.Key, "seed"), _disabled.Contains(q.Key),
                _used[round].ContainsKey(q.Key),
                _topics.GetValueOrDefault(q.Key, []))).ToList();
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
    public ImportReport PreviewImport(RoundState round, string csvText, string? topicsCsv = null)
    {
        lock (_lock)
            return QuestionValidator.Validate(round, csvText, _pools.GetValueOrDefault(round) ?? [], topicsCsv);
    }

    /// <summary>
    /// Imports the valid rows of a CSV file as a new user file (<c>&lt;data dir&gt;/questions/&lt;round&gt;_import_&lt;time&gt;.csv</c>).
    /// A file with file-level errors (bad header) imports nothing; rows with errors are skipped and reported.
    /// Puzzel numbers are renumbered to continue after the existing puzzles.
    /// </summary>
    public (ImportReport Report, string? File) CommitImport(RoundState round, string csvText, string? topicsCsv = null)
    {
        if (_userDir is null) throw new InvalidOperationException("No data directory configured");
        lock (_lock)
        {
            var report = QuestionValidator.Validate(round, csvText, _pools.GetValueOrDefault(round) ?? [], topicsCsv);
            var good = report.FileErrors.Count == 0 ? report.Rows.Where(r => r.Ok).ToList() : [];
            if (good.Count == 0) return (report, null);

            int next = round == RoundState.Puzzel ? NextPuzzelNumber() : 0;
            var rows = new List<(Question Question, IReadOnlyList<IReadOnlyList<string>> Topics)>();
            foreach (var r in good)
            {
                var fields = r.Fields.ToList();
                if (round == RoundState.Puzzel) fields[0] = $"Puzzel {next++}";
                IReadOnlyList<IReadOnlyList<string>> tags = round == RoundState.Puzzel
                    ? (r.TopicGroups ?? [])
                    : (r.Topics is { Count: > 0 } ? [r.Topics] : []);
                if (tags.All(g => g.Count == 0)) tags = [];
                rows.Add((ToQuestion(round, fields), tags));
            }

            var name = $"{QuestionValidator.FileStem(round)}_import_{DateTime.UtcNow:yyyyMMddHHmmssfff}.csv";
            WriteUserFile(round, name, rows);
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

    private void SaveTopicOverrides()
    {
        if (_topicOverridesPath is null) return;
        try
        {
            if (_topicOverrides.Count == 0) { if (File.Exists(_topicOverridesPath)) File.Delete(_topicOverridesPath); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(_topicOverridesPath)!);
            var tmp = _topicOverridesPath + ".tmp";
            File.WriteAllText(tmp, System.Text.Json.JsonSerializer.Serialize(_topicOverrides));
            File.Move(tmp, _topicOverridesPath, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Could not write {Path}", _topicOverridesPath);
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

    // ── single-question create / update / delete (Phase 12b) ──────────────────

    private static string TopicsPath(string csvPath) => Path.ChangeExtension(csvPath, null) + ".topics.csv";

    private static Dictionary<(string, string), IReadOnlyList<string>> ReadPuzzelTopics(string csvPath)
    {
        var result = new Dictionary<(string, string), IReadOnlyList<string>>();
        var path = TopicsPath(csvPath);
        if (!File.Exists(path)) return result;
        foreach (var r in ParseCsv(File.ReadAllText(path, Encoding.UTF8)).Skip(1).Where(r => r.Count == 3))
            result[(r[0], r[1])] = r[2].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                       .Where(t => QuestionValidator.Topics.Contains(t)).ToList();
        return result;
    }

    /// <summary>Column values of a question in file order (the inverse of <see cref="ToQuestion"/>).</summary>
    private static List<string> ToFields(RoundState round, Question q)
    {
        var f = new List<string> { q.Text };
        if (round == RoundState.Puzzel)
            for (int g = 0; g < 3; g++) { f.Add(q.Answers[g]); f.AddRange(q.Concepts.Skip(g * 4).Take(4)); }
        else f.AddRange(q.Answers);
        return f;
    }

    private static List<List<string>> CleanTopics(RoundState round, IReadOnlyList<IReadOnlyList<string>>? topics)
    {
        int n = round == RoundState.Puzzel ? 3 : 1;
        var result = new List<List<string>>();
        for (int i = 0; i < n; i++)
            result.Add((topics is not null && i < topics.Count ? topics[i] : [])
                .Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList());
        return result;
    }

    private int NextPuzzelNumber() =>
        _pools[RoundState.Puzzel].Select(q => int.TryParse(q.Text.Replace("Puzzel ", ""), out var n) ? n : 0)
                                 .DefaultIfEmpty(0).Max() + 1;

    // Puzzel: the number is automatic (create) or kept (edit)
    private List<string> Prepare(RoundState round, IReadOnlyList<string> fields, string? editKey)
    {
        var f = fields.Select(x => x ?? "").ToList();
        if (round == RoundState.Puzzel)
        {
            var original = editKey is null ? null : _pools[round].FirstOrDefault(q => q.Key == editKey);
            if (f.Count > 0) f[0] = original?.Text ?? $"Puzzel {NextPuzzelNumber()}";
        }
        return f;
    }

    /// <summary>Validates one question (create, or edit when <paramref name="editKey"/> is given: that question is left out of the duplicate check).</summary>
    public RowReport ValidateOne(RoundState round, IReadOnlyList<string> fields,
                                 IReadOnlyList<IReadOnlyList<string>>? topics, string? editKey = null)
    {
        lock (_lock)
        {
            var header = QuestionValidator.Header(round);
            var clean = CleanTopics(round, topics);
            var f = Prepare(round, fields, editKey);
            if (f.Count != header.Length)
                return new RowReport(2, f.FirstOrDefault() ?? "", f, [$"{f.Count} fields, expected {header.Length}"], []);

            var withTopics = round != RoundState.Puzzel && clean[0].Count > 0;
            var csv = string.Join(",", header.Select(CsvEscape).Concat(withTopics ? [CsvEscape("topics")] : [])) + "\n" +
                      string.Join(",", f.Select(CsvEscape).Concat(withTopics ? [CsvEscape(string.Join(";", clean[0]))] : [])) + "\n";
            var bank = (_pools.GetValueOrDefault(round) ?? []).Where(q => q.Key != editKey).ToList();
            var report = QuestionValidator.Validate(round, csv, bank);
            if (report.FileErrors.Count > 0)
                return new RowReport(2, f[0], f, report.FileErrors, []);
            var row = report.Rows[0];
            if (round == RoundState.Puzzel)
            {
                var bad = clean.SelectMany(g => g).Where(t => !QuestionValidator.Topics.Contains(t)).Distinct().ToList();
                if (bad.Count > 0) row = row with { Errors = row.Errors.Concat(bad.Select(t => $"unknown topic '{t}'")).ToList() };
            }
            return row;
        }
    }

    public SaveResult Create(RoundState round, IReadOnlyList<string> fields, IReadOnlyList<IReadOnlyList<string>>? topics)
        => Save(round, null, fields, topics);

    /// <summary>
    /// Replaces a question. A user question is rewritten in its own file; a built-in question stays
    /// untouched: a modified copy is added (to the _handmatig file) and the original is disabled.
    /// The changed question gets a new key, so its "used" mark is gone.
    /// </summary>
    public SaveResult Update(RoundState round, string key, IReadOnlyList<string> fields, IReadOnlyList<IReadOnlyList<string>>? topics)
        => Save(round, key, fields, topics);

    private SaveResult Save(RoundState round, string? editKey, IReadOnlyList<string> fields, IReadOnlyList<IReadOnlyList<string>>? topics)
    {
        if (_userDir is null) throw new InvalidOperationException("No data directory configured");
        lock (_lock)
        {
            if (editKey is not null && !_pools[round].Any(q => q.Key == editKey))
                throw new KeyNotFoundException(editKey);

            var report = ValidateOne(round, fields, topics, editKey);
            if (!report.Ok) return new SaveResult(report, null, false);

            var q = ToQuestion(round, report.Fields);
            var clean = CleanTopics(round, topics);
            var tagList = (IReadOnlyList<IReadOnlyList<string>>)(clean.Any(g => g.Count > 0)
                ? clean.Select(g => (IReadOnlyList<string>)g).ToList() : []);

            var seedEdit = editKey is not null && _origin[editKey] == "seed";
            // Built-in question with unchanged text/answers (only topics edited): a copy would get the same key
            // as the original, so the topics are stored as an override in topics.json instead.
            if (seedEdit && q.Key == editKey)
            {
                var shipped = _seedTopics.GetValueOrDefault(editKey!, []);
                bool same = shipped.Count == tagList.Count && shipped.Zip(tagList).All(z => z.First.SequenceEqual(z.Second))
                            || (shipped.Count == 0 && tagList.Count == 0);
                if (same) _topicOverrides.Remove(editKey!);
                else _topicOverrides[editKey!] = tagList.Select(g => g.ToList()).ToList();   // may be empty: "no topics"
                
                SaveTopicOverrides();
                LoadPools();
                return new SaveResult(report, q.Key, true);
            }
            var file = editKey is not null && !seedEdit ? _origin[editKey] : $"{QuestionValidator.FileStem(round)}_handmatig.csv";

            var rows = RowsOf(round, file);
            if (editKey is not null && !seedEdit)
                rows[rows.FindIndex(r => r.Question.Key == editKey)] = (q, tagList);
            else
                rows.Add((q, tagList));

            WriteUserFile(round, file, rows);

            var changed = false;
            if (editKey is not null) changed = seedEdit ? _disabled.Add(editKey) : _disabled.Remove(editKey);
            if (changed) SaveDisabled();
            LoadPools();
            return new SaveResult(report, q.Key, true);
        }
    }

    /// <summary>Deletes a user question (built-in questions can only be disabled).</summary>
    public bool Delete(RoundState round, string key)
    {
        if (_userDir is null) throw new InvalidOperationException("No data directory configured");
        lock (_lock)
        {
            if (!_origin.TryGetValue(key, out var file) || file == "seed" || !_pools[round].Any(q => q.Key == key))
                return false;
            var rows = RowsOf(round, file).Where(r => r.Question.Key != key).ToList();
            WriteUserFile(round, file, rows);
            if (_disabled.Remove(key)) SaveDisabled();
            LoadPools();
            return true;
        }
    }

    private List<(Question Question, IReadOnlyList<IReadOnlyList<string>> Topics)> RowsOf(RoundState round, string file)
        => _pools[round].Where(q => _origin.GetValueOrDefault(q.Key) == file)
                        .Select(q => (q, _topics.GetValueOrDefault(q.Key, []))).ToList();

    // Atomic (temp + move). A file without rows is removed. Non-Puzzel: a topics column when any row has topics;
    // Puzzel: per-group topics in <file>.topics.csv.
    private void WriteUserFile(RoundState round, string file, List<(Question Question, IReadOnlyList<IReadOnlyList<string>> Topics)> rows)
    {
        Directory.CreateDirectory(_userDir!);
        var path = Path.Combine(_userDir!, file);
        var topicsPath = TopicsPath(path);
        // Rows that were not loaded are not in `rows` and would be lost: keep a copy of the file
        if (_skipped.ContainsKey(file))
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
            foreach (var f in new[] { path, topicsPath })
                if (File.Exists(f)) File.Copy(f, $"{f}.{stamp}.bak");
        }
        void Write(string target, string text)
        {
            var tmp = target + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            File.Move(tmp, target, overwrite: true);
        }

        if (rows.Count == 0)
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(topicsPath)) File.Delete(topicsPath);
            return;
        }

        var header = QuestionValidator.Header(round).ToList();
        var withTopics = round != RoundState.Puzzel && rows.Any(r => r.Topics.Count > 0 && r.Topics[0].Count > 0);
        if (withTopics) header.Add("topics");
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", header.Select(CsvEscape)));
        foreach (var (q, tags) in rows)
        {
            var f = ToFields(round, q);
            if (withTopics) f.Add(tags.Count > 0 ? string.Join(";", tags[0]) : "");
            sb.AppendLine(string.Join(",", f.Select(CsvEscape)));
        }
        Write(path, sb.ToString());

        if (round == RoundState.Puzzel)
        {
            var tb = new StringBuilder();
            tb.AppendLine(string.Join(",", new[] { "questionText", "group", "topics" }.Select(CsvEscape)));
            bool any = false;
            foreach (var (q, tags) in rows)
                for (int g = 0; g < 3 && g < tags.Count; g++)
                    if (tags[g].Count > 0)
                    {
                        any = true;
                        tb.AppendLine(string.Join(",", new[] { q.Text, q.Answers[g], string.Join(";", tags[g]) }.Select(CsvEscape)));
                    }
            if (any) Write(topicsPath, tb.ToString());
            else if (File.Exists(topicsPath)) File.Delete(topicsPath);
        }
    }

    private void Skip(string userFile, int line, IEnumerable<string> errors)
    {
        var name = Path.GetFileName(userFile);
        if (!_skipped.TryGetValue(name, out var list)) _skipped[name] = list = new();
        list.Add(new SkippedRow(name, line, string.Join("; ", errors)));
    }

    /// <summary>What was not loaded from the user files of a round.</summary>
    public IReadOnlyList<SkippedRow> Skipped(RoundState round)
    {
        var stem = QuestionValidator.FileStem(round);
        lock (_lock)
            return _skipped.Where(s => s.Key.StartsWith(stem, StringComparison.OrdinalIgnoreCase))
                           .SelectMany(s => s.Value).ToList();
    }

    /// <summary>Forgets the used questions of one round (also on disk).</summary>
    public void ResetUsed(RoundState round)
    {
        lock (_lock)
        {
            if (_used.TryGetValue(round, out var u)) u.Clear();
            SaveUsed();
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
