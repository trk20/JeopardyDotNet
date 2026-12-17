using System;
using System.Runtime.InteropServices.JavaScript;
using Jeopardy.Shared;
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

/// <summary>
/// WebSocket to the server that reconnects after it drops, until it's stopped or disposed.
/// A socket that goes quiet for longer than the server's heartbeat allows also counts as dropped,
/// because a network that fails silently leaves the socket open, or its handshake waiting, with no close event.
/// </summary>
public sealed class GameLink : IDisposable
{
    private static readonly int[] RetryDelaysMs = [500, 1000, 2000, 4000];
    private const int SilenceLimitMs = ServerMessage.Heartbeat.IntervalMs * 5 / 2;

    // The server sends a snapshot as soon as it accepts a socket, so the first message comes quickly or not at all.
    private const int FirstMessageLimitMs = 8_000;

    private readonly Func<string> url;
    private readonly Action<string> onMessage;
    private readonly Signal<LinkStatus> status = new(LinkStatus.Connecting);
    private JSObject? socket;
    private JSSubscription[] subscriptions = [];
    private IDisposable? retry;
    private IDisposable? silenceLimit;
    private int failures;

    /// <param name="url">Address to connect to, read again before each attempt so that it can carry a newer token.</param>
    /// <param name="onMessage">Handler for each text message, run in a batch.</param>
    public GameLink(Func<string> url, Action<string> onMessage)
    {
        this.url = url;
        this.onMessage = onMessage;
        Connect();
    }

    public IReadOnlySignal<LinkStatus> Status => status;

    public void Send(string text)
    {
        if (socket is not null && status.Peek() == LinkStatus.Open) BrowserJs.Send(socket, text);
    }

    /// <summary>Close the socket and stop reconnecting.</summary>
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
        var opened = BrowserJs.OpenSocket(url());
        socket = opened;
        subscriptions =
        [
            BrowserJs.OnOpen(opened, () => Scheduler.Batch(Opened)),
            BrowserJs.OnMessage(opened, text => Scheduler.Batch(() => Received(text))),
            BrowserJs.OnClose(opened, () => Scheduler.Batch(Closed)),
        ];
        RestartSilenceLimit(FirstMessageLimitMs);
    }

    private void Received(string text)
    {
        RestartSilenceLimit(SilenceLimitMs);
        onMessage(text);
    }

    private void RestartSilenceLimit(int limitMs)
    {
        silenceLimit?.Dispose();
        silenceLimit = Html.After(limitMs, WentSilent);
    }

    private void WentSilent()
    {
        Release();
        Closed();
    }

    private void Opened()
    {
        failures = 0;
        status.Value = LinkStatus.Open;
    }

    private void Closed()
    {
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
        foreach (var subscription in subscriptions) subscription.Dispose();
        subscriptions = [];
        if (socket is null) return;
        BrowserJs.Close(socket);
        socket.Dispose();
        socket = null;
    }
}
