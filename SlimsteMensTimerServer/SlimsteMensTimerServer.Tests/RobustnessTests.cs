using Microsoft.AspNetCore.Http;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Phase 16: origin check, score limits and keeping skipped rows of user files.</summary>
public class RobustnessTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "slimste-robust-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    [Theory]
    [InlineData("POST", "/api/sessions", null, true)]
    [InlineData("POST", "/api/sessions", "http://192.168.1.5:5000", true)]
    [InlineData("DELETE", "/api/sessions/AB12", "http://evil.example", false)]
    [InlineData("POST", "/api/questions/reset", "null", false)]
    [InlineData("PUT", "/api/sessions/AB12/questionmode", "http://192.168.1.5:5001", false)]
    [InlineData("GET", "/api/sessions/AB12", "http://evil.example", true)]
    [InlineData("GET", "/gamehub", "http://evil.example", false)]
    [InlineData("GET", "/gamehub", "http://192.168.1.5:5000", true)]
    public void OriginCheck_OnlyLetsOurOwnPagesChangeSomething(string method, string path, string? origin, bool allowed)
        => Assert.Equal(allowed, OriginCheck.IsAllowed(method, path, origin, "http", new HostString("192.168.1.5:5000")));

    [Theory]
    [InlineData(-50, 0)]
    [InlineData(5000, 1000)]
    [InlineData(80, 80)]
    public void UpdateScore_StaysWithinTheLimits(int requested, int stored)
    {
        var store = new SessionStore(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var session = store.CreateSession();
        var (player, _) = store.AddPlayer(session.Id, "A");
        Assert.Equal(stored, store.UpdateScore(session.Id, player!.Id, requested)!.Score);
    }

    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private (CsvQuestionSource Source, string Dir) WithUserFile(string name, params string[] lines)
    {
        var dir = Path.Combine(_root, "questions");
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, name), lines);
        return (new CsvQuestionSource(SeedDir(), dataDirectory: _root), dir);
    }

    private static string Header => string.Join(",", QuestionValidator.Header(RoundState.OpenDeur));
    private static string[] Fields(string text) => [text, "a1", "a2", "a3", "a4"];

    [Fact]
    public void Saving_KeepsACopyOfAFileWithSemicolons()
    {
        var (source, dir) = WithUserFile("opendeur_handmatig.csv", Header.Replace(',', ';'), "Eigen vraag?;a;b;c;d");
        var original = File.ReadAllText(Path.Combine(dir, "opendeur_handmatig.csv"));
        Assert.NotEmpty(source.Skipped(RoundState.OpenDeur));

        Assert.True(source.Create(RoundState.OpenDeur, Fields("Nieuwe testvraag?"), null).Saved);

        var backup = Assert.Single(Directory.GetFiles(dir, "*.bak"));
        Assert.Equal(original, File.ReadAllText(backup));
    }

    [Fact]
    public void Deleting_KeepsACopyOfAFileWithADuplicateRow()
    {
        var row = "Dubbele testvraag?,a,b,c,d";
        var (source, dir) = WithUserFile("opendeur_eigen.csv", Header, row, row);
        var skipped = Assert.Single(source.Skipped(RoundState.OpenDeur));
        Assert.Equal(3, skipped.Line);
        var key = source.List(RoundState.OpenDeur).Single(q => q.Text == "Dubbele testvraag?").Key;

        Assert.True(source.Delete(RoundState.OpenDeur, key));

        var backup = Assert.Single(Directory.GetFiles(dir, "*.bak"));
        Assert.Equal(2, File.ReadAllLines(backup).Count(l => l == row));
    }

    [Fact]
    public void Saving_ACleanFileMakesNoCopy()
    {
        var (source, dir) = WithUserFile("opendeur_handmatig.csv", Header, "Eigen testvraag?,a,b,c,d");
        Assert.True(source.Create(RoundState.OpenDeur, Fields("Nieuwe testvraag?"), null).Saved);
        Assert.Empty(Directory.GetFiles(dir, "*.bak"));
    }
}
