using System;
using MessagePack;

namespace Jeopardy.Shared;

[MessagePackObject(keyAsPropertyName: true)]
public readonly record struct PlayerId(Guid Value);

[MessagePackObject(keyAsPropertyName: true)]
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
[MessagePackObject(keyAsPropertyName: true)]
public sealed record ClueRef(int Category, int Row);
