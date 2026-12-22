using System;

namespace Jeopardy.Shared;

public readonly record struct PlayerId(Guid Value);

public readonly record struct TeamId(Guid Value);

/// <summary>Colour that marks a team on every view. Each team has a different colour.</summary>
public enum TeamColour
{
    Red,
    Blue,
    Green,
    Orange,
    Purple,
    Pink,
    Teal,
}

/// <summary>Position of a clue on the board: category column and row of the clue.</summary>
public sealed record ClueRef(int Category, int Row);
