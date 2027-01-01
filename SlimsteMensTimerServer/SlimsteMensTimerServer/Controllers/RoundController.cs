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
    private readonly ScoringService _scoring;
    private readonly IHubContext<GameHub> _hub;

    public RoundController(SessionStore store, RoundService rounds, ScoringService scoring,
        IHubContext<GameHub> hub)
    {
        _store   = store;
        _rounds  = rounds;
        _scoring = scoring;
        _hub     = hub;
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

        if (Enum.TryParse<RoundState>(roundName, ignoreCase: true, out var wanted)
            && RoundService.RoundOrder.Contains(wanted) && !RoundService.IsPlayable(session, wanted))
            return Conflict(new { error = $"Round '{roundName}' is switched off for this game." });

        if (!_rounds.InitialiseNamedRound(session, roundName))
            return BadRequest(new { error = $"Unknown round '{roundName}'. Valid values: opendeur, puzzel, ingelijst, galerij, collectiefgeheugen, finale." });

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

        if (session.Round.QuestionClosed)
            return Conflict(new { error = "The question is over; use continue." });

        if (RoundService.IsQuestionRound(session.Round.Round))
        {
            lock (session) RoundService.EndQuestion(session);
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        RoundService.NextQuestion(session);
        await _hub.Clients.Group(sessionId)
            .SendAsync("QuestionAdvanced", session.Round.QuestionIndex, session.Round.Question?.Text);
        return Ok(new { questionIndex = session.Round.QuestionIndex });
    }

    // POST /api/sessions/{sessionId}/rounds/marktile/{tileIndex}?questionIndex=n
    // Marks an answer tile as correct and awards the points to the candidate (ScoringService).
    // Finale: the opponent of the answering finalist loses 20 points (the game ends if that
    // brings them to 0). All answers given -> the server moves on at once.
    // questionIndex (optional) guards against a late tap hitting the next question (409).
    [HttpPost("marktile/{tileIndex:int}")]
    public async Task<IActionResult> MarkTile(string sessionId, int tileIndex,
        [FromQuery] int? questionIndex = null)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        var outcome = _scoring.MarkAnswer(session, tileIndex, questionIndex);
        switch (outcome.Result)
        {
            case MarkResult.OutOfRange:
                return BadRequest(new { error = $"Tile index {tileIndex} is out of range for this round." });
            case MarkResult.Stale:
                return Conflict(new { error = "That question is over." });
            case MarkResult.AlreadyMarked:
                return Ok(new { tileIndex, marked = true });
        }

        await BroadcastScores(sessionId, outcome);
        await _hub.Clients.Group(sessionId)
            .SendAsync("TileMarked", tileIndex, session.Round.Round.ToString(), outcome.Revealed);

        // Puzzel (internal mode): the marked keyword's concepts light up on the boards. Same
        // candidate and question, so running clocks are not affected by this RoundChanged.
        if (outcome.ConceptsPayload is not null)
            await _hub.Clients.Group(sessionId).SendAsync("RoundChanged", outcome.ConceptsPayload);

        if (outcome.GameOver)
        {
            // Show the remaining answers on the end screen
            if (RoundService.CloseForGameEnd(session))
                await BroadcastRoundChanged(sessionId, session);
            _store.EndSession(sessionId);
            await _hub.Clients.Group(sessionId).SendAsync("GameEnded");
            _store.DeleteSession(sessionId);
            return Ok(new { tileIndex, marked = true, gameEnded = true });
        }

        if (outcome.MovedOn)
            await BroadcastRoundChanged(sessionId, session);

        return Ok(new { tileIndex, marked = true });
    }

    // POST /api/sessions/{sessionId}/rounds/correct?questionIndex=n
    // Round369 only: quizmaster signals a correct answer.
    // Awards the points (questions 3/6/9/12/15), marks the current question tile, advances the
    // question index (candidate stays) and broadcasts TileMarked + QuestionAdvanced + AnswerSound.
    [HttpPost("correct")]
    public async Task<IActionResult> Correct(string sessionId, [FromQuery] int? questionIndex = null)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });
        if (session.Round.Round != RoundState.Round369)
            return Conflict(new { error = "correct is only valid during Round369." });

        var tileIndex = session.Round.QuestionIndex - 1;  // 0-based
        var outcome = _scoring.CorrectRound369(session, questionIndex);
        if (outcome.Result != MarkResult.Marked)
            return Conflict(new { error = "That question is over." });

        await BroadcastScores(sessionId, outcome);
        await _hub.Clients.Group(sessionId)
            .SendAsync("TileMarked", tileIndex, RoundState.Round369.ToString(), outcome.Revealed);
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

    // POST /api/sessions/{sessionId}/rounds/skip?draw=n
    // Scoreboard's "Vraag overslaan" (#39): disables the question and draws another one, as long as
    // nobody has played on it. draw = the question the caller saw, so a double tap skips once (409).
    [HttpPost("skip")]
    public async Task<IActionResult> Skip(string sessionId, [FromQuery] int draw)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        lock (session)
        {
            if (draw != session.Round.DrawNumber || !RoundService.SkipQuestion(session))
                return Conflict(new { error = "This question cannot be skipped." });
        }
        await BroadcastRoundChanged(sessionId, session);
        return Ok(RoundContextPayload(session));
    }

    // POST /api/sessions/{sessionId}/rounds/gallery/start?candidateId=&questionIndex=
    // De Galerij: the candidate's Start shows the first picture.
    [HttpPost("gallery/start")]
    public async Task<IActionResult> StartSlides(string sessionId,
        [FromQuery] string? candidateId = null, [FromQuery] int? questionIndex = null)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        lock (session)
        {
            if (TurnMovedOn(session, candidateId, questionIndex) || !RoundService.StartSlides(session))
                return Conflict(new { error = "There are no pictures to start." });
        }
        await BroadcastRoundChanged(sessionId, session);
        return Ok(RoundContextPayload(session));
    }

    // POST /api/sessions/{sessionId}/rounds/gallery/next?slide=n&questionIndex=
    // De Galerij: the quizmaster passes the picture on screen ("Volgende"). "Goed" is marktile.
    // slide says which picture the caller saw, so a double tap does not skip one (409).
    [HttpPost("gallery/next")]
    public async Task<IActionResult> NextSlide(string sessionId,
        [FromQuery] int slide, [FromQuery] int? questionIndex = null)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        lock (session)
        {
            if (slide != session.Round.Slide || TurnMovedOn(session, null, questionIndex)
                || !RoundService.NextSlide(session))
                return Conflict(new { error = "That picture is gone." });
        }
        await BroadcastRoundChanged(sessionId, session);
        return Ok(RoundContextPayload(session));
    }

    // GET /api/sessions/{sessionId}/rounds/gallery/pictures/{token}/{index}
    // A picture of the current set, during the slideshow and in the review step only.
    [HttpGet("gallery/pictures/{token}/{index:int}")]
    public IActionResult Picture(string sessionId, string token, int index)
    {
        var session = _store.GetSession(sessionId);
        var ctx = session?.Round;
        if (ctx?.Question?.Pictures is not { } pictures || token != ctx.PictureToken
            || !RoundService.PicturesVisible(ctx) || index < 0 || index >= pictures.Count)
            return NotFound();

        var type = pictures[index].EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        return PhysicalFile(pictures[index], type);
    }

    // POST /api/sessions/{sessionId}/rounds/nextturn
    // Advances candidate/quizmaster roles per round rules.
    // Round369: both roles move in lockstep; auto-advances question when all players have attempted.
    // OpenDeur/Puzzel/Ingelijst: the question goes to the next candidate; after the last candidate
    //   the question is finished (see nextquestion). Broadcasts RoundChanged.
    // Finale: candidate toggles between finalists; question advances after both have gone.
    // Called by: "Volgende speler" (quizmaster and scoreboard, never the candidate) and the
    // Round369 quizmaster ✗. The optional candidateId/questionIndex say whose turn
    // the caller saw: when the turn has moved on since (both tapped at once), nothing happens (409).
    [HttpPost("nextturn")]
    public async Task<IActionResult> NextTurn(string sessionId,
        [FromQuery] string? candidateId = null, [FromQuery] int? questionIndex = null)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        if (session.Round.QuestionClosed)
            return Conflict(new { error = "The question is over; use continue." });

        if (RoundService.IsQuestionRound(session.Round.Round))
        {
            lock (session)
            {
                if (TurnMovedOn(session, candidateId, questionIndex))
                    return Conflict(new { error = "The turn has already moved on." });
                if (RoundService.InSlideshow(session.Round))
                    return Conflict(new { error = "The pictures are still being shown." });
                _rounds.NextTurn(session);
            }
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        if (session.Round.Round == RoundState.Finale)
        {
            // "Volgende speler": the other finalist gets the remaining answers,
            // or the next question starts. Clients re-render from the full context.
            lock (session)
            {
                if (TurnMovedOn(session, candidateId, questionIndex))
                    return Conflict(new { error = "The turn has already moved on." });
                _rounds.NextTurn(session);
            }
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

        bool questionAdvanced;
        lock (session)
        {
            // A second tap on ✗ carries the turn of the first one and is refused
            if (TurnMovedOn(session, candidateId, questionIndex))
                return Conflict(new { error = "The turn has already moved on." });
            questionAdvanced = _rounds.NextTurn(session);
        }

        // In Round369, ✗ triggers the turn; broadcast wrong-answer sound here.
        // The other rounds returned above without a sound.
        if (session.Round.Round == RoundState.Round369)
            await _hub.Clients.Group(sessionId).SendAsync("AnswerSound", "wrong");

        if (session.Round.QuestionClosed)
        {
            await BroadcastRoundChanged(sessionId, session);
            return Ok(RoundContextPayload(session));
        }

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

    private static bool TurnMovedOn(Session session, string? candidateId, int? questionIndex) =>
        session.Round.QuestionClosed
        || (candidateId is not null && candidateId != session.Round.CandidateId)
        || (questionIndex is not null && questionIndex != session.Round.QuestionIndex);

    // POST /api/sessions/{sessionId}/rounds/continue
    // Review step: "Volgende vraag / Volgende ronde" (scoreboard or quizmaster). 409 when there is
    // nothing to continue, so a second tap does nothing.
    [HttpPost("continue")]
    public async Task<IActionResult> Continue(string sessionId)
    {
        var session = _store.GetSession(sessionId);
        if (session is null) return NotFound();
        if (session.State != SessionState.Active)
            return Conflict(new { error = "Session is not Active." });

        bool continued;
        lock (session) continued = _rounds.Continue(session);
        if (!continued) return Conflict(new { error = "There is nothing to continue." });

        await BroadcastRoundChanged(sessionId, session);
        return Ok(RoundContextPayload(session));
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
            // De Galerij: the text is the theme, which nobody hears before the review step
            questionText  = session.Round.Round == RoundState.Galerij && !session.Round.QuestionClosed ? null : q.Text,
            answers       = q.Answers,
            conceptGroups = q.ConceptGroups,  // Puzzel: keyword index per concept (quizmaster sees the solution)
            instruction   = q.Instruction     // De Galerij: what to name, for the quizmaster only
        });
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task BroadcastScores(string sessionId, MarkOutcome outcome)
    {
        foreach (var s in outcome.Scores)
            await _hub.Clients.Group(sessionId).SendAsync("ScoreUpdated", s.PlayerId, s.Name, s.Score);
    }

    private async Task BroadcastRoundChanged(string sessionId, Session session)
        => await _hub.Clients.Group(sessionId).SendAsync("RoundChanged", RoundContextPayload(session));

    private static object RoundContextPayload(Session session)
        => RoundService.BuildRoundPayload(session);
}
