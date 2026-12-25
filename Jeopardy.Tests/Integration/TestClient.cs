using System.Threading.Channels;
using Grpc.Core;
using Grpc.Net.Client;
using GrpcWebSocketBridge.Client;
using Jeopardy.Shared;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Serialization.MessagePack;
using MessagePack;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;

namespace Jeopardy.Tests.Integration;

/// <summary>Browser stand-in that talks to a hub over a real WebSocket and records everything the server sent it.</summary>
internal sealed class TestClient<THub> : IGameReceiver, IAsyncDisposable where THub : IStreamingHub<THub, IGameReceiver>
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    // Without the null checks, so that tests can send commands that only a broken or hostile client would.
    private static readonly MessagePackSerializerOptions Unchecked =
        new(new MessagePackFormatterResolver(MessagePackFormatterFactory.Default) { ValidateNullableAnnotations = false });

    private readonly Channel<ServerMessage> inbox = Channel.CreateUnbounded<ServerMessage>();
    private readonly List<ServerMessage> received = [];
    private readonly GrpcChannel channel;
    private int latestStep;

    private TestClient(GrpcChannel channel) => this.channel = channel;

    public THub Hub { get; private set; } = default!;

    /// <summary>Every message received so far.</summary>
    public IReadOnlyList<ServerMessage> Received
    {
        get
        {
            lock (received) return [.. received];
        }
    }

    public string? Token { get; private set; }

    /// <summary>Step of the latest snapshot this client has seen.</summary>
    public int LatestStep => Volatile.Read(ref latestStep);

    public static async Task<TestClient<THub>> ConnectAsync(WebApplicationFactory<Program> app, string? token = null, string? hostPassword = null)
    {
        app.StartServer();
        var channel = GrpcChannel.ForAddress(
            app.ClientOptions.BaseAddress, new GrpcChannelOptions { HttpHandler = new GrpcWebSocketBridgeHandler(forceWebSocketMode: true) });
        var client = new TestClient<THub>(channel);
        var headers = new Metadata();
        if (token is not null) headers.Add(HubConnection.SeatTokenHeader, token);
        if (hostPassword is not null) headers.Add(HubConnection.HostPasswordHeader, Uri.EscapeDataString(hostPassword));
        client.Hub = await StreamingHubClient.ConnectAsync<THub, IGameReceiver>(
            channel, client, option: new CallOptions(headers),
            serializerProvider: MessagePackMagicOnionSerializerProvider.Default.WithOptions(Unchecked));
        return client;
    }

    public void OnMessage(ServerMessage message)
    {
        lock (received) received.Add(message);
        if (message is ServerMessage.Welcome welcome) Token = welcome.Token;
        if (message is IGameSnapshot snapshot) Volatile.Write(ref latestStep, snapshot.Game.Step);
        inbox.Writer.TryWrite(message);
    }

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

    public async ValueTask DisposeAsync()
    {
        await Hub.DisposeAsync();
        channel.Dispose();
    }
}

internal static class TestClientExtensions
{
    /// <summary>
    /// Sends a host command from the latest step this client has seen, and waits for the snapshot in which the game has
    /// moved on from it.
    /// </summary>
    public static async Task<ServerMessage.HostSnapshot> AdvanceAsync(
        this TestClient<IHostHub> host, Func<int, HostCommand.StepCommand> command)
    {
        var step = host.LatestStep;
        host.Hub.Send(command(step));
        return await host.NextHostAsync(s => s.Game.Step > step);
    }

    public static Task<ServerMessage.HostSnapshot> NextHostAsync(
        this TestClient<IHostHub> host, Func<ServerMessage.HostSnapshot, bool> matches) => host.NextAsync(matches);

    public static Task<ServerMessage.PlayerSnapshot> NextPlayerAsync(
        this TestClient<IPlayerHub> player, Func<ServerMessage.PlayerSnapshot, bool> matches) => player.NextAsync(matches);
}
