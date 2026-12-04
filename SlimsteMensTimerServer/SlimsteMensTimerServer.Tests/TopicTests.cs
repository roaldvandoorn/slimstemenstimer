using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Phase 13: topics on import (columns, second file), built-in topics, balanced draw.</summary>
public class TopicTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "slimste-topics-" + Guid.NewGuid().ToString("N"));

    public TopicTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private string Data => Path.Combine(_root, "data");
    private CsvQuestionSource Source() => new(SeedDir(), dataDirectory: Data);

    private const string OdHeader = "questionText,answer1,answer2,answer3,answer4";
    private static string Od(string extraHeader, params string[] rows) =>
        OdHeader + extraHeader + "\n" + string.Join("\n", rows) + "\n";

    // ── built-in topics ──────────────────────────────────────────────────────

    [Fact]
    public void SeedTopics_AreLoaded_ForEveryRound()
    {
        var src = Source();
        foreach (var round in new[] { RoundState.Round369, RoundState.OpenDeur, RoundState.Puzzel, RoundState.Ingelijst, RoundState.Finale })
        {
            var list = src.List(round);
            Assert.True(list.Count(q => q.Topics.Any(g => g.Count > 0)) >= list.Count * 0.9, $"{round}: most questions should carry topics");
        }
        var titanic = src.List(RoundState.OpenDeur).First(q => q.Text.StartsWith("Wat weet je over de Titanic"));
        Assert.Equal(new[] { "geschiedenis", "techniek" }, titanic.Topics.Single());
        Assert.All(src.List(RoundState.Puzzel).Where(q => q.Topics.Count > 0), q => Assert.Equal(3, q.Topics.Count));
    }

    // ── import: topics column ────────────────────────────────────────────────

    [Fact]
    public void Import_TopicsColumn_IsStored_AndSurvivesARestart()
    {
        var src = Source();
        var (report, file) = src.CommitImport(RoundState.OpenDeur,
            Od(",topics", "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\",\"kunst;cultuur\"", "\"Vraag twee?\",\"e\",\"f\",\"g\",\"h\",\"\""));

        Assert.Equal(2, report.Accepted);
        Assert.NotNull(file);
        var after = Source().List(RoundState.OpenDeur);
        Assert.Equal(new[] { "kunst", "cultuur" }, after.Single(q => q.Text == "Vraag een?").Topics.Single());
        Assert.Empty(after.Single(q => q.Text == "Vraag twee?").Topics);
    }

    [Fact]
    public void Import_Puzzel_TopicsPerGroupColumns_AreStored()
    {
        var header = string.Join(",", QuestionValidator.Header(RoundState.Puzzel)) + ",topics1,topics2,topics3";
        var csv = header + "\n\"Puzzel 1\",\"Kw1\",\"A1\",\"A2\",\"A3\",\"A4\",\"Kw2\",\"B1\",\"B2\",\"B3\",\"B4\",\"Kw3\",\"C1\",\"C2\",\"C3\",\"C4\"," +
                  "\"kunst\",\"sport;wereld\",\"\"\n";
        var src = Source();

        var (report, _) = src.CommitImport(RoundState.Puzzel, csv);

        Assert.Equal(1, report.Accepted);
        var q = Source().List(RoundState.Puzzel).Single(x => x.Answers[0] == "Kw1");
        Assert.Equal(new[] { "kunst" }, q.Topics[0]);
        Assert.Equal(new[] { "sport", "wereld" }, q.Topics[1]);
        Assert.Empty(q.Topics[2]);
    }

    [Fact]
    public void Import_UnknownTopicInTheColumn_IsAnError()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur, Od(",topics", "\"Vraag?\",\"a\",\"b\",\"c\",\"d\",\"bestaatniet\""));

        Assert.Contains(report.Rows[0].Errors, e => e.Contains("unknown topic"));
    }

    // ── import: second file in the topics-file format ────────────────────────

    [Fact]
    public void Import_SecondTopicsFile_IsMergedOnQuestionText_AndReportsLeftovers()
    {
        var topics = "questionText,topics\n\"Vraag een?\",\"kunst;cultuur\"\n\"Bestaat niet?\",\"sport\"\n";
        var src = Source();

        var preview = src.PreviewImport(RoundState.OpenDeur, Od("", "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\"", "\"Vraag twee?\",\"e\",\"f\",\"g\",\"h\""), topics);
        Assert.Equal(new[] { "kunst", "cultuur" }, preview.Rows[0].Topics);
        Assert.Empty(preview.Rows[1].Topics!);
        Assert.Contains(preview.FileWarnings!, w => w.Contains("no matching question") && w.Contains("Bestaat niet"));
        Assert.Contains(preview.FileWarnings!, w => w.Contains("without topics"));

        src.CommitImport(RoundState.OpenDeur, Od("", "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\""), topics);
        Assert.Equal(new[] { "kunst", "cultuur" }, Source().List(RoundState.OpenDeur).Single(q => q.Text == "Vraag een?").Topics.Single());
    }

    [Fact]
    public void Import_SecondTopicsFile_UnknownTopic_RejectsThatQuestion_AndBadHeaderIsAFileError()
    {
        var csv = Od("", "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\"");
        var bad = Source().PreviewImport(RoundState.OpenDeur, csv, "questionText,topics\n\"Vraag een?\",\"nope\"\n");
        Assert.Contains(bad.Rows[0].Errors, e => e.Contains("unknown topic"));

        var wrongHeader = Source().PreviewImport(RoundState.OpenDeur, csv, "vraag,onderwerp\n\"Vraag een?\",\"kunst\"\n");
        Assert.NotEmpty(wrongHeader.FileErrors);
        Assert.Equal(0, wrongHeader.Accepted);
    }

    [Fact]
    public void Import_Puzzel_SecondTopicsFile_MatchesGroupsByName_ThenByPosition()
    {
        var header = string.Join(",", QuestionValidator.Header(RoundState.Puzzel));
        var csv = header + "\n\"Puzzel 1\",\"Hopliet\",\"A1\",\"A2\",\"A3\",\"A4\",\"Kw2\",\"B1\",\"B2\",\"B3\",\"B4\",\"Kw3\",\"C1\",\"C2\",\"C3\",\"C4\"\n";
        // 'Hoplite' is a typo of 'Hopliet': matched by position; the other groups by name
        var topics = "questionText,group,topics\n\"Puzzel 1\",\"Hoplite\",\"geschiedenis\"\n\"Puzzel 1\",\"Kw2\",\"sport\"\n\"Puzzel 1\",\"Kw3\",\"kunst\"\n";

        var preview = Source().PreviewImport(RoundState.Puzzel, csv, topics);

        var row = preview.Rows.Single();
        Assert.True(row.Ok);
        Assert.Equal(new[] { "geschiedenis" }, row.TopicGroups![0]);
        Assert.Equal(new[] { "sport" }, row.TopicGroups![1]);
        Assert.Equal(new[] { "kunst" }, row.TopicGroups![2]);
        Assert.Contains(row.Warnings, w => w.Contains("by position"));
    }

    // ── balanced draw ────────────────────────────────────────────────────────

    private string TinySeed(params (string Text, string Topics)[] questions)
    {
        var dir = Path.Combine(_root, "seed-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "opendeur.csv"),
            OdHeader + "\n" + string.Join("\n", questions.Select((q, i) => $"\"{q.Text}\",\"a{i}\",\"b{i}\",\"c{i}\",\"d{i}\"")) + "\n");
        File.WriteAllText(Path.Combine(dir, "opendeur.topics.csv"),
            "questionText,topics\n" + string.Join("\n", questions.Where(q => q.Topics.Length > 0).Select(q => $"\"{q.Text}\",\"{q.Topics}\"")) + "\n");
        return dir;
    }

    [Fact]
    public void Draw_PrefersATopicThatHasNotComeUpInTheRound()
    {
        var dir = TinySeed(("S1?", "sport"), ("S2?", "sport"), ("S3?", "sport"), ("K1?", "kunst"), ("K2?", "kunst"), ("K3?", "kunst"));
        for (int seed = 0; seed < 40; seed++)
        {
            var src = new CsvQuestionSource(dir, random: new Random(seed));
            var tally = new TopicTally();
            var first = src.Draw(RoundState.OpenDeur, null, tally)!;
            var second = src.Draw(RoundState.OpenDeur, null, tally)!;
            Assert.NotEqual(first.Text[0], second.Text[0]);   // S.. then K.. or the other way round
        }
    }

    [Fact]
    public void Draw_FallsBackWhenAllTopicsAreSeen_AndNeverFails()
    {
        var dir = TinySeed(("S1?", "sport"), ("S2?", "sport"), ("S3?", "sport"));
        var src = new CsvQuestionSource(dir, random: new Random(1));
        var tally = new TopicTally();
        var drawn = Enumerable.Range(0, 3).Select(_ => src.Draw(RoundState.OpenDeur, null, tally)).ToList();

        Assert.All(drawn, d => Assert.NotNull(d));
        Assert.Equal(3, drawn.Select(q => q!.Key).Distinct().Count());
        Assert.Equal(3, tally.Round["sport"]);
    }

    [Fact]
    public void Draw_QuestionsWithoutTopics_AreNeutral()
    {
        var dir = TinySeed(("S1?", "sport"), ("Zonder?", ""));
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 60; seed++)
        {
            var src = new CsvQuestionSource(dir, random: new Random(seed));
            var tally = new TopicTally();
            tally.Add(["sport"]);   // sport already came up this round
            seen.Add(src.Draw(RoundState.OpenDeur, null, tally)!.Text);
        }
        Assert.Contains("Zonder?", seen);
        Assert.Contains("S1?", seen);   // not blocked: it ties with the untagged one
    }

    [Fact]
    public void Draw_CanBeSwitchedOff()
    {
        var dir = TinySeed(("S1?", "sport"), ("S2?", "sport"), ("K1?", "kunst"));
        var firstLetters = new HashSet<char>();
        for (int seed = 0; seed < 60; seed++)
        {
            var src = new CsvQuestionSource(dir, random: new Random(seed)) { TopicBalance = false };
            var tally = new TopicTally();
            tally.Add(["kunst"]);   // with balancing on, only S.. could follow
            firstLetters.Add(src.Draw(RoundState.OpenDeur, null, tally)!.Text[0]);
        }
        Assert.Contains('K', firstLetters);
    }

    [Fact]
    public void Round_StartResetsTheRoundTally_ButNotTheGameTally()
    {
        var tally = new TopicTally();
        tally.Add(["sport", "kunst"]);
        tally.StartRound();

        Assert.Empty(tally.Round);
        Assert.Equal(1, tally.Game["sport"]);
    }
}
