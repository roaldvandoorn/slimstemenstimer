using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Tests;

/// <summary>Phase 12 (P3/P4): user question files, disabling, import validation with dry-run.</summary>
public class QuestionStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "slimste-store-" + Guid.NewGuid().ToString("N"));

    public QuestionStoreTests() => Directory.CreateDirectory(_root);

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

    private const string OpenDeurHeader = "questionText,answer1,answer2,answer3,answer4";

    private static string Od(params string[] rows) => OpenDeurHeader + "\n" + string.Join("\n", rows) + "\n";

    // ── Validator ────────────────────────────────────────────────────────────

    [Fact]
    public void Validator_AcceptsAValidNewQuestion()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur,
            Od("\"Welke vier testwoorden horen bij deze proefvraag?\",\"Alfaproef\",\"Betaproef\",\"Gammaproef\",\"Deltaproef\""));

        Assert.Empty(report.FileErrors);
        Assert.Equal(1, report.Accepted);
        Assert.Empty(report.Rows[0].Warnings);
    }

    [Fact]
    public void Validator_RejectsDuplicateQuestionAgainstTheBank_IgnoringCaseAndPunctuation()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur,
            Od("\"WIE ZIJN DE VIER EVANGELISTEN UIT HET NIEUWE TESTAMENT\",\"a\",\"b\",\"c\",\"d\""));

        Assert.Contains(report.Rows[0].Errors, e => e.Contains("duplicate question"));
    }

    [Fact]
    public void Validator_RejectsDuplicatesInsideTheFile_AndSameAnswerSet()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur, Od(
            "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\"",
            "\"Vraag een?\",\"w\",\"x\",\"y\",\"z\"",
            "\"Andere formulering\",\"D\",\"C\",\"B\",\"A\""));

        Assert.True(report.Rows[0].Ok);
        Assert.Contains(report.Rows[1].Errors, e => e.Contains("also on line 2"));
        Assert.Contains(report.Rows[2].Errors, e => e.Contains("same answer set"));
    }

    [Fact]
    public void Validator_WarnsForNearDuplicateAnswerLists()
    {
        // Bank: Titanic = IJsberg, 1912, Southampton, Onzinkbaar — 3 of 4 shared
        var report = Source().PreviewImport(RoundState.OpenDeur,
            Od("\"Over een schip\",\"IJsberg\",\"1912\",\"Southampton\",\"Kapitein\""));

        Assert.True(report.Rows[0].Ok);
        Assert.Contains(report.Rows[0].Warnings, w => w.Contains("near-duplicate"));
    }

    [Fact]
    public void Validator_RejectsBadFormat_PerRow()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur, Od(
            "\"Te weinig\",\"a\",\"b\"",
            "\"Leeg veld\",\"a\",\"\",\"c\",\"d\"",
            "\"Spatie\",\" a\",\"b\",\"c\",\"d\""));

        Assert.All(report.Rows, r => Assert.False(r.Ok));
        Assert.Equal(0, report.Accepted);
    }

    [Fact]
    public void Validator_WrongHeader_IsAFileError()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur, "vraag,a,b,c,d\n\"x\",\"1\",\"2\",\"3\",\"4\"\n");

        Assert.NotEmpty(report.FileErrors);
        Assert.Equal(0, report.Accepted);
    }

    [Fact]
    public void Validator_TopicsColumn_IsOptionalButChecked()
    {
        var report = Source().PreviewImport(RoundState.OpenDeur, OpenDeurHeader + ",topics\n" +
            "\"Vraag een?\",\"a\",\"b\",\"c\",\"d\",\"kunst;wereld\"\n" +
            "\"Vraag twee?\",\"e\",\"f\",\"g\",\"h\",\"bestaatniet\"\n");

        Assert.True(report.Rows[0].Ok);
        Assert.Contains(report.Rows[1].Errors, e => e.Contains("unknown topic"));
    }

    [Fact]
    public void Validator_Ingelijst_MustBeAlphabetical()
    {
        var header = "questionText," + string.Join(",", Enumerable.Range(1, 10).Select(i => "answer" + i));
        var sorted = string.Join(",", "ananas,banaan,citroen,druif,framboos,kers,mango,peer,pruim,sinaasappel".Split(',').Select(a => $"\"{a}\""));
        var unsorted = string.Join(",", "banaan,ananas,citroen,druif,framboos,kers,mango,peer,pruim,sinaasappel".Split(',').Select(a => $"\"{a}\""));

        var report = Source().PreviewImport(RoundState.Ingelijst,
            $"{header}\n\"Tien vruchten?\",{sorted}\n\"Tien vruchten, anders?\",{unsorted}\n");

        Assert.True(report.Rows[0].Ok);
        Assert.Contains(report.Rows[1].Errors, e => e.Contains("alphabetical"));
    }

    private static string PuzzelCsv(string keyword, string c1, string c2, string c3, string c4)
    {
        var header = string.Join(",", QuestionValidator.Header(RoundState.Puzzel));
        return header + "\n\"Puzzel 1\",\"" + keyword + "\",\"" + c1 + "\",\"" + c2 + "\",\"" + c3 + "\",\"" + c4 +
               "\",\"Nieuwwoord1\",\"N1\",\"N2\",\"N3\",\"N4\",\"Nieuwwoord2\",\"N5\",\"N6\",\"N7\",\"N8\"\n";
    }

    [Fact]
    public void Validator_Puzzel_SoughtWordMustNotBePartOfAConcept()
    {
        var report = Source().PreviewImport(RoundState.Puzzel, PuzzelCsv("Schildpad", "Schildpadsoep", "x1", "x2", "x3"));

        Assert.Contains(report.Rows[0].Errors, e => e.Contains("contains the sought word"));
    }

    [Fact]
    public void Validator_Puzzel_ConceptAlreadyInTheBank_IsRejected()
    {
        var report = Source().PreviewImport(RoundState.Puzzel, PuzzelCsv("Nieuwwoord0", "Waterloo", "x1", "x2", "x3"));

        Assert.Contains(report.Rows[0].Errors, e => e.Contains("already in the bank"));
    }

    // ── Import ───────────────────────────────────────────────────────────────

    [Fact]
    public void Preview_ChangesNothing()
    {
        var src = Source();
        src.PreviewImport(RoundState.OpenDeur, Od("\"Nieuwe vraag?\",\"a\",\"b\",\"c\",\"d\""));

        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Total);
        Assert.False(Directory.Exists(Path.Combine(Data, "questions")));
    }

    [Fact]
    public void Commit_ImportsValidRowsOnly_AndTheyAreDrawable_AlsoAfterARestart()
    {
        var src = Source();
        var (report, file) = src.CommitImport(RoundState.OpenDeur, Od(
            "\"Nieuwe vraag een?\",\"a\",\"b\",\"c\",\"d\"",
            "\"Kapotte rij\",\"a\"",
            "\"Nieuwe vraag twee?\",\"e\",\"f\",\"g\",\"h\""));

        Assert.NotNull(file);
        Assert.Equal(2, report.Accepted);
        Assert.Equal(1, report.Rejected);
        Assert.Equal(80, src.GetPool(RoundState.OpenDeur).Total);
        Assert.True(File.Exists(Path.Combine(Data, "questions", file!)));

        var restarted = Source();
        Assert.Equal(80, restarted.GetPool(RoundState.OpenDeur).Total);
        Assert.Contains(restarted.List(RoundState.OpenDeur), q => q.Text == "Nieuwe vraag een?" && q.Origin == file);
    }

    [Fact]
    public void Commit_WithFileErrors_WritesNothing()
    {
        var src = Source();
        var (report, file) = src.CommitImport(RoundState.OpenDeur, "foute,header\n\"x\",\"y\"\n");

        Assert.Null(file);
        Assert.NotEmpty(report.FileErrors);
        Assert.Equal(78, src.GetPool(RoundState.OpenDeur).Total);
    }

    [Fact]
    public void Commit_ThatIsImportedTwice_RejectsTheSecondTimeAsDuplicates()
    {
        var src = Source();
        var csv = Od("\"Nieuwe vraag een?\",\"a\",\"b\",\"c\",\"d\"");
        src.CommitImport(RoundState.OpenDeur, csv);

        var (report, file) = src.CommitImport(RoundState.OpenDeur, csv);

        Assert.Null(file);
        Assert.Equal(0, report.Accepted);
        Assert.Equal(79, src.GetPool(RoundState.OpenDeur).Total);
    }

    [Fact]
    public void Commit_Puzzel_RenumbersAfterTheExistingPuzzles()
    {
        var src = Source();
        var (report, _) = src.CommitImport(RoundState.Puzzel, PuzzelCsv("Nieuwwoord0", "Z1", "Z2", "Z3", "Z4"));

        Assert.Equal(1, report.Accepted);
        Assert.Contains(src.List(RoundState.Puzzel), q => q.Text == "Puzzel 56");
        Assert.Equal(56, src.GetPool(RoundState.Puzzel).Total);
    }

    [Fact]
    public void Commit_WithoutDataDirectory_Throws()
    {
        var src = new CsvQuestionSource(SeedDir());
        Assert.Throws<InvalidOperationException>(() => src.CommitImport(RoundState.OpenDeur, Od("\"x?\",\"a\",\"b\",\"c\",\"d\"")));
    }

    [Fact]
    public void InvalidRowsInAHandPlacedUserFile_AreSkippedAtLoad()
    {
        var dir = Path.Combine(Data, "questions");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "opendeur_mijn.csv"), Od(
            "\"Goede vraag?\",\"a\",\"b\",\"c\",\"d\"",
            "\"Wat weet je over de Titanic?\",\"x\",\"y\",\"z\",\"w\""));   // duplicate of the bank

        var src = Source();

        Assert.Equal(79, src.GetPool(RoundState.OpenDeur).Total);
    }

    // ── Disabling ────────────────────────────────────────────────────────────

    [Fact]
    public void DisabledQuestions_AreNotDrawnNorCounted_AndStayDisabledAfterARestart()
    {
        var src = Source();
        var item = src.List(RoundState.OpenDeur)[0];

        Assert.True(src.SetDisabled(RoundState.OpenDeur, item.Key, true));
        Assert.Equal(77, src.GetPool(RoundState.OpenDeur).Total);
        for (int i = 0; i < 77; i++) Assert.NotEqual(item.Key, src.Draw(RoundState.OpenDeur)!.Key);

        var restarted = Source();
        Assert.Equal(77, restarted.GetPool(RoundState.OpenDeur).Total);
        Assert.True(restarted.List(RoundState.OpenDeur).Single(q => q.Key == item.Key).Disabled);

        restarted.SetDisabled(RoundState.OpenDeur, item.Key, false);
        Assert.Equal(78, restarted.GetPool(RoundState.OpenDeur).Total);
    }

    [Fact]
    public void SetDisabled_UnknownKey_ReturnsFalse()
        => Assert.False(Source().SetDisabled(RoundState.OpenDeur, "nope", true));

    [Fact]
    public void WhenEverythingIsDisabled_DrawReturnsNull_AndTheBankIsNotAvailable()
    {
        var src = Source();
        foreach (var q in src.List(RoundState.Finale)) src.SetDisabled(RoundState.Finale, q.Key, true);

        Assert.Null(src.Draw(RoundState.Finale));
        Assert.False(src.IsAvailable);
    }
}

/// <summary>Phase 12 (P5): admin REST endpoints are host-machine only.</summary>
public class QuestionAdminControllerTests
{
    private static string SeedDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "questions", "seed")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "questions", "seed");
    }

    private static Microsoft.AspNetCore.Mvc.IActionResult? Call(string remote, Func<SlimsteMensTimerServer.Controllers.QuestionAdminController, Microsoft.AspNetCore.Mvc.IActionResult> f)
    {
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        http.Connection.RemoteIpAddress = System.Net.IPAddress.Parse(remote);
        http.Connection.LocalIpAddress = System.Net.IPAddress.Parse("192.168.1.5");
        var c = new SlimsteMensTimerServer.Controllers.QuestionAdminController(new CsvQuestionSource(SeedDir()))
        { ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = http } };
        return f(c);
    }

    [Fact]
    public void List_IsRefusedFromAPlayersPhone_AndAllowedOnTheHost()
    {
        var denied = (Microsoft.AspNetCore.Mvc.ObjectResult)Call("192.168.1.50", c => c.List("opendeur"))!;
        Assert.Equal(403, denied.StatusCode);

        Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(Call("127.0.0.1", c => c.List("opendeur")));
    }

    [Fact]
    public void UnknownRound_Is404_AndDisableIsRefusedRemotely()
    {
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundObjectResult>(Call("127.0.0.1", c => c.List("nope")));
        var denied = (Microsoft.AspNetCore.Mvc.ObjectResult)Call("192.168.1.50",
            c => c.SetDisabled("opendeur", "x", new(true)))!;
        Assert.Equal(403, denied.StatusCode);
    }
}
