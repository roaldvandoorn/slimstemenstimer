using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

public enum AddPlayerResult
{
    Success,
    SessionNotFound,
    SessionEnded,
    NameTaken,
    SessionFull
}

public enum AdjustScoreResult
{
    Success,
    NotFound,
    IncreaseRefused     // Finale: points are never added
}

/// <summary>
/// Thread-safe in-memory store for game sessions.
/// The ConcurrentDictionary handles concurrent add/remove safely.
/// Score writes are serialised, so a delta is never lost; other player property updates are
/// safe for this use case (small local-network game).
/// </summary>
public class SessionStore
{
    public const int ScoreMin = 0;
    public const int ScoreMax = 1000;

    private readonly ConcurrentDictionary<string, Session> _sessions = new();
    private readonly object _scoreLock = new();
    private readonly int _maxPlayersPerSession;

    // Session codes use unambiguous characters only (no 0/O, 1/I)
    private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;

    public SessionStore(IConfiguration config)
    {
        _maxPlayersPerSession = config.GetValue<int>("GameSettings:MaxPlayersPerSession", 8);
    }

    // ── Sessions ─────────────────────────────────────────────────────────────

    public Session CreateSession()
    {
        var session = new Session
        {
            Id = GenerateUniqueCode(),
            State = SessionState.Lobby,
            CreatedAt = DateTime.UtcNow,
            LastActivity = DateTime.UtcNow
        };
        _sessions[session.Id] = session;
        return session;
    }

    public Session? GetSession(string sessionId)
        => _sessions.TryGetValue(sessionId.ToUpperInvariant(), out var session) ? session : null;

    public IEnumerable<Session> GetAllSessions()
        => _sessions.Values;

    public bool DeleteSession(string sessionId)
        => _sessions.TryRemove(sessionId.ToUpperInvariant(), out _);

    public bool StartSession(string sessionId)
    {
        var session = GetSession(sessionId);
        if (session is null || session.State != SessionState.Lobby) return false;
        session.State = SessionState.Active;
        session.LastActivity = DateTime.UtcNow;
        return true;
    }

    public bool EndSession(string sessionId)
    {
        var session = GetSession(sessionId);
        if (session is null || session.State == SessionState.Ended) return false;
        session.State = SessionState.Ended;
        return true;
    }

    // ── Players ──────────────────────────────────────────────────────────────

    public (Player? Player, AddPlayerResult Result) AddPlayer(string sessionId, string playerName)
    {
        var session = GetSession(sessionId);
        if (session is null)
            return (null, AddPlayerResult.SessionNotFound);
        if (session.State == SessionState.Ended)
            return (null, AddPlayerResult.SessionEnded);
        if (session.Players.Count >= _maxPlayersPerSession)
            return (null, AddPlayerResult.SessionFull);
        if (session.Players.Values.Any(p =>
                string.Equals(p.Name, playerName, StringComparison.OrdinalIgnoreCase)))
            return (null, AddPlayerResult.NameTaken);

        var player = new Player
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            Name = playerName,
            Score = 60,
            LastSeen = DateTime.UtcNow
        };
        session.Players[player.Id] = player;
        session.LastActivity = DateTime.UtcNow;
        return (player, AddPlayerResult.Success);
    }

    public Player? UpdateScore(string sessionId, string playerId, int score)
    {
        var player = GetPlayer(sessionId, playerId);
        if (player is null) return null;

        lock (_scoreLock) player.Score = Math.Clamp(score, ScoreMin, ScoreMax);
        Touch(sessionId, player);
        return player;
    }

    /// <summary>
    /// Adds <paramref name="delta"/> to the current score, clamped to ScoreMin..ScoreMax.
    /// Changed is false when the score stayed the same (already at a limit).
    /// </summary>
    public (Player? Player, bool Changed, AdjustScoreResult Result) AdjustScore(
        string sessionId, string playerId, int delta)
    {
        var session = GetSession(sessionId);
        var player  = GetPlayer(sessionId, playerId);
        if (session is null || player is null) return (null, false, AdjustScoreResult.NotFound);

        if (delta > 0 && session.Round.Round == RoundState.Finale)
            return (player, false, AdjustScoreResult.IncreaseRefused);

        bool changed;
        lock (_scoreLock)
        {
            var score = (int)Math.Clamp((long)player.Score + delta, ScoreMin, ScoreMax);
            changed = score != player.Score;
            player.Score = score;
        }
        Touch(sessionId, player);
        return (player, changed, AdjustScoreResult.Success);
    }

    public Player? UpdateHeartbeat(string sessionId, string playerId)
    {
        var player = GetPlayer(sessionId, playerId);
        if (player is null) return null;

        player.LastSeen = DateTime.UtcNow;
        player.IsStale = false;
        GetSession(sessionId)!.LastActivity = DateTime.UtcNow;
        return player;
    }

    public Player? GetPlayer(string sessionId, string playerId)
    {
        var session = GetSession(sessionId);
        return session?.Players.TryGetValue(playerId, out var player) == true ? player : null;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private void Touch(string sessionId, Player player)
    {
        player.LastSeen = DateTime.UtcNow;
        player.IsStale = false;
        if (GetSession(sessionId) is { } session) session.LastActivity = DateTime.UtcNow;
    }

    private string GenerateUniqueCode()
    {
        string code;
        do { code = GenerateCode(); }
        while (_sessions.ContainsKey(code));
        return code;
    }

    private static string GenerateCode()
    {
        var chars = new char[CodeLength];
        for (int i = 0; i < CodeLength; i++)
            chars[i] = CodeChars[Random.Shared.Next(CodeChars.Length)];
        return new string(chars);
    }
}
