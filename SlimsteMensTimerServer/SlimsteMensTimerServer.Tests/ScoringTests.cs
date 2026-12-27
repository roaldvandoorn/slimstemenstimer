using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Automatic scoring (Phase 15b): a marked answer awards the points on the server.</summary>
public class ScoringTests
{
    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());
    private readonly RoundService _rounds = new();
    private readonly ScoringService _scoring;

    public ScoringTests() => _scoring = new ScoringService(_store, _rounds);

    private (Session Session, string[] Ids) FourPlayers()
    {
        var s = _store.CreateSession();
        var ids = new[] { "A", "B", "C", "D" }.Select(n => _store.AddPlayer(s.Id, n).Player!.Id).ToArray();
        s.PlayerOrder.AddRange(ids);
        s.State = SessionState.Active;
        return (s, ids);
    }

    private int Score(Session s, string id) => s.Players[id].Score;

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 10)]
    [InlineData(4, 0)]
    [InlineData(15, 10)]
    public void Round369_PointsOnlyOnScoringQuestions(int question, int points)
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseRound369(s);
        s.Round.QuestionIndex = question;
        var candidate = s.Round.CandidateId;

        _scoring.CorrectRound369(s);

        Assert.Equal(60 + points, Score(s, candidate));
    }

    [Fact]
    public void Round369_SecondTapForTheSameQuestion_IsStale()
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseRound369(s);
        s.Round.QuestionIndex = 3;
        var candidate = s.Round.CandidateId;

        _scoring.CorrectRound369(s, 3);
        var again = _scoring.CorrectRound369(s, 3);

        Assert.Equal(MarkResult.Stale, again.Result);
        Assert.Equal(70, Score(s, candidate));
        Assert.Equal(4, s.Round.QuestionIndex);
    }

    [Theory]
    [InlineData("opendeur", 20)]
    [InlineData("puzzel", 30)]
    [InlineData("ingelijst", 15)]
    public void QuestionRounds_CandidateScores_OncePerTile(string round, int points)
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseNamedRound(s, round);
        var candidate = s.Round.CandidateId;

        _scoring.MarkAnswer(s, 0);
        var again = _scoring.MarkAnswer(s, 0);

        Assert.Equal(MarkResult.AlreadyMarked, again.Result);
        Assert.Equal(60 + points, Score(s, candidate));
    }

    [Fact]
    public void NextCandidate_ScoresTheRemainingAnswers()
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseNamedRound(s, "opendeur");
        var first = s.Round.CandidateId;
        _scoring.MarkAnswer(s, 0);
        _rounds.NextTurn(s);
        var second = s.Round.CandidateId;

        _scoring.MarkAnswer(s, 1);

        Assert.Equal(80, Score(s, first));
        Assert.Equal(80, Score(s, second));
    }

    [Fact]
    public void LastAnswer_ScoresBeforeTheNextStarterIsChosen()
    {
        var (s, ids) = FourPlayers();
        _rounds.InitialiseNamedRound(s, "opendeur");       // all 60: A starts
        _store.AdjustScore(s.Id, ids[2], 5);
        _store.AdjustScore(s.Id, ids[3], 5);

        for (var i = 0; i < 4; i++) _scoring.MarkAnswer(s, i);

        Assert.Equal(140, Score(s, ids[0]));
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.Equal(ids[1], s.Round.CandidateId);         // B (60) is now the lowest
    }

    [Fact]
    public void LateTapForTheFinishedQuestion_IsStale()
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseNamedRound(s, "puzzel");
        for (var i = 0; i < 3; i++) _scoring.MarkAnswer(s, i, 1);
        var candidate = s.Round.CandidateId;

        var late = _scoring.MarkAnswer(s, 0, 1);

        Assert.Equal(MarkResult.Stale, late.Result);
        Assert.Equal(60, Score(s, candidate));
        Assert.False(s.Round.AnswerTiles[0]);
    }

    [Fact]
    public void Finale_OnlyTheOpponentLoses_AndTheGameEndsAtZero()
    {
        var (s, _) = FourPlayers();
        _rounds.InitialiseNamedRound(s, "finale");
        var candidate = s.Round.CandidateId;
        var opponent = RoundService.FinaleOpponentOfCandidate(s)!;

        _scoring.MarkAnswer(s, 0);
        Assert.Equal(60, Score(s, candidate));
        Assert.Equal(40, Score(s, opponent));

        _scoring.MarkAnswer(s, 1);
        var last = _scoring.MarkAnswer(s, 2);

        Assert.True(last.GameOver);
        Assert.Equal(0, Score(s, opponent));
        Assert.Equal(60, Score(s, candidate));
    }
}
