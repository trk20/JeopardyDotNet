using Grpc.Core;
using Jeopardy.Shared;
using MagicOnion;
using MagicOnion.Server.Hubs;

namespace Jeopardy.Server.Hosting;

/// <summary>A connection between a browser and the game actor, with the commands from each role's hub added to it.</summary>
public abstract class GameHub<THub>(GameActor actor, ClientRole role) : StreamingHubBase<THub, IGameReceiver>
    where THub : IStreamingHub<THub, IGameReceiver>
{
    private IClientConnection? connection;

    protected override ValueTask OnConnected()
    {
        connection = new HubClientConnection(Client, Context.CallContext.GetHttpContext());
        var headers = Context.CallContext.RequestHeaders;
        actor.Post(new ActorMessage.Connected(
            connection,
            role,
            Token: headers.GetValue(HubConnection.SeatTokenHeader),
            HostPassword: headers.GetValue(HubConnection.HostPasswordHeader) is { } password ? Uri.UnescapeDataString(password) : null));
        return ValueTask.CompletedTask;
    }

    protected override ValueTask OnDisconnected()
    {
        if (connection is not null) actor.Post(new ActorMessage.Disconnected(connection));
        return ValueTask.CompletedTask;
    }

    protected void Post(Func<IClientConnection, ActorMessage> message)
    {
        if (connection is not null) actor.Post(message(connection));
    }

    private sealed class HubClientConnection(IGameReceiver client, HttpContext context) : IClientConnection
    {
        public void Send(ServerMessage message) => client.OnMessage(message);

        public void Abort() => context.Abort();
    }
}

public sealed class BoardHub(GameActor actor) : GameHub<IBoardHub>(actor, ClientRole.Board), IBoardHub;

public sealed class HostHub(GameActor actor) : GameHub<IHostHub>(actor, ClientRole.Host), IHostHub
{
    public void Send(HostCommand command) => Post(connection => new ActorMessage.HostCommandReceived(connection, command));
}

public sealed class PlayerHub(GameActor actor, TimeProvider time) : GameHub<IPlayerHub>(actor, ClientRole.Player), IPlayerHub
{
    public void Send(PlayerCommand command) =>
        Post(connection => new ActorMessage.PlayerCommandReceived(connection, command, time.GetUtcNow()));
}
