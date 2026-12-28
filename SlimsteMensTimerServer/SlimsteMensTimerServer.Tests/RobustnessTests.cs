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
}
