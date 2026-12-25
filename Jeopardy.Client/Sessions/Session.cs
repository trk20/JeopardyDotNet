using System;
using System.Collections.Generic;
using Grpc.Core;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using MagicOnion;
using NetWasm.UI.Reactive;

namespace Jeopardy.Client.Sessions;

public sealed record ServerAddress(string Origin, string JoinAddress);

/// <summary>A rejected command with a number marker to give a new notice for each occurrence of the same rejection.</summary>
public sealed record Notice(Rejection Reason, int Number);

/// <summary>
/// The connection for a client's view of the game.
/// Includes the latest snapshot for its role, the teams' latest score change, the latest rejection, and the link status.
/// The seat token is kept in localStorage so a client reloading or reconnecting keeps their identity.
/// </summary>
public abstract class Session<THub, TSnapshot> : IDisposable
    where THub : class, IStreamingHub<THub, IGameReceiver>
    where TSnapshot : ServerMessage, IGameSnapshot
{
    private readonly string? tokenKey;
    private readonly GameLink<THub> link;
    private readonly Signal<TSnapshot?> snapshot = new(null);
    private readonly Signal<Notice?> notice = new(null);
    private readonly Signal<IReadOnlyDictionary<TeamId, ScoreChange>> scoreChanges = new(new Dictionary<TeamId, ScoreChange>());
    private int scoreChangeCount;
    private int? firstStep;

    /// <param name="tokenKey">The key of the seat token in localStorage if it exists.</param>
    protected Session(ServerAddress server, string? tokenKey, string? hostPassword = null)
    {
        this.tokenKey = tokenKey;
        link = new GameLink<THub>(server.Origin, () => ConnectionHeaders(tokenKey, hostPassword), Receive);
    }

    private static Metadata ConnectionHeaders(string? tokenKey, string? hostPassword)
    {
        var headers = new Metadata();
        if (tokenKey is not null && BrowserJs.LoadItem(tokenKey) is { } token) headers.Add(HubConnection.SeatTokenHeader, token);
        if (hostPassword is not null) headers.Add(HubConnection.HostPasswordHeader, Uri.EscapeDataString(hostPassword));
        return headers;
    }

    public IReadOnlySignal<TSnapshot?> Snapshot => snapshot;

    public IReadOnlySignal<Notice?> Notice => notice;

    public IReadOnlySignal<IReadOnlyDictionary<TeamId, ScoreChange>> ScoreChanges => scoreChanges;

    public IReadOnlySignal<LinkStatus> Status => link.Status;

    /// <summary>Step of the game in the first snapshot since the page loaded after it arrives.</summary>
    public int? FirstStep => firstStep;

    /// <summary>The time in Unix milliseconds when a snapshot first showed the game at the current step.</summary>
    public long StepChangedAt { get; private set; }

    public void Dispose() => link.Dispose();

    protected void Send(Action<THub> command) => link.Send(command);

    private void RecordScoreChanges(GameView? before, GameView after)
    {
        var moved = Views.ScoreChanges.Between(before, after);
        if (moved.Count == 0) return;
        var latest = new Dictionary<TeamId, ScoreChange>(scoreChanges.Peek());
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var (team, delta) in moved) latest[team] = new ScoreChange(delta, ++scoreChangeCount, now);
        scoreChanges.Value = latest;
    }

    private void Receive(ServerMessage message)
    {
        switch (message)
        {
            case TSnapshot s:
                var before = snapshot.Peek()?.Game;
                RecordScoreChanges(before, s.Game);
                firstStep ??= s.Game.Step;
                if (before?.Step != s.Game.Step) StepChangedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                snapshot.Value = s;
                break;
            case ServerMessage.Welcome w when tokenKey is not null:
                BrowserJs.SaveItem(tokenKey, w.Token);
                break;
            case ServerMessage.Rejected { Reason: Rejection.HostTaken or Rejection.WrongHostPassword } r:
                link.Stop();
                notice.Value = new Notice(r.Reason, (notice.Peek()?.Number ?? 0) + 1);
                break;
            // The command was sent from a step that the game had already left, e.g., when two players pick at once.
            // The snapshot that follows shows what actually happened instead.
            case ServerMessage.Rejected { Reason: Rejection.WrongPhase }:
                break;
            case ServerMessage.Rejected r:
                notice.Value = new Notice(r.Reason, (notice.Peek()?.Number ?? 0) + 1);
                break;
        }
    }
}

public sealed class BoardSession(ServerAddress server) : Session<IBoardHub, ServerMessage.BoardSnapshot>(server, tokenKey: null);

public sealed class HostSession(ServerAddress server, string? password)
    : Session<IHostHub, ServerMessage.HostSnapshot>(server, "jeopardy.host-token", password)
{
    public void Send(HostCommand command) => Send(hub => hub.Send(command));
}

public sealed class PlayerSession(ServerAddress server) : Session<IPlayerHub, ServerMessage.PlayerSnapshot>(server, "jeopardy.player-token")
{
    public void Send(PlayerCommand command) => Send(hub => hub.Send(command));
}
