namespace SlimsteMensTimerServer.Models;

public record RegisterPlayerRequest(string PlayerName);

public record UpdateScoreRequest(int Score);

public record AdjustScoreRequest(int Delta);

public record SetPlayerOrderRequest(List<string> Order);

public record SetQuestionModeRequest(string Mode);

public record SetRoundSelectionRequest(List<string>? Rounds);
