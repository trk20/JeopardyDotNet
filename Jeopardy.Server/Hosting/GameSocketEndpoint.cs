using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

public static class GameSocketEndpoint
{
    private const int MaxMessageBytes = 16 * 1024;

    // Stricter than the client needs: a missing or null field fails to parse instead of reaching the rules as null.
    private static readonly JsonSerializerOptions CommandOptions = new(ProtocolJson.Default.Options)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowOutOfOrderMetadataProperties = true,
    };

    private static readonly JsonTypeInfo<HostCommand> HostCommands =
        (JsonTypeInfo<HostCommand>)CommandOptions.GetTypeInfo(typeof(HostCommand));

    private static readonly JsonTypeInfo<PlayerCommand> PlayerCommands =
        (JsonTypeInfo<PlayerCommand>)CommandOptions.GetTypeInfo(typeof(PlayerCommand));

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
                if (ToActorMessage(buffer.WrittenSpan, connection, role, receivedAt) is { } message) actor.Post(message);
                buffer.ResetWrittenCount();
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The client went away without a close handshake.
        }
    }

    /// <summary>Parses a command for the connection's role. Returns null for a message that isn't one.</summary>
    private static ActorMessage? ToActorMessage(ReadOnlySpan<byte> json, IClientConnection connection, ClientRole role, DateTimeOffset receivedAt)
    {
        try
        {
            return role switch
            {
                ClientRole.Host when JsonSerializer.Deserialize(json, HostCommands) is { } command =>
                    new ActorMessage.HostCommandReceived(connection, command),
                ClientRole.Player when JsonSerializer.Deserialize(json, PlayerCommands) is { } command =>
                    new ActorMessage.PlayerCommandReceived(connection, command, receivedAt),
                _ => null,
            };
        }
        // A missing or misplaced "type" throws NotSupportedException instead of JsonException.
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static ClientRole? RoleNamed(string role) => role switch
    {
        "board" => ClientRole.Board,
        "host" => ClientRole.Host,
        "player" => ClientRole.Player,
        _ => null,
    };
}
