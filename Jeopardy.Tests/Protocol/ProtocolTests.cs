using Jeopardy.Shared;
using MessagePack;
using Shouldly;

namespace Jeopardy.Tests.Protocol;

public class ProtocolTests
{
    private static readonly TeamId Red = new(Guid.NewGuid());
    private static readonly TeamId Blue = new(Guid.NewGuid());
    private static readonly PlayerId Ann = new(Guid.NewGuid());
    private static readonly PlayerId Bob = new(Guid.NewGuid());
    private static readonly ClueInfo Clue = new(new ClueRef(3, 4), "Rivières", 800);

    private static readonly IReadOnlyList<PhaseView> Phases =
    [
        new PhaseView.Lobby(),
        new PhaseView.FirstPickDraw(Red),
        new PhaseView.Board(),
        new PhaseView.ClueSelected(Clue, Ann),
        new PhaseView.ClueSelected(Clue, null),
        new PhaseView.Reading(Clue, "Ce fleuve « coule »"),
        new PhaseView.BuzzersOpen(Clue, "Prompt", [Red, Blue]),
        new PhaseView.Answering(Clue, "Prompt", Player: Bob, Team: Blue, LockedOut: [Red]),
        new PhaseView.DailyDoubleWager(Clue, Red, 1200),
        new PhaseView.DailyDoubleAnswering(Clue, "Prompt", Red, 700),
        new PhaseView.Revealed(Clue, "Prompt", "Le Saint-Laurent", Correct: new Answerer(Blue, Bob), DailyDouble: null),
        new PhaseView.Revealed(Clue, "Prompt", "Answer", Correct: new Answerer(Red, Player: null), DailyDouble: new TeamWager(Red, 650)),
        new PhaseView.Revealed(Clue, "Prompt", "Answer", Correct: null, DailyDouble: null),
        new PhaseView.FinalCategory("Final category"),
        new PhaseView.FinalWagering("Final category", [Blue]),
        new PhaseView.FinalClue("Final category", "Final prompt", []),
        new PhaseView.FinalVerdict("Space", "First on the Moon.", JudgedBefore: [], Result: new FinalResultView(Red, "Armstrong", 500, Correct: true), IsLast: false),
        new PhaseView.FinalJudging(
            "Final category", "Final prompt", [new FinalResultView(Red, "Ottawa", 300, Correct: true)], new FinalResponseView(Blue, "Toronto")),
        new PhaseView.GameOver([new FinalResultView(Red, "Ottawa", 300, Correct: true), new FinalResultView(Blue, "Toronto", 50, Correct: false)]),
    ];

    private static readonly IReadOnlyList<ServerMessage> ServerMessages =
    [
        new ServerMessage.Welcome("seat-token"),
        new ServerMessage.Rejected(Rejection.TeamLockedOut),
        .. Phases.Select((phase, i) => new ServerMessage.BoardSnapshot(Game(i, phase))),
        new ServerMessage.HostSnapshot(
            Game(40, new PhaseView.Board()),
            new HostDetails(
                Boards: [new BoardOption("christmas", "Christmas"), new BoardOption("sample", "Sample")],
                BoardId: "christmas",
                Prompt: "Host prompt",
                Answer: "Host answer",
                IsDailyDouble: true,
                FinalEntries: [new FinalEntryView(Red, 200, "Ottawa"), new FinalEntryView(Blue, null, null)])),
        new ServerMessage.HostSnapshot(
            Game(41, new PhaseView.Lobby()) with { Grid = null, Control = null },
            new HostDetails(Boards: [], BoardId: "sample", Prompt: null, Answer: null, IsDailyDouble: false, FinalEntries: [])),
        new ServerMessage.PlayerSnapshot(Game(42, new PhaseView.Lobby()), null),
        new ServerMessage.PlayerSnapshot(Game(43, new PhaseView.Board()), new PlayerSeat(Ann, "Ann", Red, IsLeader: true, WagerLimit: 1000, Wager: 250, Answer: "Ottawa")),
        new ServerMessage.PlayerSnapshot(Game(44, new PhaseView.Board()), new PlayerSeat(Bob, "Bob", Team: null, IsLeader: false, WagerLimit: null, Wager: null, Answer: null)),
    ];

    private static readonly IReadOnlyList<HostCommand> HostCommands =
    [
        new HostCommand.ChooseBoard("christmas"),
        new HostCommand.StartGame(1),
        new HostCommand.Continue(2),
        new HostCommand.PickClue(3, new ClueRef(1, 2)),
        new HostCommand.OpenBuzzers(4),
        new HostCommand.CloseBuzzers(5),
        new HostCommand.EnterDailyDoubleWager(6, 900),
        new HostCommand.Judge(7, true),
        new HostCommand.CancelBuzz(8),
        new HostCommand.SkipToFinal(8),
        new HostCommand.CloseWagers(9),
        new HostCommand.CloseAnswers(10),
        new HostCommand.NewGame(11),
        new HostCommand.AdjustScore(Blue, -200),
        new HostCommand.AssignLeader(Red, Bob),
        new HostCommand.AssignControl(Blue),
        new HostCommand.RemovePlayer(Ann, AlsoRemoveTeam: true),
    ];

    private static readonly IReadOnlyList<PlayerCommand> PlayerCommands =
    [
        new PlayerCommand.JoinGame("Ann"),
        new PlayerCommand.CreateTeam("Les Hiboux", TeamColour.Purple),
        new PlayerCommand.JoinTeam(Blue),
        new PlayerCommand.ChangeTeamColour(TeamColour.Teal),
        new PlayerCommand.Buzz(),
        new PlayerCommand.SelectClue(new ClueRef(5, 0)),
        new PlayerCommand.SubmitWager(1500),
        new PlayerCommand.SubmitAnswer("Qu'est-ce que Montréal?"),
    ];

    [Test]
    public void Samples_cover_every_message_type()
    {
        var sampled = ServerMessages.Concat<object>(Phases).Concat(HostCommands).Concat(PlayerCommands).Select(m => m.GetType()).ToHashSet();
        var messageBases = new[] { typeof(ServerMessage), typeof(PhaseView), typeof(HostCommand), typeof(PlayerCommand) };
        var messageTypes = typeof(ServerMessage).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && messageBases.Any(b => b.IsAssignableFrom(t)));

        messageTypes.ShouldAllBe(t => sampled.Contains(t));
    }

    [Test]
    public void Every_message_reads_back_as_it_was_written()
    {
        foreach (var message in ServerMessages) ShouldRoundTrip(message);
        foreach (var command in HostCommands) ShouldRoundTrip(command);
        foreach (var command in PlayerCommands) ShouldRoundTrip(command);
    }

    private static void ShouldRoundTrip<T>(T message) where T : class
    {
        // The browser's options, which only support types that the source generator has seen.
        var options = MessagePackSerializerOptions.DefaultAot;
        var written = MessagePackSerializer.Serialize(message, options);
        var readBack = MessagePackSerializer.Deserialize<T>(written, options).ShouldNotBeNull();
        readBack.GetType().ShouldBe(message.GetType());
        MessagePackSerializer.Serialize(readBack, options).ShouldBe(written);
    }

    private static GameView Game(int step, PhaseView phase) => new(
        Step: step,
        Phase: phase,
        BoardTitle: "Board title",
        Grid: new BoardGrid([new CategoryView("Rivières", [new CellView(new ClueRef(0, 0), 200, true), new CellView(new ClueRef(0, 1), 400, false)])]),
        Teams: [new TeamView(Red, "Red", TeamColour.Red, Score: -100, Leader: Ann, Members: [new PlayerView(Ann, "Ann", true), new PlayerView(Bob, "Bob", false)])],
        Unassigned: [new PlayerView(new PlayerId(Guid.NewGuid()), "Cat", true)],
        Control: Blue);
}
