using System.Threading.Channels;
using Jeopardy.Server.Game;
using Jeopardy.Shared;

namespace Jeopardy.Server.Hosting;

/// <summary>
/// The actor that owns the game. 
/// Handles messages one at a time from a single channel, applies commands through
/// <see cref="GameRules"/> and sends every connection a fresh snapshot after each change.
/// </summary>
public sealed class GameActor(IReadOnlyList<BoardDefinition> catalog, HostAccess hostAccess, Random random, ILogger<GameActor> logger)
    : BackgroundService
{
    private readonly Channel<ActorMessage> inbox = Channel.CreateUnbounded<ActorMessage>(new() { SingleReader = true });
    private readonly Dictionary<IClientConnection, Viewer> viewers = [];
    private Seats seats = new();
    private GameState game = GameState.New([.. catalog]);

    public void Post(ActorMessage message) => inbox.Writer.TryWrite(message);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in inbox.Reader.ReadAllAsync(stoppingToken))
        {
            // A bug in handling one message shouldn't stop the game for everyone, so it's logged and the next one runs.
            try
            {
                Handle(message);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Failed to handle {Message}", message);
            }
        }
    }

    private void Handle(ActorMessage message)
    {
        switch (message)
        {
            case ActorMessage.Connected m:
                Connect(m.Connection, m.Role, m.Token, m.HostPassword);
                break;
            case ActorMessage.Reset:
                StartOver();
                break;
            case ActorMessage.Disconnected m:
                if (viewers.Remove(m.Connection)) Broadcast();
                break;
            case ActorMessage.HostCommandReceived m when viewers.GetValueOrDefault(m.Connection) is Viewer.Host:
                HandleHostCommand(m.Connection, m.Command);
                break;
            case ActorMessage.PlayerCommandReceived m when viewers.GetValueOrDefault(m.Connection) is Viewer.Player viewer:
                HandlePlayerCommand(m.Connection, viewer.Id, m.Command, m.ReceivedAt);
                break;
        }
    }

    /// <summary>Discard the game and every seat, and close all connections so that clients reconnect to the new game.</summary>
    private void StartOver()
    {
        game = GameState.New([.. catalog]);
        seats = new Seats();
        foreach (var connection in viewers.Keys) connection.Abort();
        viewers.Clear();
    }

    private void Connect(IClientConnection connection, ClientRole role, string? token, string? hostPassword)
    {
        switch (role)
        {
            case ClientRole.Board:
                viewers[connection] = new Viewer.Board();
                break;
            case ClientRole.Host when seats.IsHost(token):
                viewers[connection] = new Viewer.Host();
                break;
            case ClientRole.Host when !hostAccess.Allows(hostPassword):
                connection.Send(new ServerMessage.Rejected(Rejection.WrongHostPassword));
                return;
            // A host whose browser lost its token gets the seat back as long as no other host is connected.
            case ClientRole.Host when !viewers.Values.Any(v => v is Viewer.Host):
                viewers[connection] = new Viewer.Host();
                connection.Send(new ServerMessage.Welcome(seats.IssueHostToken()));
                break;
            case ClientRole.Host:
                // The refused client disconnects by itself. Until then it has no viewer, so its commands are ignored.
                connection.Send(new ServerMessage.Rejected(Rejection.HostTaken));
                return;
            case ClientRole.Player:
                viewers[connection] = new Viewer.Player(seats.FindPlayer(token));
                break;
        }

        Broadcast();
    }

    private void HandlePlayerCommand(IClientConnection connection, PlayerId? player, PlayerCommand command, DateTimeOffset receivedAt)
    {
        switch (command, player)
        {
            case (PlayerCommand.JoinGame, not null):
                connection.Send(new ServerMessage.Rejected(Rejection.AlreadyJoined));
                break;
            case (PlayerCommand.JoinGame join, null):
                JoinGame(connection, join.Name);
                break;
            case (_, null):
                connection.Send(new ServerMessage.Rejected(Rejection.NotJoined));
                break;
            case (_, { } id):
                if (TryApply(connection, ToCommand(id, command, receivedAt))) Broadcast();
                break;
        }
    }

    private void HandleHostCommand(IClientConnection connection, HostCommand command)
    {
        if (command is HostCommand.StepCommand { Step: var step } && step != game.Step)
        {
            connection.Send(new ServerMessage.Rejected(Rejection.WrongPhase));
            return;
        }

        if (!TryApply(connection, ToCommand(command))) return;
        if (command is HostCommand.RemovePlayer removed) Unseat(removed.Player);
        Broadcast();
    }

    /// <summary>Forget the player's seat so that their phone goes back to the join screen.</summary>
    private void Unseat(PlayerId player)
    {
        seats.Forget(player);
        foreach (var (connection, viewer) in viewers.ToList())
        {
            if (viewer is Viewer.Player { Id: var id } && id == player) viewers[connection] = new Viewer.Player(null);
        }
    }

    private void JoinGame(IClientConnection connection, string name)
    {
        var id = new PlayerId(Guid.NewGuid());
        if (!TryApply(connection, new Command.Join(id, name))) return;
        viewers[connection] = new Viewer.Player(id);
        connection.Send(new ServerMessage.Welcome(seats.IssuePlayerToken(id)));
        Broadcast();
    }

    /// <summary>Applies the command or sends the rejection to the sender. Returns whether it was accepted.</summary>
    private bool TryApply(IClientConnection sender, Command command)
    {
        if (!GameRules.Apply(game, command).TryGetValue(out var next, out var rejection))
        {
            sender.Send(new ServerMessage.Rejected(rejection));
            return false;
        }

        game = next;
        return true;
    }

    private void Broadcast()
    {
        var connected = viewers.Values.OfType<Viewer.Player>().Select(v => v.Id).OfType<PlayerId>().ToHashSet();
        var view = Projection.Public(game, connected);
        ServerMessage? boardSnapshot = null;
        ServerMessage? hostSnapshot = null;
        foreach (var (connection, viewer) in viewers)
        {
            connection.Send(viewer switch
            {
                Viewer.Board => boardSnapshot ??= new ServerMessage.BoardSnapshot(view),
                Viewer.Host => hostSnapshot ??= new ServerMessage.HostSnapshot(view, Projection.Host(game)),
                Viewer.Player p => new ServerMessage.PlayerSnapshot(view, Projection.Seat(game, p.Id)),
                _ => throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Unknown viewer."),
            });
        }
    }

    private Command ToCommand(HostCommand command) => command switch
    {
        HostCommand.ChooseBoard c => new Command.ChooseBoard(c.BoardId),
        HostCommand.StartGame => new Command.StartGame(random.NextDouble(), game.Board.ClueRefs[random.Next(game.Board.ClueCount)]),
        HostCommand.Continue => new Command.Continue(),
        HostCommand.PickClue c => new Command.HostSelectClue(c.Clue),
        HostCommand.OpenBuzzers => new Command.OpenBuzzers(),
        HostCommand.CloseBuzzers => new Command.CloseBuzzers(),
        HostCommand.EnterDailyDoubleWager c => new Command.HostDailyDoubleWager(c.Amount),
        HostCommand.Judge c => new Command.Judge(c.Correct),
        HostCommand.CancelBuzz => new Command.CancelBuzz(),
        HostCommand.SkipToFinal => new Command.SkipToFinal(),
        HostCommand.CloseWagers => new Command.CloseWagers(),
        HostCommand.CloseAnswers => new Command.CloseAnswers(),
        HostCommand.NewGame => new Command.NewGame(),
        HostCommand.AdjustScore c => new Command.AdjustScore(c.Team, c.Delta),
        HostCommand.AssignLeader c => new Command.AssignLeader(c.Team, c.Player),
        HostCommand.AssignControl c => new Command.AssignControl(c.Team),
        HostCommand.RemovePlayer c => new Command.RemovePlayer(c.Player, c.AlsoRemoveTeam),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown host command."),
    };

    private static Command ToCommand(PlayerId player, PlayerCommand command, DateTimeOffset receivedAt) => command switch
    {
        PlayerCommand.CreateTeam c => new Command.CreateTeam(player, new TeamId(Guid.NewGuid()), c.Name, c.Colour),
        PlayerCommand.ChangeTeamColour c => new Command.ChangeTeamColour(player, c.Colour),
        PlayerCommand.JoinTeam c => new Command.JoinTeam(player, c.Team),
        PlayerCommand.Buzz => new Command.Buzz(player, receivedAt),
        PlayerCommand.SelectClue c => new Command.SelectClue(player, c.Clue),
        PlayerCommand.SubmitWager c => new Command.SubmitWager(player, c.Amount),
        PlayerCommand.SubmitAnswer c => new Command.SubmitAnswer(player, c.Answer),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unexpected player command."),
    };

    private abstract record Viewer
    {
        public sealed record Board : Viewer;

        public sealed record Host : Viewer;

        /// <summary>Id is null until the player has joined.</summary>
        public sealed record Player(PlayerId? Id) : Viewer;
    }
}

public abstract record ActorMessage
{
    public sealed record Connected(IClientConnection Connection, ClientRole Role, string? Token, string? HostPassword) : ActorMessage;

    public sealed record Disconnected(IClientConnection Connection) : ActorMessage;

    public sealed record Reset : ActorMessage;

    public sealed record HostCommandReceived(IClientConnection Connection, HostCommand Command) : ActorMessage;

    public sealed record PlayerCommandReceived(IClientConnection Connection, PlayerCommand Command, DateTimeOffset ReceivedAt)
        : ActorMessage;
}
