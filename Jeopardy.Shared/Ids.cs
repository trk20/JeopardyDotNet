using System;
using MessagePack;

namespace Jeopardy.Shared;

[MessagePackObject(keyAsPropertyName: true)]
public readonly record struct PlayerId(Guid Value);

[MessagePackObject(keyAsPropertyName: true)]
public readonly record struct TeamId(Guid Value);

/// <summary>The colour chosen for the team. Each team has a different colour.</summary>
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

/// <summary>The position of a clue on the board: category column and the row of the specific clue.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record ClueRef(int Category, int Row);
