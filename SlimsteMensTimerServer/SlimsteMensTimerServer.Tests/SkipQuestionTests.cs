using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;
using Xunit;

namespace SlimsteMensTimerServer.Tests;

/// <summary>"Vraag overslaan" (#39).</summary>
public class SkipQuestionTests
{
    private sealed class FakeSource : IQuestionSource
    {
        public int Size = 100;
        public readonly HashSet<string> Disabled = new();
        private int _n;
        public bool IsAvailable => true;
        public bool IsPersistent => false;

        public Question? Draw(RoundState round, ISet<string>? asked = null, TopicTally? topics = null)
        {
            if (Disabled.Count >= Size) return null;
            _n++;
            var count = round == RoundState.Round369 ? 1 : round == RoundState.OpenDeur ? 4 : 5;
            var answers = Enumerable.Range(1, count).Select(i => $"answer-{_n}-{i}").ToArray();
            return new Question($"question-{_n}", answers, [], [], $"key-{_n}");
        }

        public bool SetDisabled(RoundState round, string key, bool disabled)
        {
            if (disabled) Disabled.Add(key); else Disabled.Remove(key);
            return true;
        }

        public QuestionPool GetPool(RoundState round) => new(Size, Size);
        public void ResetUsed() { }
    }

    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());
    private readonly RoundService _rounds = new();
    private readonly FakeSource _source = new();

    private Session Game(string? round = "opendeur", QuestionMode mode = QuestionMode.Internal)
    {
        var s = _store.CreateSession();
        foreach (var n in new[] { "A", "B", "C", "D" })
            s.PlayerOrder.Add(_store.AddPlayer(s.Id, n).Player!.Id);
        s.State = SessionState.Active;
        s.QuestionMode = mode;
        s.QuestionSource = _source;
        if (round is null) _rounds.InitialiseRound369(s);
        else _rounds.InitialiseNamedRound(s, round);
        return s;
    }

    [Theory]
    [InlineData("opendeur")]
    [InlineData("finale")]
    [InlineData(null)]
    public void Skip_DisablesTheQuestion_AndKeepsTheTurn(string? round)
    {
        var s = Game(round);
        var (key, candidate, quizmaster, index, draw) =
            (s.Round.Question!.Key, s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex, s.Round.DrawNumber);

        Assert.True(RoundService.SkipQuestion(s));

        Assert.Contains(key, _source.Disabled);
        Assert.NotEqual(key, s.Round.Question!.Key);
        Assert.Equal((candidate, quizmaster, index), (s.Round.CandidateId, s.Round.QuizmasterId, s.Round.QuestionIndex));
        Assert.Equal(draw + 1, s.Round.DrawNumber);
    }

    [Fact]
    public void NoSkip_AfterAMarkedAnswer_OrAPassedTurn()
    {
        var marked = Game();
        RoundService.MarkTile(marked, 0);
        Assert.False(RoundService.SkipQuestion(marked));

        var passed = Game();
        _rounds.NextTurn(passed);
        Assert.False(RoundService.SkipQuestion(passed));
        Assert.Empty(_source.Disabled);
    }

    [Fact]
    public void ThreeSixNine_NextQuestionCanBeSkippedAgain_NotTheQuizmastersAttempt()
    {
        var s = Game(null);
        RoundService.CorrectRound369(s);
        Assert.True(RoundService.CanSkip(s));

        for (var i = 0; i < 3; i++) _rounds.NextTurn(s);   // all three candidates fail
        Assert.True(s.Round.QuestionClosed);
        Assert.False(RoundService.CanSkip(s));
        _rounds.Continue(s);
        Assert.True(s.Round.QuizmasterAttempt);
        Assert.False(RoundService.CanSkip(s));
    }

    [Fact]
    public void NoSkip_WithPhysicalCards()
        => Assert.False(RoundService.CanSkip(Game(mode: QuestionMode.PhysicalCards)));

    [Fact]
    public void Skip_TheOnlyQuestion_KeepsItEnabled()
    {
        _source.Size = 1;
        var s = Game();
        var key = s.Round.Question!.Key;

        Assert.False(RoundService.SkipQuestion(s));
        Assert.Equal(key, s.Round.Question!.Key);
        Assert.Empty(_source.Disabled);
    }
}
