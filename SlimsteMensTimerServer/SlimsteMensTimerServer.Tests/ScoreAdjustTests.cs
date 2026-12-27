using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Score changes as deltas (Phase 15a): a change is added to the server's score.</summary>
public class ScoreAdjustTests
{
    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());

    private (Session Session, Player Player) OnePlayer()
    {
        var session = _store.CreateSession();
        var player = _store.AddPlayer(session.Id, "A").Player!;   // starts at 60
        return (session, player);
    }

    [Fact]
    public void Adjust_AddsToTheCurrentScore()
    {
        var (s, p) = OnePlayer();

        _store.AdjustScore(s.Id, p.Id, 30);            // points added elsewhere
        var r = _store.AdjustScore(s.Id, p.Id, -1);    // then a clock tick

        Assert.Equal(AdjustScoreResult.Success, r.Result);
        Assert.True(r.Changed);
        Assert.Equal(89, p.Score);
    }

    [Theory]
    [InlineData(-500, 0)]
    [InlineData(5000, 1000)]
    [InlineData(int.MaxValue, 1000)]
    [InlineData(int.MinValue, 0)]
    public void Adjust_ClampsToLimits(int delta, int expected)
    {
        var (s, p) = OnePlayer();

        _store.AdjustScore(s.Id, p.Id, delta);

        Assert.Equal(expected, p.Score);
    }

    [Fact]
    public void Adjust_AtTheLimit_ReportsUnchanged()
    {
        var (s, p) = OnePlayer();
        _store.AdjustScore(s.Id, p.Id, -60);

        var r = _store.AdjustScore(s.Id, p.Id, -1);

        Assert.False(r.Changed);
        Assert.Equal(0, p.Score);
    }

    [Fact]
    public void Adjust_Finale_RefusesAnIncrease_AllowsADecrease()
    {
        var (s, p) = OnePlayer();
        s.Round.Round = RoundState.Finale;

        var up = _store.AdjustScore(s.Id, p.Id, 20);
        Assert.Equal(AdjustScoreResult.IncreaseRefused, up.Result);
        Assert.Equal(60, p.Score);

        _store.AdjustScore(s.Id, p.Id, -20);
        Assert.Equal(40, p.Score);
    }

    [Fact]
    public void Adjust_UnknownPlayer_NotFound()
    {
        var (s, _) = OnePlayer();

        Assert.Equal(AdjustScoreResult.NotFound, _store.AdjustScore(s.Id, "nobody", 1).Result);
    }

    [Fact]
    public void Adjust_Concurrent_NothingGetsLost()
    {
        var (s, p) = OnePlayer();

        Parallel.For(0, 500, _ => _store.AdjustScore(s.Id, p.Id, 1));

        Assert.Equal(560, p.Score);
    }
}
