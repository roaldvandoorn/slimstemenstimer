namespace SlimsteMensTimerServer.Models;

public enum RoundState
{
    None,       // Game not started
    Round369,
    OpenDeur,
    Puzzel,
    Ingelijst,
    CollectiefGeheugen,   // read-aloud story, 5 key terms (#32); internal questions only
    Finale,
    Ended
}
