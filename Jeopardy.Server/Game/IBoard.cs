namespace Jeopardy.Server.Game;

/// <summary>Board that the server offers to the host. Every implementation needs a parameterless constructor.</summary>
public interface IBoard
{
    BoardDefinition Definition { get; }
}
