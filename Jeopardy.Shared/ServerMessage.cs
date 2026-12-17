using System.Text.Json.Serialization;

namespace Jeopardy.Shared;

/// <summary>Message from the server. Snapshots are sent after every change, projected for the receiving view.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(Welcome), "welcome")]
[JsonDerivedType(typeof(Rejected), "rejected")]
[JsonDerivedType(typeof(BoardSnapshot), "boardSnapshot")]
[JsonDerivedType(typeof(HostSnapshot), "hostSnapshot")]
[JsonDerivedType(typeof(PlayerSnapshot), "playerSnapshot")]
[JsonDerivedType(typeof(Heartbeat), "heartbeat")]
public abstract record ServerMessage
{
    /// <summary>Seat token for this client to keep and send when it reconnects.</summary>
    public sealed record Welcome(string Token) : ServerMessage;

    public sealed record Rejected(Rejection Reason) : ServerMessage;

    public sealed record BoardSnapshot(GameView Game) : ServerMessage, IGameSnapshot;

    public sealed record HostSnapshot(GameView Game, HostDetails Host) : ServerMessage, IGameSnapshot;

    /// <summary>Snapshot for a phone. The seat is null until the player has joined.</summary>
    public sealed record PlayerSnapshot(GameView Game, PlayerSeat? You) : ServerMessage, IGameSnapshot;

    /// <summary>Message sent at a fixed interval, so that a client can tell a quiet connection from a dead one.</summary>
    public sealed record Heartbeat : ServerMessage
    {
        public const int IntervalMs = 10_000;
    }
}

public interface IGameSnapshot
{
    GameView Game { get; }
}

[JsonSourceGenerationOptions(System.Text.Json.JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(ServerMessage))]
[JsonSerializable(typeof(HostCommand))]
[JsonSerializable(typeof(PlayerCommand))]
public sealed partial class ProtocolJson : JsonSerializerContext;
