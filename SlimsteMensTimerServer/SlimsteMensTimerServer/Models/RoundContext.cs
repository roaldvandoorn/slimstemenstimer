namespace SlimsteMensTimerServer.Models;

public class RoundContext
{
    public RoundState Round { get; set; } = RoundState.None;
    public string CandidateId { get; set; } = string.Empty;
    public string QuizmasterId { get; set; } = string.Empty;
    public int QuestionIndex { get; set; }           // 1-based; 0 = round not yet active
    public bool[] AnswerTiles { get; set; } = [];    // round-specific size (15 / 4 / 3 / 10)
    public List<string> FinalistIds { get; set; } = new();
    /// <summary>The finalists' scores when the Finale started, for the final ranking (#35).</summary>
    public Dictionary<string, int> FinalistStartScores { get; set; } = new();
    public int TurnCycleCount { get; set; }          // server-internal: tracks turn/cycle progress per round

    /// <summary>
    /// OpenDeur / Puzzel / Ingelijst: player IDs sorted by score ascending, frozen at round start.
    /// Entry k-1 is the first candidate of question k. Server-internal.
    /// </summary>
    public List<string> CandidateOrder { get; set; } = new();

    /// <summary>OpenDeur / Puzzel / Ingelijst: true once the last question has been finished.</summary>
    public bool RoundComplete { get; set; }

    /// <summary>
    /// Round369 only: true while the quizmaster of the question takes his own (last) attempt on a
    /// separate question. Then CandidateId = that quizmaster and QuizmasterId = his right neighbour.
    /// </summary>
    public bool QuizmasterAttempt { get; set; }

    /// <summary>
    /// De Galerij: the picture of the slideshow on screen. -1 = the candidate has not pressed Start,
    /// 8 = the slideshow is over and the following candidates name what is still open.
    /// </summary>
    public int Slide { get; set; }

    /// <summary>
    /// True once somebody has played on the current question (Start, a marked answer or a passed
    /// turn); from then on the scoreboard can no longer skip it (#39). Server-internal.
    /// </summary>
    public bool QuestionStarted { get; set; }

    /// <summary>Counts the drawn questions, so that a late skip cannot hit the next one (#39).</summary>
    public int DrawNumber { get; set; }

    /// <summary>De Galerij: part of the picture addresses, new for every set.</summary>
    public string PictureToken { get; set; } = string.Empty;

    /// <summary>
    /// Review step: the question is over, the remaining answers are shown, and the next question
    /// waits for "Volgende vraag / Volgende ronde". Only with a question from the question bank.
    /// </summary>
    public bool QuestionClosed { get; set; }

    /// <summary>Review step: continuing ends the round. Server-internal and payload "lastOfRound".</summary>
    public bool ClosesRound { get; set; }

    /// <summary>Review step: what happens on continue. Server-internal.</summary>
    public Action<Session>? Pending { get; set; }

    /// <summary>Internal question mode: the current question (answers are server-internal until marked).</summary>
    public Question? Question { get; set; }

    /// <summary>Internal question mode: answer text per tile, filled in when the quizmaster marks the tile.</summary>
    public string?[] RevealedAnswers { get; set; } = [];
}
