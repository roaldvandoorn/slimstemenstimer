using System.Text.Json;
using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>
/// Review step (Phase 15d): a closed question shows all answers and the next one waits for
/// "Volgende vraag / Volgende ronde".
/// </summary>
public class ReviewStepTests
{
    // Every draw gives a new question with recognisable answers
    private sealed class FakeSource : IQuestionSource
    {
        private int _n;
        public bool IsAvailable => true;
        public bool IsPersistent => false;

        public Question? Draw(RoundState round, ISet<string>? asked = null, TopicTally? topics = null)
        {
            _n++;
            var count = round switch
            {
                RoundState.Round369 => 1, RoundState.OpenDeur => 4, RoundState.Puzzel => 3,
                RoundState.Ingelijst => 10, _ => 5
            };
            var answers = Enumerable.Range(1, count).Select(i => $"answer-{_n}-{i}").ToArray();
            return new Question($"question-{_n}", answers, [], [], $"key-{_n}");
        }

        public QuestionPool GetPool(RoundState round) => new(100, 100);
        public void ResetUsed() { }
        public bool SetDisabled(RoundState round, string key, bool disabled) => true;
    }

    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());
    private readonly RoundService _rounds = new();
    private readonly ScoringService _scoring;

    public ReviewStepTests() => _scoring = new ScoringService(_store, _rounds);

    private Session Game()
    {
        var s = _store.CreateSession();
        foreach (var n in new[] { "A", "B", "C", "D" })
            s.PlayerOrder.Add(_store.AddPlayer(s.Id, n).Player!.Id);
        s.State = SessionState.Active;
        s.QuestionMode = QuestionMode.Internal;
        s.QuestionSource = new FakeSource();
        return s;
    }

    private static string Payload(Session s) => JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));

    [Fact]
    public void QuestionRound_LastKlaar_ClosesAndShowsAllAnswers_ContinueStartsNext()
    {
        var s = Game();
        _rounds.InitialiseNamedRound(s, "opendeur");
        var candidate = s.Round.CandidateId;
        Assert.DoesNotContain("answer-", Payload(s));

        _rounds.NextTurn(s);
        _rounds.NextTurn(s);
        Assert.DoesNotContain("answer-", Payload(s));   // still open
        _rounds.NextTurn(s);

        Assert.True(s.Round.QuestionClosed);
        Assert.False(s.Round.ClosesRound);
        Assert.Equal(1, s.Round.QuestionIndex);
        Assert.Contains("answer-1-4", Payload(s));
        Assert.False(_rounds.NextTurn(s));              // nothing moves during the review

        Assert.True(_rounds.Continue(s));
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.NotEqual(candidate, s.Round.CandidateId);
        Assert.DoesNotContain("answer-", Payload(s));
        Assert.False(_rounds.Continue(s));              // second tap
    }

    [Fact]
    public void LateMarkDuringReview_ScoresForLastCandidate_AndStaysInReview()
    {
        var s = Game();
        _rounds.InitialiseNamedRound(s, "opendeur");
        for (var i = 0; i < 3; i++) _rounds.NextTurn(s);
        var last = s.Round.CandidateId;

        for (var i = 0; i < 4; i++) _scoring.MarkAnswer(s, i, 1);

        Assert.Equal(140, s.Players[last].Score);
        Assert.True(s.Round.QuestionClosed);
        Assert.Equal(1, s.Round.QuestionIndex);
    }

    [Fact]
    public void LastQuestionOfARound_ContinueStartsTheNextRound()
    {
        var s = Game();
        _rounds.InitialiseNamedRound(s, "puzzel");
        for (var q = 1; q < 4; q++) { RoundService.EndQuestion(s); _rounds.Continue(s); }

        RoundService.EndQuestion(s);
        Assert.True(s.Round.ClosesRound);
        Assert.Equal(RoundState.Puzzel, s.Round.Round);

        _rounds.Continue(s);
        Assert.Equal(RoundState.Ingelijst, s.Round.Round);
        Assert.Equal(1, s.Round.QuestionIndex);
        Assert.False(s.Round.QuestionClosed);
    }

    [Fact]
    public void Round369_Correct_MovesOnWithoutReviewStep()
    {
        var s = Game();
        _rounds.InitialiseRound369(s);
        var candidate = s.Round.CandidateId;

        _scoring.CorrectRound369(s, 1);
        Assert.False(s.Round.QuestionClosed);
        Assert.Contains("answer-1-1", Payload(s));      // revealed in its tile
        Assert.Equal(MarkResult.Stale, _scoring.CorrectRound369(s, 1).Result);
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.Equal(candidate, s.Round.CandidateId);

        s.Round.QuestionIndex = 15;
        _scoring.CorrectRound369(s);
        Assert.Equal(16, s.Round.QuestionIndex);        // round over, host starts Open Deur
        Assert.False(s.Round.QuestionClosed);
        Assert.False(_rounds.Continue(s));
    }

    [Fact]
    public void Round369_QuizmasterAttemptWrong_ShowsAnswer_AndQuestion15StartsOpenDeur()
    {
        var s = Game();
        _rounds.InitialiseRound369(s);
        s.Round.QuestionIndex = 15;
        for (var i = 0; i < 3; i++) _rounds.NextTurn(s);
        _rounds.Continue(s);                            // to the quizmaster's own question

        _rounds.NextTurn(s);

        Assert.True(s.Round.QuestionClosed);
        Assert.True(s.Round.ClosesRound);
        _rounds.Continue(s);
        Assert.Equal(RoundState.OpenDeur, s.Round.Round);
    }

    [Fact]
    public void Round369_LastCandidateWrong_ShowsAnswerBeforeTheQuizmasterAttempt()
    {
        var s = Game();
        _rounds.InitialiseRound369(s);
        var quizmaster = s.Round.QuizmasterId;

        for (var i = 0; i < 3; i++) _rounds.NextTurn(s);

        Assert.True(s.Round.QuestionClosed);
        Assert.False(s.Round.ClosesRound);
        Assert.False(s.Round.QuizmasterAttempt);
        _rounds.Continue(s);
        Assert.True(s.Round.QuizmasterAttempt);
        Assert.Equal(quizmaster, s.Round.CandidateId);
    }

    [Fact]
    public void Finale_AfterBothFinalists_ClosesUntilContinue()
    {
        var s = Game();
        _rounds.InitialiseNamedRound(s, "finale");

        _rounds.NextTurn(s);
        Assert.False(s.Round.QuestionClosed);
        _rounds.NextTurn(s);

        Assert.True(s.Round.QuestionClosed);
        _rounds.Continue(s);
        Assert.Equal(2, s.Round.QuestionIndex);
    }
}
