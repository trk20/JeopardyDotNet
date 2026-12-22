using System.Buffers;
using System.Net.WebSockets;
using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

public static class GameSocketEndpoint
{
    private const int MaxMessageBytes = 16 * 1024;

    /// <summary>Map <c>/ws/{board|host|player}</c>, the WebSocket that each kind of view connects to.</summary>
    public static void MapGameSocket(this IEndpointRouteBuilder endpoints) =>
        endpoints.Map("/ws/{role}", async (HttpContext context, string role, GameActor actor, TimeProvider time) =>
        {
            if (!context.WebSockets.IsWebSocketRequest || RoleNamed(role) is not { } clientRole)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var connection = new WebSocketConnection(socket);
            var sending = connection.SendQueuedAsync(context.RequestAborted);
            using var receiving = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            var heartbeats = SendHeartbeatsAsync(connection, time, receiving.Token);
            actor.Post(new ActorMessage.Connected(connection, clientRole, context.Request.Query["token"].FirstOrDefault()));
            try
            {
                await ReceiveCommandsAsync(socket, connection, clientRole, actor, time, context.RequestAborted);
            }
            finally
            {
                actor.Post(new ActorMessage.Disconnected(connection));
                await receiving.CancelAsync();
                await heartbeats;
                connection.Close();
                await sending;
            }
        });

    private static async Task SendHeartbeatsAsync(IClientConnection connection, TimeProvider time, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(ServerMessage.Heartbeat.IntervalMs), time);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken)) connection.Send(new ServerMessage.Heartbeat());
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task ReceiveCommandsAsync(
        WebSocket socket,
        IClientConnection connection,
        ClientRole role,
        GameActor actor,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var buffer = new ArrayBufferWriter<byte>();
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer.GetMemory(4096), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close) return;
                buffer.Advance(result.Count);
                if (buffer.WrittenCount > MaxMessageBytes) return;
                if (!result.EndOfMessage) continue;

                var receivedAt = time.GetUtcNow();
                if (ToActorMessage(buffer.WrittenMemory, connection, role, receivedAt) is { } message) actor.Post(message);
                buffer.ResetWrittenCount();
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The client went away without a close handshake.
        }
    }

    /// <summary>Parses a command for the connection's role. Returns null for a message that isn't one.</summary>
    private static ActorMessage? ToActorMessage(ReadOnlyMemory<byte> json, IClientConnection connection, ClientRole role, DateTimeOffset receivedAt) =>
        role switch
        {
            ClientRole.Host when ProtocolJson.ReadHostCommand(json) is { } command =>
                new ActorMessage.HostCommandReceived(connection, command),
            ClientRole.Player when ProtocolJson.ReadPlayerCommand(json) is { } command =>
                new ActorMessage.PlayerCommandReceived(connection, command, receivedAt),
            _ => null,
        };

    private static ClientRole? RoleNamed(string role) => role switch
    {
        "board" => ClientRole.Board,
        "host" => ClientRole.Host,
        "player" => ClientRole.Player,
        _ => null,
    };
}
