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
        [RoundState.CollectiefGeheugen] = 5,
        [RoundState.Galerij]   = GalleryPictures,
    };

    /// <summary>De Galerij: pictures in a set.</summary>
    public const int GalleryPictures = 8;

    // ── Round order and selection (#34) ──────────────────────────────────────

    /// <summary>The fixed game order. A round that is switched off in the lobby is skipped.</summary>
    public static readonly RoundState[] RoundOrder =
    [
        RoundState.Round369, RoundState.OpenDeur, RoundState.Puzzel, RoundState.Ingelijst,
        RoundState.Galerij, RoundState.CollectiefGeheugen, RoundState.Finale
    ];

    public static bool IsPlayable(Session session, RoundState round)
        => round == RoundState.Finale
           || (session.EnabledRounds.Contains(round)
               // There are no physical cards for these rounds
               && (round is not (RoundState.CollectiefGeheugen or RoundState.Galerij)
                   || session.QuestionMode == QuestionMode.Internal)
               && (round != RoundState.Galerij || session.QuestionSource is null
                   || session.QuestionSource.GetPool(round).Total > 0));

    /// <summary>The round after the current one; null in the Finale or outside a game.</summary>
    public static RoundState? NextRound(Session session)
    {
        var i = Array.IndexOf(RoundOrder, session.Round.Round);
        if (i < 0) return null;
        foreach (var round in RoundOrder.Skip(i + 1))
            if (IsPlayable(session, round)) return round;
        return null;
    }

    /// <summary>Starts the game with the first selected round.</summary>
    public void InitialiseFirstRound(Session session)
    {
        var first = RoundOrder.First(r => IsPlayable(session, r));
        if (first == RoundState.Round369) InitialiseRound369(session);
        else InitialiseNamedRound(session, first.ToString());
    }

    // ── Scoring (#25) ────────────────────────────────────────────────────────

    /// <summary>
    /// Value of a correct answer in a round: what the ± buttons step with and the scoreboard shows.
    /// In the Finale it is what the opponent loses.
    /// </summary>
    public static int PointsPerAnswer(RoundState round) => round switch
    {
        RoundState.Round369  => 10,
        RoundState.OpenDeur  => 20,
        RoundState.Puzzel    => 30,
        RoundState.Ingelijst => 15,
        RoundState.Galerij   => 15,
        _                    => 20
    };

    /// <summary>Collectief Geheugen (#32): the n-th correct answer of a story is worth n × 10.</summary>
    public const int StoryStep = 10;

    /// <summary>What the next correct answer is worth (payload, ± buttons).</summary>
    public static int NextAnswerPoints(RoundContext ctx)
        => ctx.Round == RoundState.CollectiefGeheugen
            ? StoryStep * Math.Clamp(ctx.AnswerTiles.Count(t => t) + 1, 1, 5)
            : PointsPerAnswer(ctx.Round);

    /// <summary>Points the answering candidate gets: 3-6-9 only on 3/6/9/12/15, nothing in the Finale.</summary>
    public static int CandidatePoints(RoundState round, int questionIndex) => round switch
    {
        RoundState.Round369 => questionIndex % 3 == 0 && questionIndex <= 15 ? PointsPerAnswer(round) : 0,
        RoundState.OpenDeur or RoundState.Puzzel or RoundState.Ingelijst
            or RoundState.Galerij => PointsPerAnswer(round),
        _ => 0
    };

    // ── Review step (#23) ────────────────────────────────────────────────────

    // A question is over. With a question from the bank the answers are shown first and the
    // advance waits for Continue; with physical cards (nothing to show) it happens at once.
    private static void Finish(Session session, bool closesRound, Action<Session> advance)
    {
        var ctx = session.Round;
        if (ctx.Question is null) { advance(session); return; }
        ctx.QuestionClosed = true;
        ctx.ClosesRound    = closesRound;
        ctx.Pending        = advance;
    }

    /// <summary>
    /// "Volgende vraag / Volgende ronde": leaves the review step. After the last question of a
    /// round the next round starts. Returns false when there is nothing to continue.
    /// </summary>
    public bool Continue(Session session)
    {
        var ctx = session.Round;
        if (!ctx.QuestionClosed || ctx.Pending is null) return false;

        var advance = ctx.Pending;
        var closesRound = ctx.ClosesRound;
        ResetReview(ctx);
        advance(session);

        if (closesRound && NextRound(session) is { } next)
            InitialiseNamedRound(session, next.ToString());
        return true;
    }

    /// <summary>The game is ending: show the answers of the current question. False without a question.</summary>
    public static bool CloseForGameEnd(Session session)
    {
        var ctx = session.Round;
        if (ctx.Question is null) return false;
        ctx.QuestionClosed = true;
        ctx.ClosesRound    = false;
        ctx.Pending        = null;
        return true;
    }

    private static void ResetReview(RoundContext ctx)
    {
        ctx.QuestionClosed = false;
        ctx.ClosesRound    = false;
        ctx.Pending        = null;
    }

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
        ctx.FinalistStartScores.Clear();
        ctx.CandidateOrder.Clear();
        ctx.RoundComplete  = false;
        ResetReview(ctx);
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
            "galerij"   => RoundState.Galerij,
            "collectiefgeheugen" => RoundState.CollectiefGeheugen,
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
        ctx.FinalistStartScores.Clear();
        ctx.CandidateOrder.Clear();
        ctx.RoundComplete  = false;
        ResetReview(ctx);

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
        ctx.Slide          = -1;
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
        if (ctx.RoundComplete || ctx.QuestionClosed) return;

        bool last = ctx.QuestionIndex >= session.PlayerOrder.Count;
        Finish(session, last, s =>
        {
            if (last) s.Round.RoundComplete = true;
            else StartQuestion(s, s.Round.QuestionIndex + 1);
        });
    }

    public static bool IsQuestionRound(RoundState round)
        => round is RoundState.OpenDeur or RoundState.Puzzel or RoundState.Ingelijst
            or RoundState.CollectiefGeheugen or RoundState.Galerij;

    // ── De Galerij: the slideshow (#33) ──────────────────────────────────────

    /// <summary>True while the pictures of a set are still to be shown, one at a time.</summary>
    public static bool InSlideshow(RoundContext ctx)
        => ctx.Round == RoundState.Galerij && ctx.Slide < GalleryPictures && !ctx.RoundComplete;

    /// <summary>The candidate pressed Start: the first picture appears.</summary>
    public static bool StartSlides(Session session)
    {
        var ctx = session.Round;
        if (!InSlideshow(ctx) || ctx.Slide >= 0 || ctx.QuestionClosed) return false;
        ctx.Slide = 0;
        return true;
    }

    /// <summary>
    /// The next picture (after "Goed" or a pass). After the last one the following candidate may
    /// name the answers that are still open.
    /// </summary>
    public static bool NextSlide(Session session)
    {
        var ctx = session.Round;
        if (!InSlideshow(ctx) || ctx.Slide < 0 || ctx.QuestionClosed) return false;
        ctx.Slide++;
        if (ctx.Slide == GalleryPictures) NextTurnQuestionRound(session);
        return true;
    }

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
        ctx.FinalistStartScores = finalists.ToDictionary(id => id, id => session.Players[id].Score);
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
        session.Round.QuestionStarted = true;
        // De Galerij: nobody passes the turn while the pictures are being shown
        if (session.Round.QuestionClosed || InSlideshow(session.Round)) return false;

        return session.Round.Round switch
        {
            RoundState.Round369            => NextTurnRound369(session),
            RoundState.OpenDeur or
            RoundState.Puzzel or
            RoundState.Ingelijst or
            RoundState.Galerij or
            RoundState.CollectiefGeheugen  => NextTurnQuestionRound(session),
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
            Finish(session, ctx.QuestionIndex >= 15, s =>
            {
                var c = s.Round;
                var qIdx = order.IndexOf(c.CandidateId);
                c.QuizmasterAttempt = false;
                c.QuizmasterId = order[qIdx];
                c.CandidateId  = order[(qIdx + 1) % n];
                c.QuestionIndex++;
                c.TurnCycleCount = 0;
                DrawQuestion(s);
            });
            return true;
        }

        ctx.TurnCycleCount++;

        if (ctx.TurnCycleCount < n - 1)
        {
            ctx.CandidateId = order[(order.IndexOf(ctx.CandidateId) + 1) % n];
            return false;
        }

        // All candidates failed: the quizmaster answers a separate question, read by his right neighbour
        Finish(session, false, s =>
        {
            var c = s.Round;
            var qm = order.IndexOf(c.QuizmasterId);
            c.QuizmasterAttempt = true;
            c.CandidateId  = order[qm];
            c.QuizmasterId = order[(qm - 1 + n) % n];
            DrawQuestion(s);
        });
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

        // No review step: the answer was given and stays visible in its tile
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
        Finish(session, false, s =>
        {
            var c = s.Round;
            c.QuestionIndex++;
            c.TurnCycleCount = 0;
            ResetTiles(c, 5);
            DrawQuestion(s);
            c.CandidateId = c.FinalistIds
                .OrderBy(id => s.Players[id].Score)
                .ThenBy(id => c.FinalistIds.IndexOf(id))
                .First();
        });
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

    // ── Skip question (#39) ──────────────────────────────────────────────────

    /// <summary>
    /// A question can be skipped while nobody has played on it: no Start, no answer, no passed turn.
    /// Not for the physical cards, nor for the quizmaster's own attempt in 3-6-9.
    /// </summary>
    public static bool CanSkip(Session session)
    {
        var ctx = session.Round;
        return ctx.Question is not null
               && !ctx.QuestionStarted && !ctx.QuestionClosed && !ctx.RoundComplete
               && !ctx.QuizmasterAttempt
               && !(ctx.Round == RoundState.Galerij && ctx.Slide >= 0);
    }

    /// <summary>
    /// Disables the current question and draws another one; the turn stays as it is.
    /// False when it cannot be skipped or there is no other question.
    /// </summary>
    public static bool SkipQuestion(Session session)
    {
        if (!CanSkip(session)) return false;
        var ctx = session.Round;
        var old = ctx.Question!;
        var source = session.QuestionSource!;

        source.SetDisabled(ctx.Round, old.Key, true);
        DrawQuestion(session);
        if (ctx.Question is not null) return true;

        source.SetDisabled(ctx.Round, old.Key, false);   // it was the only one
        ctx.Question = old;
        return false;
    }

    // ── MarkTile ─────────────────────────────────────────────────────────────

    /// <returns>false if tileIndex is out of range.</returns>
    public static bool MarkTile(Session session, int tileIndex)
    {
        var tiles = session.Round.AnswerTiles;
        if (tileIndex < 0 || tileIndex >= tiles.Length) return false;
        session.Round.QuestionStarted = true;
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
        ctx.DrawNumber++;
        ctx.QuestionStarted = false;
        ctx.Question = session.QuestionMode == QuestionMode.Internal
                       && session.QuestionSource is not null
                       && !(ctx.Round == RoundState.Round369 && ctx.QuestionIndex > 15)
            ? session.QuestionSource.Draw(ctx.Round, session.AskedKeys, session.Topics)
            : null;
        if (ctx.Question is { Key.Length: > 0 } q) session.AskedKeys.Add(q.Key);
        if (ctx.Question?.Pictures is not null) ctx.PictureToken = Guid.NewGuid().ToString("N")[..12];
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
        finalistStartScores = session.Round.FinalistStartScores,
        roundComplete = session.Round.RoundComplete,
        quizmasterAttempt = session.Round.QuizmasterAttempt,
        pointsPerAnswer   = NextAnswerPoints(session.Round),
        questionClosed    = session.Round.QuestionClosed,
        lastOfRound       = session.Round.ClosesRound,
        nextRound         = NextRound(session)?.ToString(),

        // The scoreboard's "Vraag overslaan" (#39); draw tells which question the caller saw
        canSkip         = CanSkip(session),
        draw            = session.Round.DrawNumber,

        // Internal question mode. Never contains unmarked answers (see GET rounds/answers).
        questionMode    = session.QuestionMode.ToString(),
        // De Galerij: the text is the theme, secret until the set is over
        questionText    = session.Round.Round == RoundState.Galerij && !session.Round.QuestionClosed
            ? null : session.Round.Question?.Text,
        slide           = session.Round.Round == RoundState.Galerij ? session.Round.Slide : (int?)null,
        pictures        = PictureAddresses(session),
        concepts        = session.Round.Question?.Concepts ?? (IReadOnlyList<string>)[],
        conceptGroups   = ConceptGroupsPublic(session.Round),
        revealedAnswers = session.Round.RevealedAnswers,
        // All answers, only once the question is over (review step)
        closedAnswers   = session.Round.QuestionClosed && session.Round.Question is { } closed
            ? closed.Answers.Select(FirstAlternative).ToArray()
            : null
    };

    // De Galerij: neutral addresses (the file names are not given away), for the slideshow
    // (loaded ahead) and the review step. Pictures that were missed are not shown again in between.
    private static string[]? PictureAddresses(Session session)
    {
        var ctx = session.Round;
        if (ctx.Question?.Pictures is not { } pictures || !PicturesVisible(ctx)) return null;
        return Enumerable.Range(0, pictures.Count)
            .Select(i => $"/api/sessions/{session.Id}/rounds/gallery/pictures/{ctx.PictureToken}/{i}")
            .ToArray();
    }

    public static bool PicturesVisible(RoundContext ctx) => ctx.QuestionClosed || InSlideshow(ctx);

    // Puzzel: for every concept the index of its keyword once that keyword is marked, else -1.
    private static int[] ConceptGroupsPublic(RoundContext ctx)
    {
        if (ctx.Question is not { } q) return [];
        return q.ConceptGroups
            .Select(g => ctx.QuestionClosed || (g < ctx.AnswerTiles.Length && ctx.AnswerTiles[g]) ? g : -1)
            .ToArray();
    }
}
