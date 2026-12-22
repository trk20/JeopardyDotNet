using Jeopardy.Shared;

namespace Jeopardy.Server.Game;

public sealed record BoardDefinition(string Id, string Title, IReadOnlyList<Category> Categories, FinalClue Final)
{
    public int HighestValue { get; } = Categories.SelectMany(c => c.Clues).Max(c => c.Value);

    public int ClueCount { get; } = Categories.Sum(c => c.Clues.Count);

    public IReadOnlyList<ClueRef> ClueRefs { get; } =
        [.. Categories.SelectMany((category, column) => category.Clues.Select((_, row) => new ClueRef(column, row)))];

    public Clue this[ClueRef clue] => Categories[clue.Category].Clues[clue.Row];

    public bool Contains(ClueRef clue) =>
        clue.Category >= 0 && clue.Category < Categories.Count
        && clue.Row >= 0 && clue.Row < Categories[clue.Category].Clues.Count;
}

public sealed record Category(string Name, IReadOnlyList<Clue> Clues);

public sealed record Clue(int Value, string Prompt, string Answer);

public sealed record FinalClue(string Category, string Prompt, string Answer);
