using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>
/// Finale rules: the two highest scores play; a fixed non-finalist is quizmaster; every question
/// starts with the lowest-scoring finalist; the other finalist may still give the answers that are
/// left; the question ends when all 5 answers are given or both finalists have had a turn.
/// (The 20-point penalty and the game end are applied by the controllers.)
/// </summary>
public class RoundServiceFinaleTests
{
    private readonly RoundService _svc = new();

    // Seats A B C D. Scores: B=50, D=40 are the two highest (finalists); A=30, C=10 are not.
    private Session FourPlayers()
    {
        var s = new Session { State = SessionState.Active };
        foreach (var (id, score) in new[] { ("A", 30), ("B", 50), ("C", 10), ("D", 40) })
        {
            s.Players[id] = new Player { Id = id, Name = id, Score = score };
            s.PlayerOrder.Add(id);
        }
        Assert.True(_svc.InitialiseNamedRound(s, "finale"));
        return s;
    }

    [Fact]
    public void Start_TwoHighestAreFinalists_LowestFinalistBegins_QuizmasterIsNonFinalist()
    {
        var s = FourPlayers();

        Assert.Equal(new[] { "B", "D" }, s.Round.FinalistIds.OrderBy(x => x));
        Assert.Equal("D", s.Round.CandidateId);            // 40 < 50
        Assert.Contains(s.Round.QuizmasterId, new[] { "A", "C" });
        Assert.Equal(5, s.Round.AnswerTiles.Length);
        Assert.Equal(1, s.Round.QuestionIndex);
    }

    [Fact]
    public void FinalistStartScores_KeepTheScoresFromTheStartOfTheFinale()
    {
        var s = FourPlayers();

        s.Players["D"].Score = 0;

        Assert.Equal(2,  s.Round.FinalistStartScores.Count);
        Assert.Equal(50, s.Round.FinalistStartScores["B"]);
        Assert.Equal(40, s.Round.FinalistStartScores["D"]);
    }

    [Fact]
    public void FirstFinalistStops_OtherFinalistGetsRemainingAnswers()
    {
        var s = FourPlayers();
        RoundService.MarkTile(s, 0);
        RoundService.MarkTile(s, 1);

        bool newQuestion = _svc.NextTurn(s);

        Assert.False(newQuestion);
        Assert.Equal("B", s.Round.CandidateId);
        Assert.Equal(1, s.Round.QuestionIndex);
        Assert.Equal(new[] { true, true, false, false, false }, s.Round.AnswerTiles);
    }

    [Fact]
    public void BothFinalistsHadTurn_NextQuestionStartsWithLowestScore_TilesReset()
    {
        var s = FourPlayers();
        _svc.NextTurn(s);                                   // D stops -> B
        s.Players["B"].Score = 20;                          // B now has the lowest score

        bool newQuestion = _svc.NextTurn(s);                // B stops -> question over

        Assert.True(newQuestion);
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.Equal("B", s.Round.CandidateId);             // re-determined per question
        Assert.All(s.Round.AnswerTiles, t => Assert.False(t));
        Assert.Equal(0, s.Round.TurnCycleCount);
    }

    [Fact]
    public void AllAnswersByFirstFinalist_QuestionEndsWithoutTurnForOther()
    {
        var s = FourPlayers();
        for (int i = 0; i < 5; i++) RoundService.MarkTile(s, i);

        bool newQuestion = _svc.NextTurn(s);

        Assert.True(newQuestion);
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.Equal("D", s.Round.CandidateId);             // D is still the lowest
        Assert.All(s.Round.AnswerTiles, t => Assert.False(t));
    }

    [Fact]
    public void OtherFinalistGivesTheLastAnswers_QuestionEnds()
    {
        var s = FourPlayers();
        RoundService.MarkTile(s, 0);
        _svc.NextTurn(s);                                   // -> B with 4 answers left
        for (int i = 1; i < 5; i++) RoundService.MarkTile(s, i);

        bool newQuestion = _svc.NextTurn(s);

        Assert.True(newQuestion);
        Assert.Equal(2, s.Round.QuestionIndex);
    }

    [Fact]
    public void QuizmasterAndFinalistsStayTheSameForTheWholeFinale()
    {
        var s = FourPlayers();
        var quizmaster = s.Round.QuizmasterId;
        var finalists  = s.Round.FinalistIds.ToList();

        for (int i = 0; i < 12; i++) _svc.NextTurn(s);

        Assert.Equal(quizmaster, s.Round.QuizmasterId);
        Assert.Equal(finalists, s.Round.FinalistIds);
        Assert.Equal(7, s.Round.QuestionIndex);             // 12 turns = 6 full questions
    }

    [Fact]
    public void OpponentOfCandidate_IsTheOtherFinalist()
    {
        var s = FourPlayers();

        Assert.Equal("B", RoundService.FinaleOpponentOfCandidate(s));   // candidate is D
        _svc.NextTurn(s);
        Assert.Equal("D", RoundService.FinaleOpponentOfCandidate(s));   // candidate is B
    }

    [Fact]
    public void ThreePlayers_OnlyNonFinalistIsQuizmaster()
    {
        var s = new Session { State = SessionState.Active };
        foreach (var (id, score) in new[] { ("A", 10), ("B", 60), ("C", 30) })
        {
            s.Players[id] = new Player { Id = id, Name = id, Score = score };
            s.PlayerOrder.Add(id);
        }

        _svc.InitialiseNamedRound(s, "finale");

        Assert.Equal("A", s.Round.QuizmasterId);
        Assert.Equal("C", s.Round.CandidateId);
    }
}
