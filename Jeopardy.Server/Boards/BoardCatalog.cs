using System.Collections.Immutable;
using System.Reflection;
using Jeopardy.Server.Game;

namespace Jeopardy.Server.Boards;

public static class BoardCatalog
{
    /// <summary>Finds every board in the assembly, sorted by title. The first one is chosen until the host picks another.</summary>
    public static ImmutableArray<BoardDefinition> FindBoards(Assembly assembly)
    {
        ImmutableArray<BoardDefinition> boards =
        [
            .. assembly.GetTypes()
                .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(IBoard)))
                .Select(type => ((IBoard)Activator.CreateInstance(type)!).Definition)
                .OrderBy(board => board.Title, StringComparer.Ordinal),
        ];
        // The host picks a board by its ID, so a copied file that kept its ID could never be chosen.
        if (boards.CountBy(board => board.Id).FirstOrDefault(id => id.Value > 1) is { Key: { } duplicate })
            throw new InvalidOperationException($"More than one board has the ID \"{duplicate}\".");
        return boards;
    }
}
