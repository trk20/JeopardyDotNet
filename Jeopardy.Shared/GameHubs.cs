using MagicOnion;

namespace Jeopardy.Shared;

/// <summary>Hub for the TV, which only receives.</summary>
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
    /// <summary>Header of the connection request that carries the client's seat token.</summary>
    public const string SeatTokenHeader = "seat-token";

    /// <summary>Time between the server's heartbeats, which let a client tell a quiet connection from a dead one.</summary>
    public const int HeartbeatIntervalMs = 10_000;
}
