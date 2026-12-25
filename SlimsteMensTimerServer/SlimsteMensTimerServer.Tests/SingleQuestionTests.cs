using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Phase 12b: create / edit / delete single questions, topics, per-round reset.</summary>
public class SingleQuestionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "slimste-single-" + Guid.NewGuid().ToString("N"));

    public SingleQuestionTests() => Directory.CreateDirectory(_root);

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

    private static string[] Od(string text, params string[] a) => new[] { text }.Concat(a).ToArray();
    private static IReadOnlyList<IReadOnlyList<string>> Tags(params string[] t) => new[] { (IReadOnlyList<string>)t };

    [Fact]
    public void Create_StoresInTheManualFile_WithTopics_AndSurvivesARestart()
    {
        var src = Source();
        var res = src.Create(RoundState.OpenDeur, Od("Welke vier testwoorden horen bij deze proefvraag?", "Alfaproef", "Betaproef", "Gammaproef", "Deltaproef"), Tags("wetenschap", "natuur"));

        Assert.True(res.Saved);
        Assert.Equal(79, src.GetPool(RoundState.OpenDeur).Total);
        Assert.True(File.Exists(Path.Combine(Data, "questions", "opendeur_handmatig.csv")));

        var item = Source().List(RoundState.OpenDeur).Single(q => q.Key == res.Key);
        Assert.Equal("opendeur_handmatig.csv", item.Origin);
        Assert.Equal(new[] { "wetenschap", "natuur" }, item.Topics.Single());
    }

    [Fact]
    public void Create_WithErrors_SavesNothing()
    {
        var src = Source();
        var res = src.Create(RoundState.OpenDeur, Od("Wat weet je over de Titanic?", "a", "b", "c", "d"), null);   // duplicate of the bank

        Assert.False(res.Saved);
        Assert.Contains(res.Report.Errors, e => e.Contains("duplicate question"));
        Assert.False(File.Exists(Path.Combine(Data, "questions", "opendeur_handmatig.csv")));
    }

    [Fact]
    public void Create_Ingelijst_MustBeSorted()
    {
        var unsorted = new[] { "Tien vruchten?" }.Concat("banaan,ananas,citroen,druif,framboos,kers,mango,peer,pruim,sinaasappel".Split(',')).ToArray();
        Assert.False(Source().Create(RoundState.Ingelijst, unsorted, null).Saved);
    }

    [Fact]
    public void Create_UnknownTopic_IsRejected()
    {
        var res = Source().Create(RoundState.OpenDeur, Od("Nieuwe vraag?", "a", "b", "c", "d"), Tags("bestaatniet"));
        Assert.False(res.Saved);
    }

    [Fact]
    public void Update_UserQuestion_RewritesItsRow_AndMayKeepItsOwnText()
    {
        var src = Source();
        var created = src.Create(RoundState.OpenDeur, Od("Eigen vraag?", "a", "b", "c", "d"), null);

        // same question text, one answer changed: must not clash with itself
        var res = src.Update(RoundState.OpenDeur, created.Key!, Od("Eigen vraag?", "a", "b", "c", "e"), Tags("taal"));

        Assert.True(res.Saved);
        Assert.NotEqual(created.Key, res.Key);
        Assert.Equal(79, src.GetPool(RoundState.OpenDeur).Total);
        var item = Source().List(RoundState.OpenDeur).Single(q => q.Text == "Eigen vraag?");
        Assert.Equal(new[] { "a", "b", "c", "e" }, item.Answers);
        Assert.Equal("taal", item.Topics.Single().Single());
    }

    [Fact]
    public void Update_BuiltInQuestion_MakesACopy_AndDisablesTheOriginal()
    {
        var src = Source();
        var original = src.List(RoundState.OpenDeur).First(q => q.Text.StartsWith("Wat weet je over de Titanic"));

        var res = src.Update(RoundState.OpenDeur, original.Key, Od(original.Text, "IJsberg", "1912", "Southampton", "Kapitein Smith"), null);

        Assert.True(res.Saved);
        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Total);   // one off, one on
        var after = Source().List(RoundState.OpenDeur);
        Assert.True(after.Single(q => q.Key == original.Key).Disabled);
        Assert.Equal("seed", after.Single(q => q.Key == original.Key).Origin);
        Assert.Contains(after, q => q.Key == res.Key && q.Origin == "opendeur_handmatig.csv" && !q.Disabled);
    }

    [Fact]
    public void Update_BuiltInQuestion_Unchanged_LeavesEverythingAsItWas()
    {
        var src = Source();
        var original = src.List(RoundState.OpenDeur).First(q => q.Origin == "seed");
        var before = src.GetPool(RoundState.OpenDeur).Total;

        var res = src.Update(RoundState.OpenDeur, original.Key, Od(original.Text, original.Answers[0], original.Answers[1], original.Answers[2], original.Answers[3]),
                             [new[] { "kunst" }]);

        Assert.True(res.Saved);
        Assert.Equal(original.Key, res.Key);
        var after = Source().List(RoundState.OpenDeur);   // fresh instance: topics survive a restart
        Assert.Equal(before, src.GetPool(RoundState.OpenDeur).Total);
        Assert.Single(after, q => q.Key == original.Key);
        var item = after.Single(q => q.Key == original.Key);
        Assert.False(item.Disabled);
        Assert.Equal("seed", item.Origin);
        Assert.Equal(["kunst"], item.Topics[0]);

        // no topics at all is an explicit choice and survives a restart too
        src.Update(RoundState.OpenDeur, original.Key, Od(original.Text, original.Answers[0], original.Answers[1], original.Answers[2], original.Answers[3]), null);
        Assert.Empty(Source().List(RoundState.OpenDeur).Single(q => q.Key == original.Key).Topics);
    }

    [Fact]
    public void Update_UnknownKey_Throws()
        => Assert.Throws<KeyNotFoundException>(() => Source().Update(RoundState.OpenDeur, "nope", Od("x?", "a", "b", "c", "d"), null));

    [Fact]
    public void Delete_RemovesUserQuestions_AndTheEmptyFile_ButNeverBuiltInOnes()
    {
        var src = Source();
        var created = src.Create(RoundState.OpenDeur, Od("Eigen vraag?", "a", "b", "c", "d"), null);
        var builtIn = src.List(RoundState.OpenDeur).First(q => q.Origin == "seed");

        Assert.False(src.Delete(RoundState.OpenDeur, builtIn.Key));
        Assert.True(src.Delete(RoundState.OpenDeur, created.Key!));

        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Total);
        Assert.False(File.Exists(Path.Combine(Data, "questions", "opendeur_handmatig.csv")));
    }

    private static string[] PuzzelFields() => new[] { "", "Nieuwwoord1", "N1", "N2", "N3", "N4", "Nieuwwoord2", "N5", "N6", "N7", "N8", "Nieuwwoord3", "N9", "N10", "N11", "N12" };

    [Fact]
    public void Puzzel_GetsTheNextNumber_AndGroupTopicsAreStoredPerGroup()
    {
        var src = Source();
        var topics = new IReadOnlyList<string>[] { new[] { "taal" }, new[] { "kunst", "wereld" }, Array.Empty<string>() };

        var res = src.Create(RoundState.Puzzel, PuzzelFields(), topics);

        Assert.True(res.Saved);
        Assert.True(File.Exists(Path.Combine(Data, "questions", "puzzel_handmatig.topics.csv")));
        var item = Source().List(RoundState.Puzzel).Single(q => q.Key == res.Key);
        Assert.Equal("Puzzel 56", item.Text);
        Assert.Equal(3, item.Topics.Count);
        Assert.Equal(new[] { "kunst", "wereld" }, item.Topics[1]);
        Assert.Empty(item.Topics[2]);
    }

    [Fact]
    public void Puzzel_Edit_KeepsItsNumber_AndSoughtWordRuleApplies()
    {
        var src = Source();
        var res = src.Create(RoundState.Puzzel, PuzzelFields(), null);

        var f = PuzzelFields(); f[2] = "Nieuwwoord1-deel";   // concept contains the sought word
        Assert.False(src.Update(RoundState.Puzzel, res.Key!, f, null).Saved);

        f[2] = "Anders";
        var ok = src.Update(RoundState.Puzzel, res.Key!, f, null);
        Assert.True(ok.Saved);
        Assert.Equal("Puzzel 56", src.List(RoundState.Puzzel).Single(q => q.Key == ok.Key).Text);
    }

    [Fact]
    public void ValidateOne_ReportsWithoutWriting()
    {
        var src = Source();
        var bad = src.ValidateOne(RoundState.OpenDeur, Od("Wat weet je over de Titanic?", "a", "b", "c", "d"), null);
        var good = src.ValidateOne(RoundState.OpenDeur, Od("Iets nieuws?", "a", "b", "c", "d"), null);

        Assert.False(bad.Ok);
        Assert.True(good.Ok);
        Assert.False(Directory.Exists(Path.Combine(Data, "questions")));
    }

    [Fact]
    public void ResetUsed_PerRound_OnlyClearsThatRound()
    {
        var src = Source();
        src.Draw(RoundState.OpenDeur);
        src.Draw(RoundState.Finale);

        src.ResetUsed(RoundState.OpenDeur);

        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Unused);
        Assert.Equal(107, src.GetPool(RoundState.Finale).Unused);
        Assert.Equal(107, Source().GetPool(RoundState.Finale).Unused);   // persisted
    }
}
