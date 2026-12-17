using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

/// <summary>Client connection over a WebSocket, with an outgoing queue that a single loop writes to the socket.</summary>
public sealed class WebSocketConnection(WebSocket socket) : IClientConnection
{
    private readonly Channel<ServerMessage> outbox = Channel.CreateUnbounded<ServerMessage>(new() { SingleReader = true });

    public void Send(ServerMessage message) => outbox.Writer.TryWrite(message);

    public void Close() => outbox.Writer.TryComplete();

    /// <summary>Write queued messages to the socket until the connection is closed, then close the socket's output.</summary>
    public async Task SendQueuedAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var message in outbox.Reader.ReadAllAsync(cancellationToken))
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(message, ProtocolJson.Default.ServerMessage);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }

            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
            // The client went away; the receive loop sees the same and reports the disconnect.
        }
    }
}
