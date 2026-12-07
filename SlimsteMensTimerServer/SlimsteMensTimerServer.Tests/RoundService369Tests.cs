using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>
/// Round369 rules (Phase 14, from the printed rules): the quizmaster is fixed for a question, the
/// n−1 other players answer in seat order, then the quizmaster takes his own attempt on a separate
/// question (same index/tile). The quizmaster always sits right of the candidate.
/// </summary>
public class RoundService369Tests
{
    private readonly RoundService _svc = new();

    private Session Game(params string[] ids)
    {
        var s = new Session { State = SessionState.Active };
        foreach (var id in ids)
        {
            s.Players[id] = new Player { Id = id, Name = id };
            s.PlayerOrder.Add(id);
        }
        _svc.InitialiseRound369(s);
        return s;
    }

    private static (string C, string Q, int I, bool A) State(Session s) =>
        (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex, s.Round.QuizmasterAttempt);

    [Fact]
    public void Start_FirstSeatIsCandidate_LastSeatIsQuizmaster()
    {
        Assert.Equal(("A", "D", 1, false), State(Game("A", "B", "C", "D")));
    }

    [Fact]
    public void WrongAnswer_MovesOnlyTheCandidate_QuizmasterStaysFixed()
    {
        var s = Game("A", "B", "C", "D");

        Assert.False(_svc.NextTurn(s));
        Assert.Equal(("B", "D", 1, false), State(s));
        Assert.False(_svc.NextTurn(s));
        Assert.Equal(("C", "D", 1, false), State(s));
    }

    [Fact]
    public void AllCandidatesWrong_QuizmasterGetsOwnAttempt_SameIndex()
    {
        var s = Game("A", "B", "C", "D");

        _svc.NextTurn(s);
        _svc.NextTurn(s);
        var changed = _svc.NextTurn(s);   // C failed: three candidates have had their turn

        Assert.True(changed);             // the question (text) changed
        Assert.Equal(("D", "C", 1, true), State(s));   // quizmaster answers, his right neighbour reads
    }

    [Fact]
    public void QuizmasterAttemptWrong_NextQuestion_StartsLeftOfQuizmaster_QuizmasterStays()
    {
        var s = Game("A", "B", "C", "D");
        _svc.NextTurn(s); _svc.NextTurn(s); _svc.NextTurn(s);   // → quizmaster's attempt

        Assert.True(_svc.NextTurn(s));

        Assert.Equal(("A", "D", 2, false), State(s));
        Assert.False(s.Round.AnswerTiles[0]);   // tile stays empty
    }

    [Fact]
    public void QuizmasterAttemptCorrect_MarksTile_QuizmasterBecomesCandidate()
    {
        var s = Game("A", "B", "C", "D");
        _svc.NextTurn(s); _svc.NextTurn(s); _svc.NextTurn(s);

        RoundService.CorrectRound369(s);

        Assert.Equal(("D", "C", 2, false), State(s));
        Assert.True(s.Round.AnswerTiles[0]);
    }

    [Fact]
    public void CorrectByFirstCandidate_KeepsCandidateAndQuizmaster()
    {
        var s = Game("A", "B", "C", "D");

        RoundService.CorrectRound369(s);

        Assert.Equal(("A", "D", 2, false), State(s));
        Assert.True(s.Round.AnswerTiles[0]);
    }

    [Fact]
    public void CorrectByLaterCandidate_NewQuizmasterIsRightNeighbour()
    {
        var s = Game("A", "B", "C", "D");
        _svc.NextTurn(s);   // A wrong → B
        _svc.NextTurn(s);   // B wrong → C

        RoundService.CorrectRound369(s);   // C correct

        Assert.Equal(("C", "B", 2, false), State(s));
    }

    [Fact]
    public void ThreePlayers_TwoCandidatesThenQuizmaster()
    {
        var s = Game("A", "B", "C");

        Assert.False(_svc.NextTurn(s));
        Assert.Equal(("B", "C", 1, false), State(s));
        Assert.True(_svc.NextTurn(s));
        Assert.Equal(("C", "B", 1, true), State(s));
        Assert.True(_svc.NextTurn(s));
        Assert.Equal(("A", "C", 2, false), State(s));
    }

    [Fact]
    public void QuizmasterAttempt_AppliesToEveryQuestion_NotOnlyScoringOnes()
    {
        var s = Game("A", "B", "C", "D");
        RoundService.CorrectRound369(s);   // question 1 → 2 (not a scoring question)

        _svc.NextTurn(s); _svc.NextTurn(s); _svc.NextTurn(s);

        Assert.Equal(("D", "C", 2, true), State(s));
    }

    [Fact]
    public void Payload_ExposesQuizmasterAttempt()
    {
        var s = Game("A", "B", "C", "D");
        _svc.NextTurn(s); _svc.NextTurn(s); _svc.NextTurn(s);

        var attempt = RoundService.BuildRoundPayload(s).GetType().GetProperty("quizmasterAttempt")!
            .GetValue(RoundService.BuildRoundPayload(s));

        Assert.Equal(true, attempt);
    }
}
