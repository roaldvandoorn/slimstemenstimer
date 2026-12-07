namespace SlimsteMensTimerServer.Models;

public class RoundContext
{
    public RoundState Round { get; set; } = RoundState.None;
    public string CandidateId { get; set; } = string.Empty;
    public string QuizmasterId { get; set; } = string.Empty;
    public int QuestionIndex { get; set; }           // 1-based; 0 = round not yet active
    public bool[] AnswerTiles { get; set; } = [];    // round-specific size (15 / 4 / 3 / 10)
    public List<string> FinalistIds { get; set; } = new();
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

    /// <summary>Internal question mode: the current question (answers are server-internal until marked).</summary>
    public Question? Question { get; set; }

    /// <summary>Internal question mode: answer text per tile, filled in when the quizmaster marks the tile.</summary>
    public string?[] RevealedAnswers { get; set; } = [];
}
