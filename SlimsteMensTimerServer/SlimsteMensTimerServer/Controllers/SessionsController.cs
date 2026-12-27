using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SlimsteMensTimerServer.Hubs;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController : ControllerBase
{
    private readonly SessionStore _store;
    private readonly IpAddressHelper _ipHelper;
    private readonly IHubContext<GameHub> _hub;
    private readonly RoundService _rounds;
    private readonly IQuestionSource _questions;

    public SessionsController(SessionStore store, IpAddressHelper ipHelper, IHubContext<GameHub> hub,
                              RoundService rounds, IQuestionSource questions)
    {
        _questions = questions;
        _store    = store;
        _ipHelper = ipHelper;
        _hub      = hub;
        _rounds   = rounds;
    }

    // POST /api/sessions
    [HttpPost]
    public IActionResult CreateSession()
    {
        var session = _store.CreateSession();
        var joinUrl = _ipHelper.BuildJoinUrl(session.Id);
        return CreatedAtAction(nameof(GetSession), new { sessionId = session.Id }, new
        {
            sessionId = session.Id,
            joinUrl
        });
    }

    // GET /api/sessions/{sessionId}
    [HttpGet("{sessionId}")]
    public IActionResult GetSession(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        return Ok(new
        {
            sessionId = session.Id,
            state = session.State.ToString(),
            questionMode = session.QuestionMode.ToString(),
            questionsAvailable = _questions.IsAvailable,
            rounds = RoundService.RoundOrder.Where(session.EnabledRounds.Contains).Select(r => r.ToString()),
            playerOrder = session.PlayerOrder,
            roundContext = RoundService.BuildRoundPayload(session),
            players = session.Players.Values.Select(p => new
            {
                playerId = p.Id,
                playerName = p.Name,
                p.Score,
                p.IsStale
            })
        });
    }

    // PUT /api/sessions/{sessionId}/playerorder
    [HttpPut("{sessionId}/playerorder")]
    public IActionResult SetPlayerOrder(string sessionId, [FromBody] SetPlayerOrderRequest request)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Lobby)
            return Conflict(new { error = "Can only set player order in Lobby state." });

        // Set equality rejects duplicates, missing IDs and unknown IDs in one check
        var validIds = session.Players.Keys.ToHashSet();
        if (request.Order is null || request.Order.Count != validIds.Count
            || !new HashSet<string>(request.Order).SetEquals(validIds))
            return BadRequest(new { error = "Order must be a permutation of the current player IDs." });

        session.PlayerOrder = new List<string>(request.Order);
        return Ok();
    }

    // PUT /api/sessions/{sessionId}/questionmode   body: { "mode": "PhysicalCards" | "Internal" }
    // Lobby only: the mode applies to the whole game. Internal needs the question bank.
    [HttpPut("{sessionId}/questionmode")]
    public async Task<IActionResult> SetQuestionMode(string sessionId, [FromBody] SetQuestionModeRequest request)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Lobby)
            return Conflict(new { error = "Can only set the question mode in Lobby state." });
        if (!Enum.TryParse<QuestionMode>(request?.Mode, ignoreCase: true, out var mode)
            || !Enum.IsDefined(mode))
            return BadRequest(new { error = "Mode must be 'PhysicalCards' or 'Internal'." });
        if (mode == QuestionMode.Internal && !_questions.IsAvailable)
            return Conflict(new { error = "The internal question bank is not available." });

        session.QuestionMode = mode;
        await _hub.Clients.Group(sessionId).SendAsync("QuestionModeChanged", mode.ToString());
        return Ok(new { questionMode = mode.ToString() });
    }

    // PUT /api/sessions/{sessionId}/roundselection   body: { "rounds": ["Round369", "OpenDeur", ...] }
    // Lobby only. The order is always the fixed game order; the Finale is always played.
    [HttpPut("{sessionId}/roundselection")]
    public IActionResult SetRoundSelection(string sessionId, [FromBody] SetRoundSelectionRequest request)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Lobby)
            return Conflict(new { error = "Can only choose the rounds in Lobby state." });

        var chosen = new List<RoundState>();
        foreach (var name in request?.Rounds ?? [])
        {
            var match = RoundService.RoundOrder.Where(r => r.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (match.Count == 0) return BadRequest(new { error = $"Unknown round '{name}'." });
            chosen.Add(match[0]);
        }

        session.EnabledRounds.Clear();
        session.EnabledRounds.UnionWith(chosen);
        session.EnabledRounds.Add(RoundState.Finale);
        return Ok(new { rounds = RoundService.RoundOrder.Where(session.EnabledRounds.Contains).Select(r => r.ToString()) });
    }

    // POST /api/sessions/{sessionId}/start
    [HttpPost("{sessionId}/start")]
    public async Task<IActionResult> StartSession(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Lobby)
            return Conflict(new { error = "Session is not in Lobby state." });
        if (session.Players.Count < 3)
            return Conflict(new { error = "At least 3 players are required to start." });

        // Default to join order when no drag-and-drop order was set
        if (session.PlayerOrder.Count == 0)
            session.PlayerOrder = session.Players.Values
                .OrderBy(p => p.JoinedAt)
                .Select(p => p.Id)
                .ToList();

        if (session.QuestionMode == QuestionMode.Internal)
        {
            if (!_questions.IsAvailable)
                return Conflict(new { error = "The internal question bank is not available." });
            session.QuestionSource = _questions;
        }

        _rounds.InitialiseFirstRound(session);

        if (!_store.StartSession(sessionId))
            return Conflict(new { error = "Session is not in Lobby state." });

        await _hub.Clients.Group(sessionId).SendAsync("GameStarted");
        await _hub.Clients.Group(sessionId).SendAsync("RoundChanged", RoundService.BuildRoundPayload(session));
        return Ok(new { state = "Active" });
    }

    // DELETE /api/sessions/{sessionId}
    [HttpDelete("{sessionId}")]
    public async Task<IActionResult> DeleteSession(string sessionId)
    {
        if (_store.GetSession(sessionId) is null) return NotFound();
        _store.EndSession(sessionId);
        await _hub.Clients.Group(sessionId).SendAsync("GameEnded");
        _store.DeleteSession(sessionId);
        return NoContent();
    }
}
