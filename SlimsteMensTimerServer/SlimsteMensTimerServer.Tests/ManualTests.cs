namespace SlimsteMensTimerServer.Tests;

/// <summary>Each page asks help.js for one "## " chapter of docs/HANDLEIDING.md.</summary>
public class ManualTests
{
    private static string RepoFile(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "HANDLEIDING.md")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, Path.Combine(parts));
    }

    [Theory]
    [InlineData("lobby.html", "Lobby")]
    [InlineData("scoreboard.html", "Scorebord")]
    [InlineData("player.html", "Telefoon")]
    public void EveryPageHasItsChapter(string page, string chapter)
    {
        var html = File.ReadAllText(RepoFile("SlimsteMensTimerServer", "SlimsteMensTimerServer", "wwwroot", page));
        Assert.Contains($"data-chapter=\"{chapter}\"", html);
        Assert.Contains($"## {chapter}", File.ReadAllLines(RepoFile("docs", "HANDLEIDING.md")));
    }
}
