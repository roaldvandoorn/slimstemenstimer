namespace SlimsteMensTimerServer.Models;

/// <summary>
/// One question as drawn from the internal question bank.
/// Answers: 3-6-9 = 1 (the correct answer), Open Deur 4, Puzzel 3 (the keywords), Ingelijst 10, Finale 5.
/// Alternatives inside one answer are separated by " / ".
/// Puzzel only: Concepts = the 12 shuffled concepts, ConceptGroups[i] = index of the keyword
/// (in Answers) that concept i belongs to. Server-internal; never sent to clients unrevealed.
/// </summary>
public record Question(
    string Text,
    IReadOnlyList<string> Answers,
    IReadOnlyList<string> Concepts,
    IReadOnlyList<int> ConceptGroups,
    string Key = "",    // stable content hash; identifies the question in used.json and per game
    // De Galerij only: Text = the theme, Pictures[i] = the file that shows Answers[i]. Server-internal.
    IReadOnlyList<string>? Pictures = null,
    // De Galerij only: what the candidate is asked to name; only the quizmaster sees it.
    string? Instruction = null);

/// <summary>Whether a game uses the physical question cards or the internal question bank.</summary>
public enum QuestionMode
{
    PhysicalCards,
    Internal
}
