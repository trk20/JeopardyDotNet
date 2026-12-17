using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Jeopardy.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Jeopardy.Tests.Integration;

/// <summary>Browser stand-in that talks to the game over a real WebSocket and records everything the server sent it.</summary>
internal sealed class TestClient : IAsyncDisposable
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private readonly WebSocket socket;
    private readonly Channel<ServerMessage> inbox = Channel.CreateUnbounded<ServerMessage>();
    private readonly List<string> received = [];
    private readonly Task receiving;
    private int latestStep;

    private TestClient(WebSocket socket)
    {
        this.socket = socket;
        receiving = ReceiveAsync();
    }

    /// <summary>Every message received so far, as the JSON the server sent.</summary>
    public IReadOnlyList<string> Received
    {
        get
        {
            lock (received) return [.. received];
        }
    }

    public string? Token { get; private set; }

    public static async Task<TestClient> ConnectAsync(WebApplicationFactory<Program> app, string role, string? token = null)
    {
        var uri = new Uri(app.Server.BaseAddress, "ws/" + role + (token is null ? "" : "?token=" + token));
        var socket = await app.Server.CreateWebSocketClient().ConnectAsync(uri, CancellationToken.None);
        return new TestClient(socket);
    }

    public Task SendAsync(HostCommand command) => SendRawAsync(JsonSerializer.Serialize(command, ProtocolJson.Default.HostCommand));

    public Task SendAsync(PlayerCommand command) => SendRawAsync(JsonSerializer.Serialize(command, ProtocolJson.Default.PlayerCommand));

    /// <summary>Waits for the next message of the type that matches, skipping the others.</summary>
    public async Task<T> NextAsync<T>(Func<T, bool>? matches = null) where T : ServerMessage
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        try
        {
            while (true)
            {
                var message = await inbox.Reader.ReadAsync(timeout.Token);
                if (message is T typed && (matches is null || matches(typed))) return typed;
            }
        }
        catch (OperationCanceledException)
        {
            throw new ShouldAssertException($"No matching {typeof(T).Name} within {WaitLimit.TotalSeconds} s.");
        }
    }

    /// <summary>
    /// Sends a host command from the latest step this client has seen, and waits for the snapshot in which the game has
    /// moved on from it.
    /// </summary>
    public async Task<ServerMessage.HostSnapshot> AdvanceAsync(Func<int, HostCommand.StepCommand> command)
    {
        var step = Volatile.Read(ref latestStep);
        await SendAsync(command(step));
        return await NextHostAsync(s => s.Game.Step > step);
    }

    public Task<ServerMessage.PlayerSnapshot> NextPlayerAsync(Func<ServerMessage.PlayerSnapshot, bool> matches) => NextAsync(matches);

    public Task<ServerMessage.HostSnapshot> NextHostAsync(Func<ServerMessage.HostSnapshot, bool> matches) => NextAsync(matches);

    public async ValueTask DisposeAsync()
    {
        if (socket.State == WebSocketState.Open)
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
        }

        await receiving;
        socket.Dispose();
    }

    public Task SendRawAsync(string json) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);

    private async Task ReceiveAsync()
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close) return;
                    message.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var json = Encoding.UTF8.GetString(message.ToArray());
                lock (received) received.Add(json);
                var parsed = JsonSerializer.Deserialize(json, ProtocolJson.Default.ServerMessage)!;
                if (parsed is ServerMessage.Welcome welcome) Token = welcome.Token;
                if (parsed is IGameSnapshot snapshot) Volatile.Write(ref latestStep, snapshot.Game.Step);
                inbox.Writer.TryWrite(parsed);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException)
        {
            // The server went away at the end of the test.
        }
        finally
        {
            inbox.Writer.TryComplete();
        }
    }
}
