using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Controllers;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Phase 11b: used.json persistence, per-game asked-set, pool status, host-only reset.</summary>
public class QuestionPersistenceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "slimste-tests-" + Guid.NewGuid().ToString("N"));

    public QuestionPersistenceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private string DataDir(string name = "data") => Path.Combine(_root, name);

    private CsvQuestionSource Seed(string? dataDir = null)
        => new(SeedDir(), dataDirectory: dataDir);

    // A tiny bank: only opendeur.csv with the given number of questions
    private CsvQuestionSource TinyBank(int questions, string? dataDir = null)
    {
        var dir = Path.Combine(_root, "tiny" + questions + Guid.NewGuid().ToString("N")[..4]);
        Directory.CreateDirectory(dir);
        var lines = new List<string> { "questionText,answer1,answer2,answer3,answer4" };
        for (int i = 1; i <= questions; i++) lines.Add($"Vraag {i},a{i},b{i},c{i},d{i}");
        File.WriteAllLines(Path.Combine(dir, "opendeur.csv"), lines);
        return new CsvQuestionSource(dir, dataDirectory: dataDir);
    }

    // ── Keys ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Keys_AreUniquePerRound_AndStableBetweenLoads()
    {
        foreach (var round in new[] { RoundState.Round369, RoundState.OpenDeur, RoundState.Puzzel,
                                      RoundState.Ingelijst, RoundState.Finale })
        {
            var a = Seed(); var b = Seed();
            var keysA = Enumerable.Range(0, a.Count(round)).Select(_ => a.Draw(round)!.Key).ToList();
            var keysB = Enumerable.Range(0, b.Count(round)).Select(_ => b.Draw(round)!.Key).ToList();

            Assert.All(keysA, k => Assert.Equal(16, k.Length));
            Assert.Equal(a.Count(round), keysA.Distinct().Count());           // unique
            Assert.Equal(keysA.OrderBy(k => k), keysB.OrderBy(k => k));        // stable
        }
    }

    [Fact]
    public void Key_ChangesWhenTheContentChanges()
    {
        var a = CsvQuestionSource.MakeKey(RoundState.OpenDeur, "Vraag", ["a", "b"], []);
        Assert.Equal(a, CsvQuestionSource.MakeKey(RoundState.OpenDeur, "Vraag", ["a", "b"], []));
        Assert.NotEqual(a, CsvQuestionSource.MakeKey(RoundState.OpenDeur, "Vraag", ["a", "c"], []));
        Assert.NotEqual(a, CsvQuestionSource.MakeKey(RoundState.Finale, "Vraag", ["a", "b"], []));
    }

    // ── used.json ────────────────────────────────────────────────────────────

    [Fact]
    public void UsedQuestions_SurviveARestart()
    {
        var dir = DataDir();
        var first = Seed(dir);
        for (int i = 0; i < 5; i++) first.Draw(RoundState.OpenDeur);
        Assert.True(first.IsPersistent);
        Assert.True(File.Exists(Path.Combine(dir, "used.json")));

        var restarted = Seed(dir);
        Assert.Equal(73, restarted.GetPool(RoundState.OpenDeur).Unused);
        Assert.Equal(78, restarted.GetPool(RoundState.OpenDeur).Total);
        Assert.Equal(217, restarted.GetPool(RoundState.Round369).Unused);
    }

    [Fact]
    public void RestoredUsedSet_IsRespectedByDraw()
    {
        var dir = DataDir();
        var first = TinyBank(3, dir);
        var drawn = new[] { first.Draw(RoundState.OpenDeur)!.Text, first.Draw(RoundState.OpenDeur)!.Text };

        var restarted = TinyBank(3, dir);
        var next = restarted.Draw(RoundState.OpenDeur)!.Text;

        Assert.DoesNotContain(next, drawn);
    }

    [Fact]
    public void CorruptUsedFile_StartsEmptyWithoutThrowing()
    {
        var dir = DataDir();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "used.json"), "{ this is not json");

        var src = Seed(dir);

        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Unused);
        Assert.NotNull(src.Draw(RoundState.OpenDeur));   // and it can write a fresh file again
    }

    [Fact]
    public void KeysOfQuestionsThatNoLongerExist_AreDropped()
    {
        var dir = DataDir();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "used.json"),
            "{\"OpenDeur\":{\"0000000000000000\":\"2026-01-01T00:00:00Z\"},\"Nonsense\":{\"x\":\"2026-01-01T00:00:00Z\"}}");

        var src = Seed(dir);

        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Unused);
    }

    [Fact]
    public void ResetUsed_ClearsMemoryAndFile()
    {
        var dir = DataDir();
        var src = Seed(dir);
        for (int i = 0; i < 3; i++) src.Draw(RoundState.Finale);
        Assert.Equal(105, src.GetPool(RoundState.Finale).Unused);

        src.ResetUsed();

        Assert.Equal(108, src.GetPool(RoundState.Finale).Unused);
        Assert.Equal(108, Seed(dir).GetPool(RoundState.Finale).Unused);
    }

    [Fact]
    public void UnusableDataDirectory_FallsBackToMemory()
    {
        // A file where the directory should be: Directory.CreateDirectory fails
        var blocker = Path.Combine(_root, "blocker");
        File.WriteAllText(blocker, "x");

        var src = Seed(Path.Combine(blocker, "sub"));

        Assert.False(src.IsPersistent);
        Assert.NotNull(src.Draw(RoundState.OpenDeur));
        Assert.Equal(77, src.GetPool(RoundState.OpenDeur).Unused);
    }

    [Fact]
    public void WithoutDataDirectory_NothingIsPersisted()
    {
        var src = Seed();
        Assert.False(src.IsPersistent);
    }

    // ── Per-game asked-set ───────────────────────────────────────────────────

    [Fact]
    public void WhenThePoolWraps_AQuestionOfThisGameIsNotDrawnAgainFirst()
    {
        var src = TinyBank(2);
        var a = src.Draw(RoundState.OpenDeur)!;
        var b = src.Draw(RoundState.OpenDeur)!;                 // used-set now holds both
        var asked = new HashSet<string> { b.Key };               // this game already had b

        var next = src.Draw(RoundState.OpenDeur, asked)!;        // pool exhausted -> reset

        Assert.Equal(a.Key, next.Key);                           // not b
    }

    [Fact]
    public void WhenEverythingWasAskedInThisGame_RepeatingIsTheLastResort()
    {
        var src = TinyBank(2);
        var asked = new HashSet<string>
        {
            src.Draw(RoundState.OpenDeur)!.Key,
            src.Draw(RoundState.OpenDeur)!.Key
        };

        Assert.NotNull(src.Draw(RoundState.OpenDeur, asked));
    }

    [Fact]
    public void RoundService_RecordsAskedKeysOfTheGame()
    {
        var src = Seed();
        var s = new Session { State = SessionState.Active, QuestionMode = QuestionMode.Internal, QuestionSource = src };
        foreach (var id in new[] { "P1", "P2", "P3" })
        {
            s.Players[id] = new Player { Id = id, Name = id, Score = 60 };
            s.PlayerOrder.Add(id);
        }

        new RoundService().InitialiseRound369(s);
        Assert.Single(s.AskedKeys);

        RoundService.NextQuestion(s);
        Assert.Equal(2, s.AskedKeys.Count);
    }

    // ── Controller: status + host-only reset ─────────────────────────────────

    private static QuestionsController Controller(IQuestionSource src, string remote, string local = "192.168.1.5")
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        http.Connection.LocalIpAddress  = IPAddress.Parse(local);
        return new QuestionsController(src) { ControllerContext = new ControllerContext { HttpContext = http } };
    }

    private static JsonElement Json(IActionResult result)
        => JsonSerializer.SerializeToElement(((ObjectResult)result).Value);

    [Fact]
    public void Status_ReportsPoolPerRound_AndFlagsLowPools()
    {
        var src = Seed();
        for (int i = 0; i < 76; i++) src.Draw(RoundState.OpenDeur);   // 2 unused left

        var json = Json(Controller(src, "127.0.0.1").Status(players: 4));
        var rounds = json.GetProperty("rounds").EnumerateArray().ToList();

        Assert.Equal(5, rounds.Count);
        var od = rounds.Single(r => r.GetProperty("round").GetString() == "OpenDeur");
        Assert.Equal(78, od.GetProperty("total").GetInt32());
        Assert.Equal(2,  od.GetProperty("unused").GetInt32());
        Assert.Equal(4,  od.GetProperty("needed").GetInt32());
        Assert.True(od.GetProperty("low").GetBoolean());

        var r369 = rounds.Single(r => r.GetProperty("round").GetString() == "Round369");
        Assert.Equal(15, r369.GetProperty("needed").GetInt32());
        Assert.False(r369.GetProperty("low").GetBoolean());
        Assert.True(json.GetProperty("isLocal").GetBoolean());
    }

    [Fact]
    public void Reset_IsRefusedFromAnotherMachine()
    {
        var src = Seed();
        src.Draw(RoundState.OpenDeur);

        var result = Controller(src, remote: "192.168.1.50").Reset();

        Assert.Equal(403, ((ObjectResult)result).StatusCode);
        Assert.Equal(77, src.GetPool(RoundState.OpenDeur).Unused);
    }

    [Theory]
    [InlineData("127.0.0.1", "192.168.1.5")]    // localhost
    [InlineData("::1", "::1")]                  // IPv6 localhost
    [InlineData("192.168.1.5", "192.168.1.5")]  // the host opening the lobby via its own LAN address
    public void Reset_IsAllowedOnTheHostMachine(string remote, string local)
    {
        var src = Seed();
        src.Draw(RoundState.OpenDeur);

        var result = Controller(src, remote, local).Reset();

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Unused);
    }

    [Fact]
    public void DataDirectory_UsesConfiguredPath_ElseAPlatformDefault()
    {
        var configured = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GameSettings:DataPath"] = _root }).Build();
        Assert.Equal(Path.GetFullPath(_root), DataDirectory.Resolve(configured));

        var empty = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        Assert.EndsWith(DataDirectory.FolderName, DataDirectory.Resolve(empty));
    }
}
