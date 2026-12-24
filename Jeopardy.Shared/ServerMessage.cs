using MessagePack;

namespace Jeopardy.Shared;

/// <summary>A message from the server. Snapshots are sent after every change, projected for the receiving view.</summary>
[MessagePackObject(keyAsPropertyName: true)]
[UnionTag(typeof(Welcome), 0)]
[UnionTag(typeof(Rejected), 1)]
[UnionTag(typeof(BoardSnapshot), 2)]
[UnionTag(typeof(HostSnapshot), 3)]
[UnionTag(typeof(PlayerSnapshot), 4)]
public abstract record ServerMessage
{
    /// <summary>The seat token for this client to keep and send when it reconnects.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Welcome(string Token) : ServerMessage;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Rejected(Rejection Reason) : ServerMessage;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record BoardSnapshot(GameView Game) : ServerMessage, IGameSnapshot;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record HostSnapshot(GameView Game, HostDetails Host) : ServerMessage, IGameSnapshot;

    /// <summary>A snapshot for a player's client. The seat is null until the player has joined.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record PlayerSnapshot(GameView Game, PlayerSeat? You) : ServerMessage, IGameSnapshot;

}

public interface IGameSnapshot
{
    GameView Game { get; }
}
