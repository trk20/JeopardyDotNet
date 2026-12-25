using MagicOnion;

namespace Jeopardy.Shared;

/// <summary>The hub for the board, which only listens for messages.</summary>
public interface IBoardHub : IStreamingHub<IBoardHub, IGameReceiver>;

public interface IHostHub : IStreamingHub<IHostHub, IGameReceiver>
{
    void Send(HostCommand command);
}

public interface IPlayerHub : IStreamingHub<IPlayerHub, IGameReceiver>
{
    void Send(PlayerCommand command);
}

public interface IGameReceiver
{
    void OnMessage(ServerMessage message);
}

public static class HubConnection
{
    /// <summary>The header of the connection request that carries the client's seat token.</summary>
    public const string SeatTokenHeader = "seat-token";

    /// <summary>The ASCII header of the connection request with the host password.</summary>
    public const string HostPasswordHeader = "host-password";

    /// <summary>The time between the server's heartbeats, which let a client differentiate a quiet connection from a dead one.</summary>
    public const int HeartbeatIntervalMs = 10_000;
}
