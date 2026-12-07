using SlimsteMensTimerServer.Models;

namespace SlimsteMensTimerServer.Services;

/// <summary>
/// Encapsulates all round-state mutation logic (initialisation, turn advancement,
/// tile marking). Controllers call these methods and then broadcast SignalR events.
/// </summary>
public class RoundService
{
    private static readonly Dictionary<RoundState, int> TileCounts = new()
    {
        [RoundState.OpenDeur]  = 4,
        [RoundState.Puzzel]    = 3,
        [RoundState.Ingelijst] = 10,
    };

    // ── Round initialisation ─────────────────────────────────────────────────

    public void InitialiseRound369(Session session)
    {
        var ctx = session.Round;
        ctx.Round          = RoundState.Round369;
        ctx.CandidateId    = session.PlayerOrder[0];
        ctx.QuizmasterId   = session.PlayerOrder[^1];
        ctx.QuestionIndex  = 1;
        ResetTiles(ctx, 15);
        ctx.TurnCycleCount = 0;
        ctx.QuizmasterAttempt = false;
        ctx.FinalistIds.Clear();
        ctx.CandidateOrder.Clear();
        ctx.RoundComplete  = false;
        session.Topics.StartRound();
        DrawQuestion(session);
    }

    /// <returns>false if roundName is not a recognised round.</returns>
    public bool InitialiseNamedRound(Session session, string roundName)
    {
        RoundState? roundState = roundName.ToLowerInvariant() switch
        {
            "opendeur"  => RoundState.OpenDeur,
            "puzzel"    => RoundState.Puzzel,
            "ingelijst" => RoundState.Ingelijst,
            "finale"    => RoundState.Finale,
            _           => null
        };
        if (roundState is null) return false;

        var ctx = session.Round;
        session.Topics.StartRound();
        ctx.Round          = roundState.Value;
        ctx.QuestionIndex  = 1;
        ctx.TurnCycleCount = 0;
        ctx.QuizmasterAttempt = false;
        ctx.FinalistIds.Clear();
        ctx.CandidateOrder.Clear();
        ctx.RoundComplete  = false;

        if (roundState.Value == RoundState.Finale)
            InitialiseFinale(session);
        else
            InitialiseStandardRound(session);

        return true;
    }

    // OpenDeur / Puzzel / Ingelijst share one algorithm (the quizmaster holds the answer card,
    // so he/she can never answer). There are as many questions as players and every player is
    // quizmaster exactly once:
    //  - CandidateOrder: the players who already started a question this round.
    //  - Every question starts with the lowest-scoring player who has not started yet (score
    //    at that moment, seat order breaks ties); the quizmaster is the player seated
    //    directly before that first candidate (PlayerOrder[index - 1]).
    //  - Within a question the candidates follow seat order (PlayerOrder), the quizmaster is skipped.
    private static void InitialiseStandardRound(Session session)
    {
        session.Round.CandidateOrder.Clear();
        StartQuestion(session, 1);
    }

    private static void StartQuestion(Session session, int questionIndex)
    {
        var ctx   = session.Round;
        var order = session.PlayerOrder;
        int n     = order.Count;

        ctx.QuestionIndex  = questionIndex;
        ctx.TurnCycleCount = 0;
        ResetTiles(ctx, TileCounts.GetValueOrDefault(ctx.Round, 0));
        DrawQuestion(session);

        var first = order
            .Where(id => !ctx.CandidateOrder.Contains(id))
            .OrderBy(id => session.Players[id].Score)
            .ThenBy(id => order.IndexOf(id))
            .First();
        ctx.CandidateOrder.Add(first);
        ctx.CandidateId  = first;
        ctx.QuizmasterId = order[(order.IndexOf(first) - 1 + n) % n];
    }

    /// <summary>
    /// OpenDeur / Puzzel / Ingelijst: finishes the current question. Starts the next question,
    /// or marks the round complete after the last one. No-op when already complete.
    /// </summary>
    public static void EndQuestion(Session session)
    {
        var ctx = session.Round;
        if (ctx.RoundComplete) return;

        if (ctx.QuestionIndex >= session.PlayerOrder.Count)
            ctx.RoundComplete = true;
        else
            StartQuestion(session, ctx.QuestionIndex + 1);
    }

    public static bool IsQuestionRound(RoundState round)
        => round is RoundState.OpenDeur or RoundState.Puzzel or RoundState.Ingelijst;

    private static void InitialiseFinale(Session session)
    {
        var ctx   = session.Round;
        var order = session.PlayerOrder;

        // Top-2 finalists by score descending (PlayerOrder tie-breaker)
        var finalists = order
            .OrderByDescending(id => session.Players[id].Score)
            .ThenBy(id => order.IndexOf(id))
            .Take(2)
            .ToList();

        ctx.FinalistIds = finalists;
        ResetTiles(ctx, 5);  // 5 correct answers per question
        DrawQuestion(session);

        // Quizmaster = random non-finalist
        var nonFinalists = order.Where(id => !finalists.Contains(id)).ToList();
        ctx.QuizmasterId = nonFinalists[Random.Shared.Next(nonFinalists.Count)];

        // Candidate = finalist with lower score (goes first each question)
        ctx.CandidateId = finalists
            .OrderBy(id => session.Players[id].Score)
            .ThenBy(id => finalists.IndexOf(id))
            .First();
    }

    // ── NextTurn ─────────────────────────────────────────────────────────────

    /// <returns>true if the question also advanced as a side-effect.</returns>
    public bool NextTurn(Session session)
    {
        return session.Round.Round switch
        {
            RoundState.Round369            => NextTurnRound369(session),
            RoundState.OpenDeur or
            RoundState.Puzzel or
            RoundState.Ingelijst           => NextTurnQuestionRound(session),
            RoundState.Finale              => NextTurnFinale(session),
            _                              => false
        };
    }

    /// <summary>
    /// Round369, wrong answer (✗). The quizmaster is fixed for the whole question; the question goes
    /// to the next player on the left, the quizmaster skipped (n−1 attempts). After the last failed
    /// candidate the quizmaster takes his own attempt on a separate question (index and tile stay);
    /// his right neighbour reads it. If that fails too, the next question starts with the player left
    /// of the quizmaster (the previous starter) and the quizmaster stays.
    /// </summary>
    /// <returns>true if the question (text) changed as a side-effect.</returns>
    private static bool NextTurnRound369(Session session)
    {
        var ctx   = session.Round;
        var order = session.PlayerOrder;
        int n     = order.Count;

        if (ctx.QuizmasterAttempt)
        {
            // The quizmaster's attempt failed: next question, circle continues, quizmaster unchanged
            var qIdx = order.IndexOf(ctx.CandidateId);
            ctx.QuizmasterAttempt = false;
            ctx.QuizmasterId = order[qIdx];
            ctx.CandidateId  = order[(qIdx + 1) % n];
            ctx.QuestionIndex++;
            ctx.TurnCycleCount = 0;
            DrawQuestion(session);
            return true;
        }

        ctx.TurnCycleCount++;

        if (ctx.TurnCycleCount < n - 1)
        {
            ctx.CandidateId = order[(order.IndexOf(ctx.CandidateId) + 1) % n];
            return false;
        }

        // All candidates failed: the quizmaster answers a separate question, read by his right neighbour
        var qm = order.IndexOf(ctx.QuizmasterId);
        ctx.QuizmasterAttempt = true;
        ctx.CandidateId  = order[qm];
        ctx.QuizmasterId = order[(qm - 1 + n) % n];
        DrawQuestion(session);
        return true;
    }

    /// <summary>
    /// Round369, correct answer (✓) by the current candidate (a normal candidate or the quizmaster
    /// in his own attempt): marks the tile of the question index (the revealed answer is that of the
    /// current question, which is the separate one during the quizmaster's attempt), then advances.
    /// The candidate keeps the turn; the new quizmaster is the candidate's right neighbour.
    /// </summary>
    public static void CorrectRound369(Session session)
    {
        var ctx = session.Round;
        MarkTile(session, ctx.QuestionIndex - 1);
        var order = session.PlayerOrder;
        int n = order.Count;
        ctx.QuizmasterId = order[(order.IndexOf(ctx.CandidateId) - 1 + n) % n];
        ctx.QuizmasterAttempt = false;
        NextQuestion(session);
    }

    // Candidate pressed "Klaar": the question goes to the next candidate in seat order.
    // After the last candidate (everyone except the quizmaster) the question is finished.
    private static bool NextTurnQuestionRound(Session session)
    {
        var ctx   = session.Round;
        var order = session.PlayerOrder;
        int n     = order.Count;

        if (ctx.RoundComplete) return false;

        ctx.TurnCycleCount++;
        if (ctx.TurnCycleCount >= n - 1)
        {
            EndQuestion(session);
            return true;
        }

        var idx = order.IndexOf(ctx.CandidateId);
        do { idx = (idx + 1) % n; }
        while (order[idx] == ctx.QuizmasterId);
        ctx.CandidateId = order[idx];
        return false;
    }

    // Finale: one question is played by both finalists. The finalist with the lowest score starts
    // (re-determined for every question); the other finalist may then still give the answers that
    // are left (AnswerTiles persist within a question). The question ends when all 5 answers are
    // given or when both finalists have had their turn.
    // Called when the active finalist stops the clock, or when the 5th answer is marked.
    /// <returns>true if a new question started.</returns>
    private static bool NextTurnFinale(Session session)
    {
        var ctx   = session.Round;
        var other = ctx.FinalistIds.FirstOrDefault(id => id != ctx.CandidateId);
        if (other is null) return false;

        ctx.TurnCycleCount++;

        bool answersLeft = ctx.AnswerTiles.Any(t => !t);
        if (ctx.TurnCycleCount < 2 && answersLeft)
        {
            ctx.CandidateId = other;
            return false;
        }

        // Question over — next question, tiles reset, lowest score goes first
        ctx.QuestionIndex++;
        ctx.TurnCycleCount = 0;
        ResetTiles(ctx, 5);
        DrawQuestion(session);
        ctx.CandidateId    = ctx.FinalistIds
            .OrderBy(id => session.Players[id].Score)
            .ThenBy(id => ctx.FinalistIds.IndexOf(id))
            .First();
        return true;
    }

    /// <summary>
    /// Finale only: the finalist who did NOT give the answer. Used for the 20-point penalty.
    /// </summary>
    public static string? FinaleOpponentOfCandidate(Session session)
        => session.Round.FinalistIds.FirstOrDefault(id => id != session.Round.CandidateId);

    // ── NextQuestion ─────────────────────────────────────────────────────────

    public static void NextQuestion(Session session)
    {
        session.Round.QuestionIndex++;
        session.Round.TurnCycleCount = 0;
        DrawQuestion(session);
    }

    // ── MarkTile ─────────────────────────────────────────────────────────────

    /// <returns>false if tileIndex is out of range.</returns>
    public static bool MarkTile(Session session, int tileIndex)
    {
        var tiles = session.Round.AnswerTiles;
        if (tileIndex < 0 || tileIndex >= tiles.Length) return false;
        tiles[tileIndex] = true;
        RevealAnswer(session.Round, tileIndex);
        return true;
    }

    // ── Question bank (Internal question mode) ───────────────────────────────

    private static void ResetTiles(RoundContext ctx, int count)
    {
        ctx.AnswerTiles     = new bool[count];
        ctx.RevealedAnswers = new string?[count];
    }

    /// <summary>
    /// Draws the question for the current question index. No-op (Question = null) when the game
    /// uses the physical cards, or when Round369 is over (index &gt; 15).
    /// </summary>
    private static void DrawQuestion(Session session)
    {
        var ctx = session.Round;
        ctx.Question = session.QuestionMode == QuestionMode.Internal
                       && session.QuestionSource is not null
                       && !(ctx.Round == RoundState.Round369 && ctx.QuestionIndex > 15)
            ? session.QuestionSource.Draw(ctx.Round, session.AskedKeys, session.Topics)
            : null;
        if (ctx.Question is { Key.Length: > 0 } q) session.AskedKeys.Add(q.Key);
    }

    // Marking a tile makes its answer public (scoreboard + all phones).
    private static void RevealAnswer(RoundContext ctx, int tileIndex)
    {
        if (ctx.Question is not { } q || tileIndex >= ctx.RevealedAnswers.Length) return;
        // 3-6-9: tile i belongs to question i+1 and holds that question's single answer
        var answer = ctx.Round == RoundState.Round369
            ? q.Answers.FirstOrDefault()
            : tileIndex < q.Answers.Count ? q.Answers[tileIndex] : null;
        if (answer is not null) ctx.RevealedAnswers[tileIndex] = FirstAlternative(answer);
    }

    /// <summary>"Muggen / Luizen" → "Muggen": the scoreboard shows only the first alternative.</summary>
    public static string FirstAlternative(string answer)
    {
        var i = answer.IndexOf(" / ", StringComparison.Ordinal);
        return i < 0 ? answer : answer[..i];
    }

    // ── SignalR payload ───────────────────────────────────────────────────────

    /// Builds the canonical RoundChanged payload used by all controllers.
    public static object BuildRoundPayload(Session session) => new
    {
        round         = session.Round.Round.ToString(),
        candidateId   = session.Round.CandidateId,
        quizmasterId  = session.Round.QuizmasterId,
        questionIndex = session.Round.QuestionIndex,
        answerTiles   = session.Round.AnswerTiles,
        finalistIds   = session.Round.FinalistIds,
        roundComplete = session.Round.RoundComplete,
        quizmasterAttempt = session.Round.QuizmasterAttempt,

        // Internal question mode. Never contains unmarked answers (see GET rounds/answers).
        questionMode    = session.QuestionMode.ToString(),
        questionText    = session.Round.Question?.Text,
        concepts        = session.Round.Question?.Concepts ?? (IReadOnlyList<string>)[],
        conceptGroups   = ConceptGroupsPublic(session.Round),
        revealedAnswers = session.Round.RevealedAnswers
    };

    // Puzzel: for every concept the index of its keyword once that keyword is marked, else -1.
    private static int[] ConceptGroupsPublic(RoundContext ctx)
    {
        if (ctx.Question is not { } q) return [];
        return q.ConceptGroups
            .Select(g => g < ctx.AnswerTiles.Length && ctx.AnswerTiles[g] ? g : -1)
            .ToArray();
    }
}
