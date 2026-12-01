using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>
/// OpenDeur / Puzzel / Ingelijst share one algorithm: as many questions as players, every
/// player is quizmaster once, first candidate per question by score (frozen at round start),
/// quizmaster = seat directly before the first candidate, candidates follow seat order.
/// </summary>
public class RoundServiceQuestionRoundTests
{
    private readonly RoundService _svc = new();

    // Seat order P1 P2 P3 P4. Scores: P3=10, P1=20, P4=30, P2=40 -> score order P3, P1, P4, P2.
    private static Session FourPlayerSession()
        => MakeSession(("P1", 20), ("P2", 40), ("P3", 10), ("P4", 30));

    private static Session MakeSession(params (string Id, int Score)[] seats)
    {
        var s = new Session { State = SessionState.Active };
        foreach (var (id, score) in seats)
        {
            s.Players[id] = new Player { Id = id, Name = id, Score = score };
            s.PlayerOrder.Add(id);
        }
        return s;
    }

    private Session Start(Session s, string round)
    {
        Assert.True(_svc.InitialiseNamedRound(s, round));
        return s;
    }

    private static (string Candidate, string Quizmaster, int Question) State(Session s)
        => (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex);

    // Presses Klaar until the question changes; returns the candidates in order of turn.
    private List<string> PlayQuestion(Session s)
    {
        var turns = new List<string>();
        int q = s.Round.QuestionIndex;
        while (s.Round.QuestionIndex == q && !s.Round.RoundComplete)
        {
            turns.Add(s.Round.CandidateId);
            _svc.NextTurn(s);
        }
        return turns;
    }

    [Theory]
    [InlineData("opendeur")]
    [InlineData("puzzel")]
    [InlineData("ingelijst")]
    public void Start_FirstCandidateIsLowestScore_QuizmasterIsSeatBeforeHim(string round)
    {
        var s = Start(FourPlayerSession(), round);

        Assert.Equal(("P3", "P2", 1), State(s));
        Assert.False(s.Round.RoundComplete);
    }

    [Theory]
    [InlineData("opendeur")]
    [InlineData("puzzel")]
    [InlineData("ingelijst")]
    public void FullRound_FollowsAgreedSchema(string round)
    {
        var s = Start(FourPlayerSession(), round);

        // (quizmaster, candidates in order of turn) per question
        var expected = new[]
        {
            ("P2", new[] { "P3", "P4", "P1" }),
            ("P4", new[] { "P1", "P2", "P3" }),
            ("P3", new[] { "P4", "P1", "P2" }),
            ("P1", new[] { "P2", "P3", "P4" }),
        };

        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(i + 1, s.Round.QuestionIndex);
            Assert.Equal(expected[i].Item1, s.Round.QuizmasterId);
            Assert.Equal(expected[i].Item2, PlayQuestion(s));
        }

        Assert.True(s.Round.RoundComplete);
    }

    [Fact]
    public void EveryPlayerIsQuizmasterExactlyOnce_AndNeverCandidateInOwnQuestion()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        var quizmasters = new List<string>();

        while (!s.Round.RoundComplete)
        {
            quizmasters.Add(s.Round.QuizmasterId);
            Assert.DoesNotContain(s.Round.QuizmasterId, PlayQuestion(s));
        }

        Assert.Equal(4, quizmasters.Distinct().Count());
    }

    [Fact]
    public void ThreePlayers_ThreeQuestionsWithTwoCandidatesEach()
    {
        var s = Start(MakeSession(("A", 30), ("B", 10), ("C", 20)), "puzzel");
        // score order B, C, A -> first candidates B, C, A; quizmasters A, B, C
        var seen = new List<(string, string[])>();

        while (!s.Round.RoundComplete)
        {
            string qm = s.Round.QuizmasterId;
            seen.Add((qm, PlayQuestion(s).ToArray()));
        }

        Assert.Equal(3, seen.Count);
        Assert.Equal("A", seen[0].Item1);
        Assert.Equal(new[] { "B", "C" }, seen[0].Item2);
        Assert.Equal("B", seen[1].Item1);
        Assert.Equal(new[] { "C", "A" }, seen[1].Item2);
        Assert.Equal("C", seen[2].Item1);
        Assert.Equal(new[] { "A", "B" }, seen[2].Item2);
    }

    [Fact]
    public void EqualScores_SeatOrderBreaksTies()
    {
        var s = Start(MakeSession(("A", 60), ("B", 60), ("C", 60)), "opendeur");

        Assert.Equal(("A", "C", 1), State(s));  // quizmaster = seat before A (wraps to C)
        PlayQuestion(s);
        Assert.Equal(("B", "A", 2), State(s));
    }

    [Fact]
    public void StarterIsLowestScoreAmongPlayersWhoHaveNotStarted_AtThatMoment()
    {
        var s = Start(FourPlayerSession(), "opendeur");   // P3 starts
        // Scores change mid-round: P2 becomes the lowest overall.
        s.Players["P2"].Score = 1;
        s.Players["P3"].Score = 0;   // already started: must not start again
        PlayQuestion(s);

        Assert.Equal(("P2", "P1", 2), State(s));         // lowest not-yet-started
        PlayQuestion(s);
        Assert.Equal(("P1", "P4", 3), State(s));         // P1 (20) before P4 (30)
        PlayQuestion(s);
        Assert.Equal(("P4", "P3", 4), State(s));
    }

    [Theory]
    [InlineData("opendeur", 4)]
    [InlineData("puzzel", 3)]
    [InlineData("ingelijst", 10)]
    public void Tiles_HaveRoundSpecificSize(string round, int tiles)
    {
        var s = Start(FourPlayerSession(), round);

        Assert.Equal(tiles, s.Round.AnswerTiles.Length);
    }

    [Fact]
    public void Tiles_PersistAcrossCandidates_ButResetOnNewQuestion()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        RoundService.MarkTile(s, 0);

        _svc.NextTurn(s);                                    // next candidate, same question
        Assert.Equal(1, s.Round.QuestionIndex);
        Assert.True(s.Round.AnswerTiles[0]);

        _svc.NextTurn(s);
        _svc.NextTurn(s);                                    // last candidate done -> question 2
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.All(s.Round.AnswerTiles, t => Assert.False(t));
    }

    [Fact]
    public void EndQuestion_SkipsRemainingCandidates()
    {
        var s = Start(FourPlayerSession(), "ingelijst");

        _svc.NextTurn(s);                                    // P3 -> P4
        RoundService.EndQuestion(s);                         // quizmaster presses Volgende

        Assert.Equal(("P1", "P4", 2), State(s));
        Assert.Equal(0, s.Round.TurnCycleCount);
    }

    [Fact]
    public void EndQuestion_OnLastQuestion_CompletesRound()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        for (int i = 0; i < 3; i++) RoundService.EndQuestion(s);
        Assert.False(s.Round.RoundComplete);
        Assert.Equal(4, s.Round.QuestionIndex);

        RoundService.EndQuestion(s);

        Assert.True(s.Round.RoundComplete);
        Assert.Equal(4, s.Round.QuestionIndex);
    }

    [Fact]
    public void AfterRoundComplete_FurtherInputIsIgnored()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        while (!s.Round.RoundComplete) PlayQuestion(s);
        var before = State(s);

        _svc.NextTurn(s);
        RoundService.EndQuestion(s);

        Assert.Equal(before, State(s));
        Assert.True(s.Round.RoundComplete);
    }

    [Fact]
    public void StartingAgain_ResetsCompletion()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        while (!s.Round.RoundComplete) PlayQuestion(s);

        Start(s, "puzzel");

        Assert.False(s.Round.RoundComplete);
        Assert.Equal(("P3", "P2", 1), State(s));
    }

    [Fact]
    public void BuildRoundPayload_ExposesRoundComplete()
    {
        var s = Start(FourPlayerSession(), "opendeur");
        for (int i = 0; i < 4; i++) RoundService.EndQuestion(s);

        var json = System.Text.Json.JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));

        Assert.Contains("\"roundComplete\":true", json);
    }
}
