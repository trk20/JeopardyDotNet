namespace Jeopardy.Server.Game;

/// <summary>The board offered by the server to the host. Every implementation requires a parameterless constructor.</summary>
public interface IBoard
{
    BoardDefinition Definition { get; }
}
