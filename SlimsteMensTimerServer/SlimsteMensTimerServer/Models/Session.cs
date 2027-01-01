using System.Collections.Concurrent;

namespace SlimsteMensTimerServer.Models;

public class Session
{
    public string Id { get; set; } = string.Empty;
    public SessionState State { get; set; } = SessionState.Lobby;
    public ConcurrentDictionary<string, Player> Players { get; } = new();
    public List<string> PlayerOrder { get; set; } = new();
    public RoundContext Round { get; set; } = new();

    /// <summary>Rounds that take part in this game, chosen in the lobby. The Finale is always in.</summary>
    // De Galerij is off until the screens can show it (#33 G3); the lobby does not offer it yet.
    public HashSet<RoundState> EnabledRounds { get; } =
        new(Services.RoundService.RoundOrder.Where(r => r != RoundState.Galerij));

    /// <summary>Chosen in the lobby, applies to the whole game.</summary>
    public QuestionMode QuestionMode { get; set; } = QuestionMode.PhysicalCards;

    /// <summary>Set at game start when QuestionMode is Internal; null otherwise.</summary>
    public Services.IQuestionSource? QuestionSource { get; set; }

    /// <summary>Keys of the questions already asked in this game (no repeats within one game).</summary>
    public HashSet<string> AskedKeys { get; } = new();

    /// <summary>Topics drawn so far in this game and in the current round (topic balancing).</summary>
    public Services.TopicTally Topics { get; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivity { get; set; } = DateTime.UtcNow;
}
