using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SlimsteMensTimerServer.Hubs;
using SlimsteMensTimerServer.Models;
using SlimsteMensTimerServer.Services;

namespace SlimsteMensTimerServer.Controllers;

[ApiController]
[Route("api/sessions/{sessionId}/rounds")]
public class RoundController : ControllerBase
{
    private readonly SessionStore _store;
    private readonly RoundService _rounds;
    private readonly IHubContext<GameHub> _hub;

    public RoundController(SessionStore store, RoundService rounds, IHubContext<GameHub> hub)
    {
        _store  = store;
        _rounds = rounds;
        _hub    = hub;
    }

    // POST /api/sessions/{sessionId}/rounds/start/{roundName}
    // Starts a named round: opendeur, puzzel, ingelijst, or finale.
    // Round369 is started automatically by POST /api/sessions/{id}/start (S7).
    [HttpPost("start/{roundName}")]
    public async Task<IActionResult> StartRound(string sessionId, string roundName)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        if (!_rounds.InitialiseNamedRound(session, roundName))
            return BadRequest(new { error = $"Unknown round '{roundName}'. Valid values: opendeur, puzzel, ingelijst, finale." });

        await BroadcastRoundChanged(sessionId, session);
        return Ok(RoundContextPayload(session));
    }

    // POST /api/sessions/{sessionId}/rounds/nextquestion
    // OpenDeur / Puzzel / Ingelijst: the quizmaster finishes the current question ("Volgende").
    // The next question starts with its own first candidate and quizmaster, tiles are reset;
    // after the last question the round is marked complete. Broadcasts RoundChanged.
    // Other rounds: advances the question index without changing candidate or quizmaster.
    [HttpPost("nextquestion")]
    public async Task<IActionResult> NextQuestion(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        if (RoundService.IsQuestionRound(session.Round.Round))
        {
            RoundService.EndQuestion(session);
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        RoundService.NextQuestion(session);
        await _hub.Clients.Group(sessionId)
            .SendAsync("QuestionAdvanced", session.Round.QuestionIndex, session.Round.Question?.Text);
        return Ok(new { questionIndex = session.Round.QuestionIndex });
    }

    // POST /api/sessions/{sessionId}/rounds/marktile/{tileIndex}
    // Marks an answer tile as correct.
    // Finale: the opponent of the answering finalist loses 20 points (the game ends if that
    // brings them to 0), and the question moves on as soon as all 5 answers are given.
    [HttpPost("marktile/{tileIndex:int}")]
    public async Task<IActionResult> MarkTile(string sessionId, int tileIndex)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        var tiles = session.Round.AnswerTiles;
        if (tileIndex < 0 || tileIndex >= tiles.Length)
            return BadRequest(new { error = $"Tile index {tileIndex} is out of range for this round." });

        bool finale = session.Round.Round == RoundState.Finale;

        // Idempotent in the Finale: an answer already given must not cost the opponent twice
        if (finale && tiles[tileIndex])
            return Ok(new { tileIndex, marked = true });

        RoundService.MarkTile(session, tileIndex);
        await _hub.Clients.Group(sessionId)
            .SendAsync("TileMarked", tileIndex, session.Round.Round.ToString(),
                       session.Round.RevealedAnswers.ElementAtOrDefault(tileIndex));

        // Puzzel (internal mode): the marked keyword's concepts light up on the boards. Same
        // candidate and question, so running clocks are not affected by this RoundChanged.
        if (session.Round.Round == RoundState.Puzzel && session.Round.Question is not null)
            await BroadcastRoundChanged(sessionId, session);

        if (finale)
        {
            if (await ApplyFinalePenaltyAsync(sessionId, session))
                return Ok(new { tileIndex, marked = true, gameEnded = true });

            if (session.Round.AnswerTiles.All(t => t))
            {
                _rounds.NextTurn(session);   // all answers given -> next question
                await BroadcastRoundChanged(sessionId, session);
            }
        }

        // OpenDeur / Puzzel / Ingelijst: all answers given -> the question ends at once
        if (RoundService.IsQuestionRound(session.Round.Round)
            && !session.Round.RoundComplete
            && session.Round.AnswerTiles.All(t => t))
        {
            RoundService.EndQuestion(session);
            await BroadcastRoundChanged(sessionId, session);
        }

        return Ok(new { tileIndex, marked = true });
    }

    // POST /api/sessions/{sessionId}/rounds/correct
    // Round369 only: quizmaster signals a correct answer.
    // Marks the current question tile, advances the question index (candidate stays),
    // and broadcasts TileMarked + QuestionAdvanced + AnswerSound('correct').
    [HttpPost("correct")]
    public async Task<IActionResult> Correct(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });
        if (session.Round.Round != RoundState.Round369)
            return Conflict(new { error = "correct is only valid during Round369." });

        var tileIndex = session.Round.QuestionIndex - 1;  // 0-based
        RoundService.CorrectRound369(session);
        var revealed = session.Round.RevealedAnswers.ElementAtOrDefault(tileIndex);

        await _hub.Clients.Group(sessionId)
            .SendAsync("TileMarked", tileIndex, RoundState.Round369.ToString(), revealed);
        // The candidate keeps the turn, the quizmaster becomes the candidate's right neighbour
        await _hub.Clients.Group(sessionId)
            .SendAsync("TurnAdvanced", session.Round.CandidateId, session.Round.QuizmasterId,
                       session.Round.QuestionIndex, session.Round.QuizmasterAttempt);
        await _hub.Clients.Group(sessionId)
            .SendAsync("QuestionAdvanced", session.Round.QuestionIndex, session.Round.Question?.Text);
        await _hub.Clients.Group(sessionId)
            .SendAsync("AnswerSound", "correct");

        return Ok(new { questionIndex = session.Round.QuestionIndex });
    }

    // POST /api/sessions/{sessionId}/rounds/nextturn
    // Advances candidate/quizmaster roles per round rules.
    // Round369: both roles move in lockstep; auto-advances question when all players have attempted.
    // OpenDeur/Puzzel/Ingelijst: the question goes to the next candidate; after the last candidate
    //   the question is finished (see nextquestion). Broadcasts RoundChanged.
    // Finale: candidate toggles between finalists; question advances after both have gone.
    // Called by: candidate's "Klaar" button (OpenDeur/Puzzel/Ingelijst), Round369 quizmaster ✗,
    // or the Finale finalist stopping the timer.
    [HttpPost("nextturn")]
    public async Task<IActionResult> NextTurn(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        if (RoundService.IsQuestionRound(session.Round.Round))
        {
            _rounds.NextTurn(session);
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        if (session.Round.Round == RoundState.Finale)
        {
            // Active finalist stopped the clock: other finalist gets the remaining answers,
            // or the next question starts. Clients re-render from the full context.
            _rounds.NextTurn(session);
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        bool questionAdvanced = _rounds.NextTurn(session);

        // In Round369, ✗ triggers the turn; broadcast wrong-answer sound here.
        // In Finale, nextturn is triggered by the finalist stopping their timer (neutral — no wrong sound).
        if (session.Round.Round == RoundState.Round369)
            await _hub.Clients.Group(sessionId).SendAsync("AnswerSound", "wrong");

        await _hub.Clients.Group(sessionId)
            .SendAsync("TurnAdvanced", session.Round.CandidateId, session.Round.QuizmasterId,
                       session.Round.QuestionIndex, session.Round.QuizmasterAttempt);

        if (questionAdvanced)
            await _hub.Clients.Group(sessionId)
                .SendAsync("QuestionAdvanced", session.Round.QuestionIndex, session.Round.Question?.Text);

        return Ok(new
        {
            candidateId      = session.Round.CandidateId,
            quizmasterId     = session.Round.QuizmasterId,
            questionIndex    = session.Round.QuestionIndex,
            quizmasterAttempt = session.Round.QuizmasterAttempt,
            questionAdvanced
        });
    }

    // GET /api/sessions/{sessionId}/rounds/answers?playerId=...
    // Internal question mode: the full answers of the current question, for the current quizmaster
    // only (403 for anyone else). Everybody else only ever sees answers that were marked correct
    // (RoundChanged / TileMarked). The player id is not a secret — fine for a house game.
    [HttpGet("answers")]
    public IActionResult GetAnswers(string sessionId, [FromQuery] string? playerId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });
        if (string.IsNullOrEmpty(playerId) || playerId != session.Round.QuizmasterId)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Only the quizmaster may see the answers." });

        var q = session.Round.Question;
        if (q is null)
            return Ok(new { questionIndex = session.Round.QuestionIndex, questionText = (string?)null, answers = Array.Empty<string>() });

        return Ok(new
        {
            questionIndex = session.Round.QuestionIndex,
            questionText  = q.Text,
            answers       = q.Answers,
            conceptGroups = q.ConceptGroups   // Puzzel: keyword index per concept (quizmaster sees the solution)
        });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Finale malus: a correct answer costs the other finalist 20 points. Points are never added
    // in the Finale. Returns true if the opponent reached 0 and the game was ended.
    private async Task<bool> ApplyFinalePenaltyAsync(string sessionId, Session session)
    {
        var opponentId = RoundService.FinaleOpponentOfCandidate(session);
        if (opponentId is null || !session.Players.TryGetValue(opponentId, out var opponent))
            return false;

        var updated = _store.UpdateScore(sessionId, opponentId, Math.Max(0, opponent.Score - 20));
        if (updated is null) return false;

        await _hub.Clients.Group(sessionId)
            .SendAsync("ScoreUpdated", opponentId, updated.Name, updated.Score);

        if (updated.Score > 0) return false;

        _store.EndSession(sessionId);
        await _hub.Clients.Group(sessionId).SendAsync("GameEnded");
        _store.DeleteSession(sessionId);
        return true;
    }

    private async Task BroadcastRoundChanged(string sessionId, Session session)
        => await _hub.Clients.Group(sessionId).SendAsync("RoundChanged", RoundContextPayload(session));

    private static object RoundContextPayload(Session session)
        => RoundService.BuildRoundPayload(session);
}
