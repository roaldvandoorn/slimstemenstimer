using System.Text.Json;
using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>De Galerij (#33): the picture sets, the slideshow, the turns after it and what stays secret.</summary>
public class GalleryTests
{
    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private readonly SessionStore _store = new(new ConfigurationBuilder().Build());
    private readonly RoundService _rounds = new();
    private readonly ScoringService _scoring;

    public GalleryTests() => _scoring = new ScoringService(_store, _rounds);

    private Session Game(int players = 3)
    {
        var s = _store.CreateSession();
        foreach (var n in new[] { "A", "B", "C", "D" }.Take(players))
            s.PlayerOrder.Add(_store.AddPlayer(s.Id, n).Player!.Id);
        s.State = SessionState.Active;
        s.QuestionMode = QuestionMode.Internal;
        s.QuestionSource = new CsvQuestionSource(SeedDir());
        _rounds.InitialiseNamedRound(s, "galerij");
        return s;
    }

    private static JsonElement Payload(Session s)
        => JsonSerializer.SerializeToElement(RoundService.BuildRoundPayload(s));

    private static int Score(Session s, string id) => s.Players[id].Score;

    [Fact]
    public void Sets_Load_AndTheOtherRoundsDoNotNeedThem()
    {
        var src = new CsvQuestionSource(SeedDir());
        Assert.Equal(40, src.Count(RoundState.Galerij));
        var q = src.Draw(RoundState.Galerij)!;
        Assert.Equal(8, q.Answers.Count);
        Assert.Equal(8, q.Pictures!.Count);
        Assert.All(q.Pictures!, p => Assert.True(File.Exists(p)));
    }

    [Fact]
    public void Draw_ShufflesPicturesTogetherWithTheirAnswers()
    {
        var src = new CsvQuestionSource(SeedDir());
        // file name -> answer, as stored in galerij.csv
        var stored = CsvQuestionSource.ParseCsv(File.ReadAllText(Path.Combine(SeedDir(), "..", "galerij", "galerij.csv")))
            .Skip(1).Where(r => r.Count > 4)
            .ToDictionary(r => Path.GetFullPath(Path.Combine(SeedDir(), "..", "galerij", r[4])), r => r[3]);
        for (int i = 0; i < 20; i++)
        {
            var q = src.Draw(RoundState.Galerij)!;
            for (int p = 0; p < 8; p++) Assert.Equal(stored[q.Pictures![p]], q.Answers[p]);
            Assert.NotEqual(q.Answers.Order(StringComparer.OrdinalIgnoreCase), q.Answers);
        }
    }

    [Fact]
    public void BeforeStart_NothingMovesAndNothingIsShownToGuess()
    {
        var s = Game();
        Assert.Equal(-1, s.Round.Slide);
        Assert.False(_rounds.NextTurn(s));
        Assert.False(RoundService.NextSlide(s));
        Assert.Equal(MarkResult.Stale, _scoring.MarkAnswer(s, 0).Result);
        Assert.True(RoundService.StartSlides(s));
        Assert.False(RoundService.StartSlides(s));
        Assert.Equal(0, s.Round.Slide);
    }

    [Fact]
    public void Slideshow_OnlyThePictureOnScreenCanBeMarked_AndScores15()
    {
        var s = Game();
        var first = s.Round.CandidateId;
        RoundService.StartSlides(s);
        var before = Score(s, first);

        Assert.Equal(MarkResult.Stale, _scoring.MarkAnswer(s, 3).Result);
        var outcome = _scoring.MarkAnswer(s, 0);
        Assert.True(outcome.MovedOn);
        Assert.Equal(1, s.Round.Slide);
        Assert.Equal(before + 15, Score(s, first));
        // a second tap on the same picture neither scores nor skips
        Assert.Equal(MarkResult.AlreadyMarked, _scoring.MarkAnswer(s, 0).Result);
        Assert.Equal(1, s.Round.Slide);
        Assert.Equal(first, s.Round.CandidateId);
    }

    [Fact]
    public void AfterTheLastPicture_TheOthersNameWhatIsOpen_ThenTheSetIsReviewed()
    {
        var s = Game();
        var order = s.PlayerOrder;
        var first = s.Round.CandidateId;
        var quizmaster = s.Round.QuizmasterId;
        RoundService.StartSlides(s);
        for (int i = 0; i < 8; i++) Assert.True(RoundService.NextSlide(s));   // all passed

        var second = s.Round.CandidateId;
        Assert.NotEqual(first, second);
        Assert.NotEqual(quizmaster, second);
        var before = Score(s, second);
        Assert.Equal(MarkResult.Marked, _scoring.MarkAnswer(s, 5).Result);   // any open answer now
        Assert.Equal(before + 15, Score(s, second));

        _rounds.NextTurn(s);   // the last candidate passes
        Assert.True(s.Round.QuestionClosed);
        Assert.True(_rounds.Continue(s));
        Assert.Equal(2, s.Round.QuestionIndex);
        Assert.Equal(-1, s.Round.Slide);
        Assert.All(s.Round.AnswerTiles, t => Assert.False(t));
        Assert.Contains(s.Round.CandidateId, order);
    }

    [Fact]
    public void AllEightInTheSlideshow_ClosesTheSet()
    {
        var s = Game();
        var first = s.Round.CandidateId;
        RoundService.StartSlides(s);
        for (int i = 0; i < 8; i++) Assert.Equal(MarkResult.Marked, _scoring.MarkAnswer(s, i).Result);
        Assert.True(s.Round.QuestionClosed);
        Assert.Equal(first, s.Round.CandidateId);
    }

    [Fact]
    public void Payload_KeepsThemeFileNamesAndMissedPicturesSecret()
    {
        var s = Game();
        var q = s.Round.Question!;
        RoundService.StartSlides(s);

        var playing = Payload(s);
        Assert.Equal(JsonValueKind.Null, playing.GetProperty("questionText").ValueKind);
        Assert.Equal(8, playing.GetProperty("pictures").GetArrayLength());
        var json = playing.GetRawText();
        Assert.All(q.Pictures!, p => Assert.DoesNotContain(Path.GetFileName(Path.GetDirectoryName(p))! + "/", json));
        Assert.All(q.Answers, a => Assert.DoesNotContain(JsonSerializer.Serialize(RoundService.FirstAlternative(a)), json));

        for (int i = 0; i < 8; i++) RoundService.NextSlide(s);
        Assert.Equal(JsonValueKind.Null, Payload(s).GetProperty("pictures").ValueKind);

        _rounds.NextTurn(s);
        var closed = Payload(s);
        Assert.Equal(q.Text, closed.GetProperty("questionText").GetString());
        Assert.Equal(8, closed.GetProperty("pictures").GetArrayLength());
        Assert.Equal(8, closed.GetProperty("closedAnswers").GetArrayLength());
    }

    [Fact]
    public void NotPlayableWithPhysicalCards()
    {
        var s = Game();
        s.EnabledRounds.Add(RoundState.Galerij);
        Assert.True(RoundService.IsPlayable(s, RoundState.Galerij));
        s.QuestionMode = QuestionMode.PhysicalCards;
        Assert.False(RoundService.IsPlayable(s, RoundState.Galerij));
    }
}
