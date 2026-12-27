using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SlimsteMensTimerServer.Hubs;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

[ApiController]
[Route("api/sessions/{sessionId}/players")]
public class PlayersController : ControllerBase
{
    private readonly SessionStore _store;
    private readonly IHubContext<GameHub> _hub;

    public PlayersController(SessionStore store, IHubContext<GameHub> hub)
    {
        _store = store;
        _hub = hub;
    }

    // POST /api/sessions/{sessionId}/players
    [HttpPost]
    public async Task<IActionResult> RegisterPlayer(string sessionId, [FromBody] RegisterPlayerRequest request)
    {
        var (player, result) = _store.AddPlayer(sessionId, request.PlayerName);
        switch (result)
        {
            case AddPlayerResult.SessionNotFound:
                return NotFound();
            case AddPlayerResult.SessionEnded:
                return UnprocessableEntity(new { error = "Session has ended." });
            case AddPlayerResult.NameTaken:
                return Conflict(new { error = $"Name '{request.PlayerName}' is already taken in this session." });
            case AddPlayerResult.SessionFull:
                return Conflict(new { error = "This session is full." });
        }

        await _hub.Clients.Group(sessionId).SendAsync("PlayerJoined", player!.Id, player.Name, player.Score);
        return CreatedAtAction(nameof(GetPlayers), new { sessionId }, new
        {
            playerId = player.Id,
            playerName = player.Name,
            player.Score
        });
    }

    // GET /api/sessions/{sessionId}/players
    [HttpGet]
    public IActionResult GetPlayers(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        return Ok(session.Players.Values.Select(p => new
        {
            playerId = p.Id,
            playerName = p.Name,
            p.Score,
            lastSeen = p.LastSeen,
            p.IsStale
        }));
    }

    // PUT /api/sessions/{sessionId}/players/{playerId}/score
    [HttpPut("{playerId}/score")]
    public async Task<IActionResult> UpdateScore(string sessionId, string playerId,
        [FromBody] UpdateScoreRequest request)
    {
        var existing = _store.GetPlayer(sessionId, playerId);
        if (existing is null) return NotFound();

        // Finale: points are never added — scores can only go down
        var current = _store.GetSession(sessionId);
        if (current is not null && current.Round.Round == RoundState.Finale
            && request.Score > existing.Score)
            return Conflict(new { error = "Scores cannot increase during the Finale." });

        bool wasStale = existing.IsStale;
        var player = _store.UpdateScore(sessionId, playerId, request.Score);
        if (player is null) return NotFound();

        if (wasStale)
            await _hub.Clients.Group(sessionId).SendAsync("PlayerReturned", playerId);

        await _hub.Clients.Group(sessionId).SendAsync("ScoreUpdated", playerId, player.Name, player.Score);
        await EndGameIfFinalistAtZeroAsync(sessionId, player);

        return Ok(new { playerId, score = player.Score });
    }

    // POST /api/sessions/{sessionId}/players/{playerId}/score/adjust
    // Adds a delta to the server's score (clock ticks, ± buttons), so a phone with an old value
    // never overwrites points that were added elsewhere.
    [HttpPost("{playerId}/score/adjust")]
    public async Task<IActionResult> AdjustScore(string sessionId, string playerId,
        [FromBody] AdjustScoreRequest request)
    {
        bool wasStale = _store.GetPlayer(sessionId, playerId)?.IsStale ?? false;
        var (player, changed, result) = _store.AdjustScore(sessionId, playerId, request.Delta);

        if (result == AdjustScoreResult.NotFound) return NotFound();
        if (result == AdjustScoreResult.IncreaseRefused)
            return Conflict(new { error = "Scores cannot increase during the Finale.", score = player!.Score });

        if (wasStale)
            await _hub.Clients.Group(sessionId).SendAsync("PlayerReturned", playerId);

        if (changed)
        {
            await _hub.Clients.Group(sessionId).SendAsync("ScoreUpdated", playerId, player!.Name, player.Score);
            await EndGameIfFinalistAtZeroAsync(sessionId, player);
        }

        return Ok(new { playerId, score = player!.Score });
    }

    // PUT /api/sessions/{sessionId}/players/{playerId}/score/correct — host machine only
    // The host overrules a score (tap on the scoreboard tile). Unlike the phones, the host may
    // also raise a score in the Finale; 0 for a finalist ends the game.
    [HttpPut("{playerId}/score/correct")]
    public async Task<IActionResult> CorrectScore(string sessionId, string playerId,
        [FromBody] UpdateScoreRequest request)
    {
        if (!QuestionsController.IsHostMachine(HttpContext))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Alleen vanaf de hostcomputer." });
        if (request.Score < SessionStore.ScoreMin || request.Score > SessionStore.ScoreMax)
            return BadRequest(new { error = $"Score must be {SessionStore.ScoreMin}-{SessionStore.ScoreMax}." });

        var player = _store.UpdateScore(sessionId, playerId, request.Score);
        if (player is null) return NotFound();

        await _hub.Clients.Group(sessionId).SendAsync("ScoreUpdated", playerId, player.Name, player.Score);
        await EndGameIfFinalistAtZeroAsync(sessionId, player);

        return Ok(new { playerId, score = player.Score });
    }

    // Finale: the game ends when a finalist reaches zero
    private async Task EndGameIfFinalistAtZeroAsync(string sessionId, Player player)
    {
        var session = _store.GetSession(sessionId);
        if (session is null ||
            session.Round.Round != RoundState.Finale ||
            !session.Round.FinalistIds.Contains(player.Id) ||
            player.Score > 0)
            return;

        // Show the remaining answers on the end screen
        if (RoundService.CloseForGameEnd(session))
            await _hub.Clients.Group(sessionId)
                .SendAsync("RoundChanged", RoundService.BuildRoundPayload(session));

        _store.EndSession(sessionId);
        await _hub.Clients.Group(sessionId).SendAsync("GameEnded");
        _store.DeleteSession(sessionId);
    }

    // POST /api/sessions/{sessionId}/players/{playerId}/heartbeat
    [HttpPost("{playerId}/heartbeat")]
    public async Task<IActionResult> Heartbeat(string sessionId, string playerId)
    {
        var existing = _store.GetPlayer(sessionId, playerId);
        if (existing is null) return NotFound();

        bool wasStale = existing.IsStale;
        _store.UpdateHeartbeat(sessionId, playerId);

        if (wasStale)
            await _hub.Clients.Group(sessionId).SendAsync("PlayerReturned", playerId);

        return Ok();
    }
}
