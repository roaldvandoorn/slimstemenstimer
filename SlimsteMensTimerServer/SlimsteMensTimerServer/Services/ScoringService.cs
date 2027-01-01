using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

public enum MarkResult
{
    Marked,
    AlreadyMarked,
    OutOfRange,
    Stale           // the request belongs to a question that has already been replaced
}

public record ScoreChange(string PlayerId, string Name, int Score);

/// <summary>What one correct answer did; the controller turns this into SignalR events.</summary>
public record MarkOutcome(MarkResult Result)
{
    public string? Revealed { get; init; }
    public List<ScoreChange> Scores { get; } = new();
    /// <summary>Puzzel (internal mode): context with the marked keyword, taken before the question ends.</summary>
    public object? ConceptsPayload { get; init; }
    /// <summary>The answers were complete, so the server moved on.</summary>
    public bool MovedOn { get; set; }
    /// <summary>Finale: the opponent reached 0.</summary>
    public bool GameOver { get; set; }
}

/// <summary>
/// A correct answer: mark it, award the points (#25) and, when all answers are given, move on.
/// The points are awarded before the roles move, so the next starter is chosen on the new scores.
/// One lock per session: a double tap can neither score twice nor mark the next question.
/// </summary>
public class ScoringService
{
    private readonly SessionStore _store;
    private readonly RoundService _rounds;

    public ScoringService(SessionStore store, RoundService rounds)
    {
        _store  = store;
        _rounds = rounds;
    }

    /// <summary>Marks an answer tile (Open Deur, Puzzel, Ingelijst, Finale).</summary>
    public MarkOutcome MarkAnswer(Session session, int tileIndex, int? questionIndex = null)
    {
        lock (session)
        {
            var ctx = session.Round;
            if (questionIndex is not null && questionIndex != ctx.QuestionIndex)
                return new(MarkResult.Stale);
            if (tileIndex < 0 || tileIndex >= ctx.AnswerTiles.Length)
                return new(MarkResult.OutOfRange);
            if (ctx.AnswerTiles[tileIndex])
                return new(MarkResult.AlreadyMarked);
            // De Galerij: during the slideshow only the picture on screen can be marked
            var inSlideshow = RoundService.InSlideshow(ctx);
            if (inSlideshow && tileIndex != ctx.Slide)
                return new(MarkResult.Stale);

            RoundService.MarkTile(session, tileIndex);

            var outcome = new MarkOutcome(MarkResult.Marked)
            {
                Revealed = ctx.RevealedAnswers.ElementAtOrDefault(tileIndex),
                // Puzzel: concepts light up. Collectief Geheugen: the next answer is worth more.
                ConceptsPayload = ctx.Round is RoundState.Puzzel or RoundState.CollectiefGeheugen
                                  && ctx.Question is not null
                    ? RoundService.BuildRoundPayload(session)
                    : null
            };

            var points = ctx.Round == RoundState.CollectiefGeheugen
                ? RoundService.StoryStep * ctx.AnswerTiles.Count(t => t)   // counted per story, across candidates
                : RoundService.CandidatePoints(ctx.Round, ctx.QuestionIndex);
            Award(session, ctx.CandidateId, points, outcome);

            bool complete = ctx.AnswerTiles.All(t => t);

            if (ctx.Round == RoundState.Finale)
            {
                // The candidate gets nothing; the other finalist pays
                var opponentId = RoundService.FinaleOpponentOfCandidate(session);
                if (opponentId is not null)
                {
                    Award(session, opponentId, -RoundService.PointsPerAnswer(RoundState.Finale), outcome);
                    outcome.GameOver = session.Players.TryGetValue(opponentId, out var p) && p.Score <= 0;
                }
                if (!outcome.GameOver && complete && !ctx.QuestionClosed)
                {
                    _rounds.NextTurn(session);
                    outcome.MovedOn = true;
                }
            }
            else if (RoundService.IsQuestionRound(ctx.Round) && !ctx.RoundComplete && !ctx.QuestionClosed && complete)
            {
                RoundService.EndQuestion(session);
                outcome.MovedOn = true;
            }
            else if (inSlideshow && !ctx.QuestionClosed)
            {
                outcome.MovedOn = RoundService.NextSlide(session);
            }

            return outcome;
        }
    }

    /// <summary>3-6-9 ✓: points on the scoring questions, mark the question tile, next question.</summary>
    public MarkOutcome CorrectRound369(Session session, int? questionIndex = null)
    {
        lock (session)
        {
            var ctx = session.Round;
            if (ctx.QuestionClosed || (questionIndex is not null && questionIndex != ctx.QuestionIndex))
                return new(MarkResult.Stale);

            var tileIndex = ctx.QuestionIndex - 1;
            if (tileIndex < 0 || tileIndex >= ctx.AnswerTiles.Length)
                return new(MarkResult.OutOfRange);

            var scores = new MarkOutcome(MarkResult.Marked);
            Award(session, ctx.CandidateId, RoundService.CandidatePoints(ctx.Round, ctx.QuestionIndex), scores);

            RoundService.CorrectRound369(session);

            return scores with { Revealed = ctx.RevealedAnswers.ElementAtOrDefault(tileIndex) };
        }
    }

    private void Award(Session session, string playerId, int delta, MarkOutcome outcome)
    {
        if (delta == 0) return;
        // The Finale only ever takes points away (AdjustScore refuses an increase)
        var (player, changed, _) = _store.AdjustScore(session.Id, playerId, delta);
        if (changed && player is not null)
            outcome.Scores.Add(new ScoreChange(player.Id, player.Name, player.Score));
    }
}
