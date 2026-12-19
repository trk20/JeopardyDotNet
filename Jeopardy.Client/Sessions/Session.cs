using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI.Reactive;

namespace Jeopardy.Client.Sessions;

/// <summary>
/// Origin address, served WebSocket, and the join address provided by the server
/// </summary>
public sealed record ServerAddress(string Origin, string JoinAddress)
{
    public string SocketUrl(string path) =>
        (Origin.StartsWith("https:", StringComparison.Ordinal) ? "wss:" + Origin.Substring(6) : "ws:" + Origin.Substring(5)) + path;
}

/// <summary>Rejected command, numbered so that the same rejection twice still counts as a new notice.</summary>
public sealed record Notice(Rejection Reason, int Number);

/// <summary>
/// Connection of a view to the game: the latest snapshot for its role, each team's latest score change, the last
/// rejection and the link's status.
/// A seat token from the server is kept in localStorage, so a reload or reconnect gets the same seat.
/// </summary>
public abstract class Session<TSnapshot> : IDisposable where TSnapshot : ServerMessage, IGameSnapshot
{
    private readonly string? tokenKey;
    private readonly GameLink link;
    private readonly Signal<TSnapshot?> snapshot = new(null);
    private readonly Signal<Notice?> notice = new(null);
    private readonly Signal<IReadOnlyDictionary<TeamId, ScoreChange>> scoreChanges = new(new Dictionary<TeamId, ScoreChange>());
    private int scoreChangeCount;
    private int? firstStep;

    /// <param name="tokenKey">Key of the seat token in localStorage, or null for a view without a seat.</param>
    protected Session(ServerAddress server, string role, string? tokenKey)
    {
        this.tokenKey = tokenKey;
        var baseUrl = server.SocketUrl("/ws/" + role);
        link = new GameLink(
            () => tokenKey is not null && BrowserJs.LoadItem(tokenKey) is { } token ? baseUrl + "?token=" + Uri.EscapeDataString(token) : baseUrl,
            Receive);
    }

    public IReadOnlySignal<TSnapshot?> Snapshot => snapshot;

    public IReadOnlySignal<Notice?> Notice => notice;

    public IReadOnlySignal<IReadOnlyDictionary<TeamId, ScoreChange>> ScoreChanges => scoreChanges;

    public IReadOnlySignal<LinkStatus> Status => link.Status;

    /// <summary>Step of the game in the first snapshot since the page loaded, or null before it arrives.</summary>
    public int? FirstStep => firstStep;

    /// <summary>Time, in Unix milliseconds, when a snapshot first showed the game at its current step.</summary>
    public long StepChangedAt { get; private set; }

    public void Dispose() => link.Dispose();

    protected void Send<TCommand>(TCommand command, JsonTypeInfo<TCommand> typeInfo) =>
        link.Send(JsonSerializer.Serialize(command, typeInfo));

    private void RecordScoreChanges(GameView? before, GameView after)
    {
        var moved = Views.ScoreChanges.Between(before, after);
        if (moved.Count == 0) return;
        var latest = new Dictionary<TeamId, ScoreChange>(scoreChanges.Peek());
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (var (team, delta) in moved) latest[team] = new ScoreChange(delta, ++scoreChangeCount, now);
        scoreChanges.Value = latest;
    }

    private void Receive(string json)
    {
        switch (JsonSerializer.Deserialize(json, ProtocolJson.Default.ServerMessage))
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
            case ServerMessage.Rejected { Reason: Rejection.HostTaken } r:
                link.Stop();
                notice.Value = new Notice(r.Reason, (notice.Peek()?.Number ?? 0) + 1);
                break;
            // The command was sent from a step that the game had already left, as when two players pick at once, and
            // the snapshot that follows shows what happened instead.
            case ServerMessage.Rejected { Reason: Rejection.WrongPhase }:
                break;
            case ServerMessage.Rejected r:
                notice.Value = new Notice(r.Reason, (notice.Peek()?.Number ?? 0) + 1);
                break;
        }
    }
}

public sealed class BoardSession(ServerAddress server) : Session<ServerMessage.BoardSnapshot>(server, "board", tokenKey: null);

public sealed class HostSession(ServerAddress server) : Session<ServerMessage.HostSnapshot>(server, "host", "jeopardy.host-token")
{
    public void Send(HostCommand command) => Send(command, ProtocolJson.Default.HostCommand);
}

public sealed class PlayerSession(ServerAddress server) : Session<ServerMessage.PlayerSnapshot>(server, "player", "jeopardy.player-token")
{
    public void Send(PlayerCommand command) => Send(command, ProtocolJson.Default.PlayerCommand);
}
