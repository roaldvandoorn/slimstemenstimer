using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Regression tests for Round369, which was reviewed as correct and must not change.</summary>
public class RoundService369Tests
{
    private readonly RoundService _svc = new();

    private Session ThreePlayers()
    {
        var s = new Session { State = SessionState.Active };
        foreach (var id in new[] { "A", "B", "C" })
        {
            s.Players[id] = new Player { Id = id, Name = id };
            s.PlayerOrder.Add(id);
        }
        _svc.InitialiseRound369(s);
        return s;
    }

    [Fact]
    public void Start_FirstSeatIsCandidate_LastSeatIsQuizmaster()
    {
        var s = ThreePlayers();

        Assert.Equal(("A", "C", 1), (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex));
    }

    [Fact]
    public void WrongAnswer_ShiftsCandidateAndQuizmasterTogether()
    {
        var s = ThreePlayers();

        _svc.NextTurn(s);

        Assert.Equal(("B", "A", 1), (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex));
    }

    [Fact]
    public void AllPlayersWrong_AdvancesQuestionAndShiftsStartByOne()
    {
        var s = ThreePlayers();

        Assert.False(_svc.NextTurn(s));
        Assert.False(_svc.NextTurn(s));
        Assert.True(_svc.NextTurn(s));

        Assert.Equal(("B", "A", 2), (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex));
    }

    [Fact]
    public void CorrectAnswer_KeepsCandidate_AdvancesQuestion()
    {
        var s = ThreePlayers();

        RoundService.MarkTile(s, 0);
        RoundService.NextQuestion(s);

        Assert.Equal(("A", "C", 2), (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex));
        Assert.True(s.Round.AnswerTiles[0]);
    }
}
