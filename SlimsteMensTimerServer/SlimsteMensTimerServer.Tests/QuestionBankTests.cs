using System.Text.Json;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Internal question mode: CSV loading, random draw without repeats, reveal-on-mark.</summary>
public class QuestionBankTests
{
    // Repository seed files (questions/seed), found relative to the test assembly.
    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private static CsvQuestionSource Seed() => new(SeedDir());

    [Fact]
    public void SeedFiles_LoadWithExpectedCounts()
    {
        var src = Seed();
        Assert.True(src.IsAvailable);
        Assert.Equal(217, src.Count(RoundState.Round369));
        Assert.Equal(78,  src.Count(RoundState.OpenDeur));
        Assert.Equal(55,  src.Count(RoundState.Puzzel));
        Assert.Equal(55,  src.Count(RoundState.Ingelijst));
        Assert.Equal(108,  src.Count(RoundState.Finale));
    }

    [Theory]
    [InlineData(RoundState.Round369, 1)]
    [InlineData(RoundState.OpenDeur, 4)]
    [InlineData(RoundState.Puzzel, 3)]
    [InlineData(RoundState.Ingelijst, 10)]
    [InlineData(RoundState.Finale, 5)]
    public void Draw_ReturnsExpectedAnswerCount(RoundState round, int answers)
    {
        var q = Seed().Draw(round)!;
        Assert.Equal(answers, q.Answers.Count);
        Assert.All(q.Answers, a => Assert.False(string.IsNullOrWhiteSpace(a)));
    }

    [Fact]
    public void Puzzel_HasTwelveConceptsInThreeGroupsOfFour()
    {
        var q = Seed().Draw(RoundState.Puzzel)!;
        Assert.Equal(12, q.Concepts.Count);
        Assert.Equal(12, q.ConceptGroups.Count);
        for (int g = 0; g < 3; g++) Assert.Equal(4, q.ConceptGroups.Count(x => x == g));
        Assert.Matches(@"^Puzzel \d+$", q.Text);
    }

    [Fact]
    public void Draw_NoRepeatUntilPoolExhausted_ThenStartsOver()
    {
        var src = Seed();
        var seen = new HashSet<string>();
        for (int i = 0; i < 78; i++) Assert.True(seen.Add(src.Draw(RoundState.OpenDeur)!.Text));
        // 41st draw: pool exhausted -> reset, still returns a question
        Assert.NotNull(src.Draw(RoundState.OpenDeur));
    }

    // #36: answers in random order, never alphabetical; the Puzzel concepts keep their keyword
    [Theory]
    [InlineData(RoundState.OpenDeur)]
    [InlineData(RoundState.Puzzel)]
    [InlineData(RoundState.Ingelijst)]
    [InlineData(RoundState.CollectiefGeheugen)]
    [InlineData(RoundState.Finale)]
    public void Draw_ShufflesAnswers_NeverAlphabetical(RoundState round)
    {
        var src = Seed();
        var stored = src.List(round).ToDictionary(q => q.Key);
        for (int i = 0; i < 40; i++)
        {
            var q = src.Draw(round)!;
            var original = stored[q.Key];
            Assert.NotEqual(q.Answers.OrderBy(a => a, StringComparer.OrdinalIgnoreCase), q.Answers);
            Assert.Equal(original.Answers.Order(), q.Answers.Order());
            for (int c = 0; c < q.Concepts.Count; c++)
            {
                var at = original.Concepts.ToList().IndexOf(q.Concepts[c]);
                Assert.Equal(original.Answers[at / 4], q.Answers[q.ConceptGroups[c]]);
            }
        }
    }

    [Fact]
    public void Csv_QuotedFieldsWithCommasAndEscapedQuotes()
    {
        var rows = CsvQuestionSource.ParseCsv("a,b\n\"x, y\",\"say \"\"hi\"\"\"\r\n");
        Assert.Equal(["x, y", "say \"hi\""], rows[1]);
    }

    // ── Round integration ────────────────────────────────────────────────────

    private static Session Game(QuestionMode mode, IQuestionSource? src = null)
    {
        var s = new Session { State = SessionState.Active, QuestionMode = mode, QuestionSource = src };
        foreach (var (id, score) in new[] { ("P1", 20), ("P2", 40), ("P3", 10), ("P4", 30) })
        {
            s.Players[id] = new Player { Id = id, Name = id, Score = score };
            s.PlayerOrder.Add(id);
        }
        return s;
    }

    [Fact]
    public void PhysicalCards_HasNoQuestionInPayload()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.PhysicalCards, Seed());   // source present but mode physical
        svc.InitialiseRound369(s);
        Assert.Null(s.Round.Question);
        var json = JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));
        Assert.Contains("\"questionText\":null", json);
    }

    [Fact]
    public void Internal_Round369_DrawsQuestionPerIndex_AndRevealsOnlyMarkedAnswer()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        var first = s.Round.Question!;
        Assert.Single(first.Answers);

        // Unmarked: the answer must not be anywhere in the public payload
        var before = JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));
        // (very short answers such as "4" occur in any JSON by chance, so only check real words)
        if (first.Answers[0].Length >= 4) Assert.DoesNotContain(first.Answers[0], before);

        RoundService.MarkTile(s, 0);
        RoundService.NextQuestion(s);
        Assert.NotSame(first, s.Round.Question);
        Assert.Equal(RoundService.FirstAlternative(first.Answers[0]), s.Round.RevealedAnswers[0]);
        Assert.Null(s.Round.RevealedAnswers[1]);
    }

    [Fact]
    public void Internal_Round369_QuizmasterAttempt_DrawsOtherQuestion_AndRevealsItsAnswer()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());   // 4 players
        svc.InitialiseRound369(s);
        var original = s.Round.Question!;

        svc.NextTurn(s); svc.NextTurn(s); svc.NextTurn(s);   // three candidates wrong
        Assert.True(svc.Continue(s));                        // past the review step

        Assert.True(s.Round.QuizmasterAttempt);
        Assert.Equal(1, s.Round.QuestionIndex);
        var extra = s.Round.Question!;
        Assert.NotSame(original, extra);
        Assert.NotEqual(original.Key, extra.Key);

        RoundService.CorrectRound369(s);   // the quizmaster answers the separate question correctly
        Assert.Equal(RoundService.FirstAlternative(extra.Answers[0]), s.Round.RevealedAnswers[0]);
    }

    [Fact]
    public void Internal_OpenDeur_PayloadNeverContainsUnmarkedAnswers()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        svc.InitialiseNamedRound(s, "opendeur");
        var q = s.Round.Question!;
        Assert.Equal(4, q.Answers.Count);

        RoundService.MarkTile(s, 2);
        var json = JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));
        // An unmarked answer may legitimately occur inside the revealed one ("Koraal" in "Koraalzee"), so look
        // for it with the revealed answer taken out; and a 1-3 char answer can occur in the JSON by chance.
        var revealed = JsonSerializer.Serialize(RoundService.FirstAlternative(q.Answers[2])).Trim('"');
        Assert.Contains(revealed, json, StringComparison.Ordinal);   // compared as encoded in JSON (\u00E9 etc.)
        var rest = json.Replace(revealed, "");
        foreach (var i in new[] { 0, 1, 3 })
            if (q.Answers[i].Length >= 4)
                Assert.DoesNotContain(JsonSerializer.Serialize(q.Answers[i]).Trim('"'), rest);
    }

    [Fact]
    public void Internal_NewQuestionDrawnWhenQuestionRoundAdvances()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        svc.InitialiseNamedRound(s, "ingelijst");
        var q1 = s.Round.Question!;
        RoundService.EndQuestion(s);
        Assert.True(svc.Continue(s));
        Assert.NotEqual(q1.Text, s.Round.Question!.Text);
        Assert.Equal(10, s.Round.AnswerTiles.Length);
        Assert.All(s.Round.RevealedAnswers, a => Assert.Null(a));
    }

    [Fact]
    public void Internal_Puzzel_ConceptGroupsRevealedPerMarkedKeyword()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        svc.InitialiseNamedRound(s, "puzzel");

        string Groups() => JsonSerializer.Serialize(RoundService.BuildRoundPayload(s));
        using (var doc = JsonDocument.Parse(Groups()))
            Assert.All(doc.RootElement.GetProperty("conceptGroups").EnumerateArray(), e => Assert.Equal(-1, e.GetInt32()));

        RoundService.MarkTile(s, 1);
        using var doc2 = JsonDocument.Parse(Groups());
        var groups = doc2.RootElement.GetProperty("conceptGroups").EnumerateArray().Select(e => e.GetInt32()).ToList();
        Assert.Equal(4, groups.Count(g => g == 1));
        Assert.Equal(8, groups.Count(g => g == -1));
    }

    [Fact]
    public void Internal_Finale_DrawsFiveAnswerQuestion()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        svc.InitialiseNamedRound(s, "finale");
        Assert.Equal(5, s.Round.Question!.Answers.Count);
    }

    [Fact]
    public void Round369_AfterQuestion15_NoQuestion()
    {
        var svc = new RoundService();
        var s = Game(QuestionMode.Internal, Seed());
        svc.InitialiseRound369(s);
        for (int i = 0; i < 15; i++) RoundService.NextQuestion(s);
        Assert.True(s.Round.QuestionIndex > 15);
        Assert.Null(s.Round.Question);
    }
}
