using System;
using System.Threading.Tasks;
using Grpc.Core;
using Jeopardy.Shared;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Serialization.MessagePack;
using MessagePack;
using NetWasm.UI;
using NetWasm.UI.Reactive;

namespace Jeopardy.Client.Interop;

public enum LinkStatus
{
    Connecting,
    Open,
    Reconnecting,
    Stopped,
}

[MagicOnionClientGeneration(typeof(IGameReceiver))]
internal partial class GeneratedHubClients;

/// <summary>
/// Connection to a hub that reconnects after it drops/loses connection
/// Also counts connections that go quiet for longer than the server's heartbeat as dropped
/// </summary>
public sealed class GameLink<THub> : IDisposable where THub : class, IStreamingHub<THub, IGameReceiver>
{
    private static readonly int[] RetryDelaysMs = [500, 1000, 2000, 4000];
    private const int SilenceLimitMs = HubConnection.HeartbeatIntervalMs * 5 / 2;

    // The server sends a snapshot as soon as it accepts a connection, so the first message comes quickly or not at all.
    private const int FirstMessageLimitMs = 8_000;

    private readonly string origin;
    private readonly Func<string?> seatToken;
    private readonly Action<ServerMessage> onMessage;
    private readonly Signal<LinkStatus> status = new(LinkStatus.Connecting);
    private Attempt? current;
    private IDisposable? retry;
    private IDisposable? silenceLimit;
    private int failures;

    /// <param name="seatToken">Token to connect with, checked before each attempt so that it can be a newer one.</param>
    /// <param name="onMessage">Batched handler for each message.</param>
    public GameLink(string origin, Func<string?> seatToken, Action<ServerMessage> onMessage)
    {
        this.origin = origin;
        this.seatToken = seatToken;
        this.onMessage = onMessage;
        Connect();
    }

    public IReadOnlySignal<LinkStatus> Status => status;

    public void Send(Action<THub> command)
    {
        if (current?.Hub is { } hub && status.Peek() == LinkStatus.Open) command(hub);
    }

    /// <summary>Close the connection and stop reconnecting.</summary>
    public void Stop()
    {
        status.Value = LinkStatus.Stopped;
        retry?.Dispose();
        Release();
    }

    public void Dispose() => Stop();

    private void Connect()
    {
        Release();
        current = new Attempt(this);
        RestartSilenceLimit(FirstMessageLimitMs);
        _ = current.RunAsync(seatToken());
    }

    private void RestartSilenceLimit(int limitMs)
    {
        silenceLimit?.Dispose();
        silenceLimit = Html.After(limitMs, Closed);
    }

    private void Opened()
    {
        failures = 0;
        status.Value = LinkStatus.Open;
    }

    private void Closed()
    {
        Release();
        if (status.Peek() == LinkStatus.Stopped) return;
        status.Value = LinkStatus.Reconnecting;
        var delay = RetryDelaysMs[Math.Min(failures, RetryDelaysMs.Length - 1)];
        failures++;
        retry = Html.After(delay, Connect);
    }

    private void Release()
    {
        silenceLimit?.Dispose();
        silenceLimit = null;
        var released = current;
        current = null;
        released?.Dispose();
    }

    /// <summary>Single connection, ignores anything that arrives after it gets released. </summary>
    private sealed class Attempt(GameLink<THub> link) : IGameReceiver, IMagicOnionClientLogger, IDisposable
    {
        private readonly BrowserCallInvoker calls = new(link.origin);

        public THub? Hub { get; private set; }

        public async Task RunAsync(string? token)
        {
            var headers = new Metadata();
            if (token is not null) headers.Add(HubConnection.SeatTokenHeader, token);
            var options = new StreamingHubClientOptions(
                    host: null,
                    new CallOptions(headers),
                    MessagePackMagicOnionSerializerProvider.Default.WithOptions(MessagePackSerializerOptions.DefaultAot),
                    logger: this)
                .WithServerHeartbeatReceived(_ => WhileCurrent(() => link.RestartSilenceLimit(SilenceLimitMs)));
            try
            {
                Hub = await StreamingHubClient.ConnectAsync<THub, IGameReceiver>(
                    calls, this, options, GeneratedHubClients.StreamingHubClientFactoryProvider);
                WhileCurrent(link.Opened);
                await Hub.WaitForDisconnect();
            }
            catch (RpcException)
            {
                // The server can't be reached, which the link handles like a dropped connection.
            }

            WhileCurrent(link.Closed);
        }

        public void OnMessage(ServerMessage message) => WhileCurrent(() =>
        {
            link.RestartSilenceLimit(SilenceLimitMs);
            link.onMessage(message);
        });

        public void Error(Exception exception, string message) => Console.Error.WriteLine($"{message} {exception}");

        public void Information(string message)
        {
        }

        public void Debug(string message)
        {
        }

        public void Trace(string message)
        {
        }

        public void Dispose() => calls.Dispose();

        private void WhileCurrent(Action action)
        {
            if (link.current == this) Scheduler.Batch(action);
        }
    }
}
