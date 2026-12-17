using System.Collections.Immutable;
using Jeopardy.Server.Game;

namespace Jeopardy.Server.Boards;

public static class BoardCatalog
{
    /// <summary>Boards the host can choose from. The first one is chosen until the host picks another.</summary>
    public static ImmutableArray<BoardDefinition> All { get; } = [SampleBoard.Board, QuickBoard.Board];
}
