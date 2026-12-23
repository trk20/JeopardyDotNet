using System.Text;
using Jeopardy.Shared;
using Shouldly;

namespace Jeopardy.Tests.Protocol;

public class ProtocolJsonTests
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
        new PhaseView.Answering(Clue, "Prompt", Bob, Blue, [Red]),
        new PhaseView.DailyDoubleWager(Clue, Red, 1200),
        new PhaseView.DailyDoubleAnswering(Clue, "Prompt", Red, 700),
        new PhaseView.Revealed(Clue, "Prompt", "Le Saint-Laurent", new Answerer(Blue, Bob), null),
        new PhaseView.Revealed(Clue, "Prompt", "Answer", new Answerer(Red, null), new TeamWager(Red, 650)),
        new PhaseView.Revealed(Clue, "Prompt", "Answer", null, null),
        new PhaseView.FinalCategory("Final category"),
        new PhaseView.FinalWagering("Final category", [Blue]),
        new PhaseView.FinalClue("Final category", "Final prompt", []),
        new PhaseView.FinalVerdict("Space", "First on the Moon.", [], new FinalResultView(Red, "Armstrong", 500, true), IsLast: false),
        new PhaseView.FinalJudging(
            "Final category", "Final prompt", [new FinalResultView(Red, "Ottawa", 300, true)], new FinalResponseView(Blue, "Toronto")),
        new PhaseView.GameOver([new FinalResultView(Red, "Ottawa", 300, true), new FinalResultView(Blue, "Toronto", 50, false)]),
    ];

    private static readonly IReadOnlyList<ServerMessage> ServerMessages =
    [
        new ServerMessage.Welcome("seat-token"),
        new ServerMessage.Rejected(Rejection.TeamLockedOut),
        new ServerMessage.Heartbeat(),
        .. Phases.Select((phase, i) => new ServerMessage.BoardSnapshot(Game(i, phase))),
        new ServerMessage.HostSnapshot(
            Game(40, new PhaseView.Board()),
            new HostDetails(
                [new BoardOption("christmas", "Christmas"), new BoardOption("sample", "Sample")],
                "christmas",
                "Host prompt",
                "Host answer",
                true,
                [new FinalEntryView(Red, 200, "Ottawa"), new FinalEntryView(Blue, null, null)])),
        new ServerMessage.HostSnapshot(Game(41, new PhaseView.Lobby()) with { Grid = null, Control = null }, new HostDetails([], "sample", null, null, false, [])),
        new ServerMessage.PlayerSnapshot(Game(42, new PhaseView.Lobby()), null),
        new ServerMessage.PlayerSnapshot(Game(43, new PhaseView.Board()), new PlayerSeat(Ann, "Ann", Red, true, 1000, 250, "Ottawa")),
        new ServerMessage.PlayerSnapshot(Game(44, new PhaseView.Board()), new PlayerSeat(Bob, "Bob", null, false, null, null, null)),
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
        new HostCommand.RemovePlayer(Ann, true),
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
        foreach (var message in ServerMessages)
        {
            RoundTrip(message, ProtocolJson.Serialize, json => ProtocolJson.ReadServerMessage(json));
        }

        foreach (var command in HostCommands)
        {
            RoundTrip(command, ProtocolJson.Serialize, json => ProtocolJson.ReadHostCommand(json));
        }

        foreach (var command in PlayerCommands)
        {
            RoundTrip(command, ProtocolJson.Serialize, json => ProtocolJson.ReadPlayerCommand(json));
        }
    }

    [Test]
    [Arguments("")]
    [Arguments("not json")]
    [Arguments("[]")]
    [Arguments("{}")]
    [Arguments("""{"type":"pickClue"}""")]
    [Arguments("""{"type":"pickClue","step":null,"clue":{"category":1,"row":2}}""")]
    [Arguments("""{"type":"pickClue","step":"3","clue":{"category":1,"row":2}}""")]
    [Arguments("""{"type":"pickClue","step":3,"clue":{"category":1}}""")]
    [Arguments("""{"type":"pickClue","step":3.5,"clue":{"category":1,"row":2}}""")]
    [Arguments("""{"type":"judge","step":3,"correct":"yes"}""")]
    [Arguments("""{"type":"assignLeader","team":"not a guid","player":"6f9619ff-8b86-d011-b42d-00cf4fc964ff"}""")]
    [Arguments("""{"type":"launchMissiles","step":3}""")]
    public void Malformed_host_commands_read_as_null(string json) =>
        ProtocolJson.ReadHostCommand(Encoding.UTF8.GetBytes(json)).ShouldBeNull();

    [Test]
    public void Commands_read_with_type_anywhere_and_colours_by_name_or_number()
    {
        ProtocolJson.ReadHostCommand(Encoding.UTF8.GetBytes("""{"step":3,"correct":false,"type":"judge"}"""))
            .ShouldBe(new HostCommand.Judge(3, false));
        ProtocolJson.ReadPlayerCommand(Encoding.UTF8.GetBytes("""{"type":"changeTeamColour","colour":"orange"}"""))
            .ShouldBe(new PlayerCommand.ChangeTeamColour(TeamColour.Orange));
        ProtocolJson.ReadPlayerCommand(Encoding.UTF8.GetBytes("""{"type":"changeTeamColour","colour":42}"""))
            .ShouldBe(new PlayerCommand.ChangeTeamColour((TeamColour)42));
    }

    private static void RoundTrip<T>(T message, Func<T, byte[]> write, Func<byte[], T?> read) where T : class
    {
        var json = write(message);
        var readBack = read(json).ShouldNotBeNull(Encoding.UTF8.GetString(json));
        readBack.GetType().ShouldBe(message.GetType());
        Encoding.UTF8.GetString(write(readBack)).ShouldBe(Encoding.UTF8.GetString(json));
    }

    private static GameView Game(int step, PhaseView phase) => new(
        step,
        phase,
        "Board title",
        new BoardGrid([new CategoryView("Rivières", [new CellView(new ClueRef(0, 0), 200, true), new CellView(new ClueRef(0, 1), 400, false)])]),
        [new TeamView(Red, "Red", TeamColour.Red, -100, Ann, [new PlayerView(Ann, "Ann", true), new PlayerView(Bob, "Bob", false)])],
        [new PlayerView(new PlayerId(Guid.NewGuid()), "Cat", true)],
        Blue);
}
