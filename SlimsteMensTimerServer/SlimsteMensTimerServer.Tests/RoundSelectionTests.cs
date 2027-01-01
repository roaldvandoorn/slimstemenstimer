using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;
using Xunit;

namespace SlimsteMensTimerServer.Tests;

/// <summary>#34: rounds chosen in the lobby; the fixed order stays, the Finale is always played.</summary>
public class RoundSelectionTests
{
    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());
    private readonly RoundService _rounds = new();

    private Session Game(params RoundState[] enabled)
    {
        var s = _store.CreateSession();
        foreach (var n in new[] { "A", "B", "C" })
            s.PlayerOrder.Add(_store.AddPlayer(s.Id, n).Player!.Id);
        if (enabled.Length > 0)
        {
            s.EnabledRounds.Clear();
            s.EnabledRounds.UnionWith(enabled);
        }
        return s;
    }

    private List<RoundState> Walk(Session s)
    {
        _rounds.InitialiseFirstRound(s);
        var seen = new List<RoundState> { s.Round.Round };
        while (RoundService.NextRound(s) is { } next)
        {
            _rounds.InitialiseNamedRound(s, next.ToString());
            seen.Add(s.Round.Round);
        }
        return seen;
    }

    [Fact]
    public void AllRounds_AreTheDefault_InTheFixedOrder()
    {
        var s = Game();
        s.QuestionMode = QuestionMode.Internal;
        Assert.Equal(RoundService.RoundOrder, Walk(s));
    }

    [Fact]
    public void PhysicalCards_HaveNoCollectiefGeheugenOrGalerij()
    {
        var seen = Walk(Game());
        Assert.DoesNotContain(RoundState.CollectiefGeheugen, seen);
        Assert.DoesNotContain(RoundState.Galerij, seen);
    }

    [Fact]
    public void SwitchedOffRounds_AreSkipped()
        => Assert.Equal([RoundState.OpenDeur, RoundState.Ingelijst, RoundState.Finale],
            Walk(Game(RoundState.OpenDeur, RoundState.Ingelijst)));

    [Fact]
    public void Finale_IsPlayedEvenWhenNotSelected()
        => Assert.Equal([RoundState.Round369, RoundState.Finale], Walk(Game(RoundState.Round369)));

    [Fact]
    public void OnlyFinale_StartsWithFinale()
    {
        var s = Game(RoundState.Finale);

        _rounds.InitialiseFirstRound(s);

        Assert.Equal(RoundState.Finale, s.Round.Round);
        Assert.Equal(2, s.Round.FinalistIds.Count);
    }
}
