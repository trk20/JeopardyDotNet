using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Jeopardy.Tests.Rules;
using MessagePack;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static Jeopardy.Shared.ServerMessage;

namespace Jeopardy.Tests.Integration;

public sealed class GameServerFactory : WebApplicationFactory<Program>
{
    // The in-memory test server has no address that a WebSocket client could connect to.
    public GameServerFactory() => UseKestrel(port: 0);

    public string? HostPassword { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("HostPassword", HostPassword);
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<IReadOnlyList<BoardDefinition>>([RulesHarness.Board]);
            // 0.3 of the board's four clues puts the Daily Double on the second, A200.
            services.AddSingleton<Random>(new FixedRandom(0.3));
        });
    }
}

/// <summary>Random source that returns the same roll every time.</summary>
internal sealed class FixedRandom(double roll) : Random
{
    public override double NextDouble() => roll;

    public override int Next(int maxValue) => (int)(roll * maxValue);
}

public class GameServerTests
{
    [Test]
    public async Task Whole_game_plays_through_over_websockets_and_the_board_sees_only_the_answers_of_revealed_clues()
    {
        await using var app = new GameServerFactory();
        await using var board = await TestClient<IBoardHub>.ConnectAsync(app);
        await using var host = await TestClient<IHostHub>.ConnectAsync(app);
        await host.NextAsync<Welcome>();
        await using var ann = await JoinAsync(app, "Ann");
        await using var bob = await JoinAsync(app, "Bob");
        await using var cat = await JoinAsync(app, "Cat");

        ann.Hub.Send(new PlayerCommand.CreateTeam("Red", TeamColour.Red));
        var red = (await bob.NextPlayerAsync(s => s.Game.Teams.Count == 1)).Game.Teams[0].Id;
        bob.Hub.Send(new PlayerCommand.JoinTeam(red));
        cat.Hub.Send(new PlayerCommand.CreateTeam("Blue", TeamColour.Blue));
        await host.NextHostAsync(s => s.Game.Teams.Count == 2 && s.Game.Teams[0].Members.Count == 2);

        var draw = await host.AdvanceAsync(step => new HostCommand.StartGame(step));
        var first = draw.Game.Control!.Value;
        var second = draw.Game.Teams.Single(t => t.Id != first).Id;
        var (picker, other) = first == red ? (ann, cat) : (cat, ann);

        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        picker.Hub.Send(new PlayerCommand.SelectClue(RulesHarness.A100));
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.ClueSelected);
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        await host.AdvanceAsync(step => new HostCommand.OpenBuzzers(step));

        picker.Hub.Send(new PlayerCommand.Buzz());
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.Answering);
        (await host.AdvanceAsync(step => new HostCommand.Judge(step, Correct: false)))
            .Game.Phase.ShouldBeOfType<PhaseView.BuzzersOpen>().LockedOut.Count.ShouldBe(1);
        other.Hub.Send(new PlayerCommand.Buzz());
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.Answering);
        var revealed = await host.AdvanceAsync(step => new HostCommand.Judge(step, Correct: true));
        revealed.Game.Control.ShouldBe(second);
        revealed.Game.Phase.ShouldBeOfType<PhaseView.Revealed>().Answer.ShouldBe("A one");

        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        other.Hub.Send(new PlayerCommand.SelectClue(RulesHarness.A200DailyDouble));
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.ClueSelected);
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        var wagering = await other.NextPlayerAsync(s => s.Game.Phase is PhaseView.DailyDoubleWager);
        wagering.You!.WagerLimit.ShouldBe(200);
        other.Hub.Send(new PlayerCommand.SubmitWager(200));
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.DailyDoubleAnswering);
        await host.AdvanceAsync(step => new HostCommand.Judge(step, Correct: true));

        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        await host.AdvanceAsync(step => new HostCommand.SkipToFinal(step));
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        picker.Hub.Send(new PlayerCommand.SubmitWager(500));
        other.Hub.Send(new PlayerCommand.SubmitWager(300));
        var wagered = await host.NextHostAsync(s => s.Game.Phase is PhaseView.FinalWagering { Submitted.Count: 2 });
        var firstBeforeFinal = wagered.Game.Teams.Single(t => t.Id == first).Score;
        var secondBeforeFinal = wagered.Game.Teams.Single(t => t.Id == second).Score;
        await host.AdvanceAsync(step => new HostCommand.CloseWagers(step));
        picker.Hub.Send(new PlayerCommand.SubmitAnswer("A guess"));
        other.Hub.Send(new PlayerCommand.SubmitAnswer("No idea"));
        await host.NextHostAsync(s => s.Game.Phase is PhaseView.FinalClue { Submitted.Count: 2 });
        var judging = await host.AdvanceAsync(step => new HostCommand.CloseAnswers(step));
        ((PhaseView.FinalJudging)judging.Game.Phase).Current.Team.ShouldBe(first);
        await host.AdvanceAsync(step => new HostCommand.Judge(step, Correct: true));
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        await host.AdvanceAsync(step => new HostCommand.Judge(step, Correct: false));
        await host.AdvanceAsync(step => new HostCommand.Continue(step));

        var over = await board.NextAsync<BoardSnapshot>(s => s.Game.Phase is PhaseView.GameOver);
        over.Game.Teams.Single(t => t.Id == first).Score.ShouldBe(firstBeforeFinal + 500);
        over.Game.Teams.Single(t => t.Id == second).Score.ShouldBe(secondBeforeFinal - 300);

        string[] unrevealed = ["B one", "B two", "Final answer"];
        host.Received.ShouldContain(message => AsJson(message).Contains("Final answer"));
        board.Received.ShouldAllBe(message => !unrevealed.Any(AsJson(message).Contains));
    }

    [Test]
    public async Task Player_who_reconnects_with_their_token_gets_the_same_seat()
    {
        await using var app = new GameServerFactory();
        await using var host = await TestClient<IHostHub>.ConnectAsync(app);
        string token;
        PlayerSeat seat;
        await using (var ann = await JoinAsync(app, "Ann"))
        {
            ann.Hub.Send(new PlayerCommand.CreateTeam("Red", TeamColour.Red));
            seat = (await ann.NextPlayerAsync(s => s.You?.Team is not null)).You!;
            token = ann.Token.ShouldNotBeNull();
        }

        await host.NextHostAsync(s => s.Game.Teams is [{ Members: [{ Connected: false }] }]);

        await using var again = await TestClient<IPlayerHub>.ConnectAsync(app, token);
        (await again.NextAsync<PlayerSnapshot>()).You.ShouldBe(seat);
        await host.NextHostAsync(s => s.Game.Teams is [{ Members: [{ Connected: true }] }]);
    }

    [Test]
    public async Task Host_seat_goes_to_a_new_browser_only_while_no_host_is_connected()
    {
        await using var app = new GameServerFactory();
        string firstToken;
        await using (var first = await TestClient<IHostHub>.ConnectAsync(app))
        {
            firstToken = (await first.NextAsync<Welcome>()).Token;
            await using var intruder = await TestClient<IHostHub>.ConnectAsync(app);
            (await intruder.NextAsync<Rejected>()).Reason.ShouldBe(Rejection.HostTaken);
        }

        await using var replacement = await ConnectHostWhenFreeAsync(app);
        await using var returning = await TestClient<IHostHub>.ConnectAsync(app, firstToken);
        (await returning.NextAsync<Rejected>()).Reason.ShouldBe(Rejection.HostTaken);
    }

    [Test]
    public async Task Host_with_a_password_set_needs_it_until_they_have_a_seat()
    {
        await using var app = new GameServerFactory { HostPassword = "crème brûlée & 50%" };
        await using var missing = await TestClient<IHostHub>.ConnectAsync(app);
        (await missing.NextAsync<Rejected>()).Reason.ShouldBe(Rejection.WrongHostPassword);
        await using var wrong = await TestClient<IHostHub>.ConnectAsync(app, hostPassword: "cake");
        (await wrong.NextAsync<Rejected>()).Reason.ShouldBe(Rejection.WrongHostPassword);
        wrong.Received.ShouldNotContain(m => m is HostSnapshot);

        await using var host = await TestClient<IHostHub>.ConnectAsync(app, hostPassword: app.HostPassword);
        var token = (await host.NextAsync<Welcome>()).Token;
        await using var returning = await TestClient<IHostHub>.ConnectAsync(app, token);
        await returning.NextAsync<HostSnapshot>();
    }

    [Test]
    public async Task Host_command_from_a_step_the_game_has_left_is_refused()
    {
        await using var app = new GameServerFactory();
        await using var host = await TestClient<IHostHub>.ConnectAsync(app);
        await using var ann = await JoinAsync(app, "Ann");
        await using var cat = await JoinAsync(app, "Cat");
        ann.Hub.Send(new PlayerCommand.CreateTeam("Red", TeamColour.Red));
        cat.Hub.Send(new PlayerCommand.CreateTeam("Blue", TeamColour.Blue));
        await host.NextHostAsync(s => s.Game.Teams.Count == 2);
        await host.AdvanceAsync(step => new HostCommand.StartGame(step));
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        await host.AdvanceAsync(step => new HostCommand.SkipToFinal(step));
        await host.AdvanceAsync(step => new HostCommand.Continue(step));
        await host.AdvanceAsync(step => new HostCommand.CloseWagers(step));
        var judging = await host.AdvanceAsync(step => new HostCommand.CloseAnswers(step));

        // A late second click on "Correct" for the first team must not judge the next one.
        host.Hub.Send(new HostCommand.Judge(judging.Game.Step, Correct: true));
        host.Hub.Send(new HostCommand.Continue(judging.Game.Step + 1));
        host.Hub.Send(new HostCommand.Judge(judging.Game.Step, Correct: true));

        (await host.NextAsync<Rejected>()).Reason.ShouldBe(Rejection.WrongPhase);
        host.Received.OfType<HostSnapshot>().Last().Game.Phase.ShouldBeOfType<PhaseView.FinalJudging>().Judged.Count.ShouldBe(1);
    }

    [Test]
    public async Task Invalid_commands_are_ignored_and_the_connection_keeps_working()
    {
        await using var app = new GameServerFactory();
        await using var phone = await TestClient<IPlayerHub>.ConnectAsync(app);
        await phone.NextAsync<PlayerSnapshot>();

        phone.Hub.Send(null!);
        phone.Hub.Send(new PlayerCommand.JoinGame(null!));
        phone.Hub.Send(new PlayerCommand.JoinGame("Ann"));
        await phone.NextAsync<Welcome>();
        phone.Hub.Send(new PlayerCommand.SelectClue(null!));
        phone.Hub.Send(new PlayerCommand.CreateTeam("Odd", (TeamColour)42));

        await phone.NextAsync<Rejected>(m => m.Reason == Rejection.UnknownColour);
    }

    /// <summary>Connects a new host browser, retrying until the server has seen the last host leave.</summary>
    private static async Task<TestClient<IHostHub>> ConnectHostWhenFreeAsync(GameServerFactory app)
    {
        for (var attempt = 0; ; attempt++)
        {
            var host = await TestClient<IHostHub>.ConnectAsync(app);
            var reply = await host.NextAsync<ServerMessage>(m => m is Welcome or Rejected);
            if (reply is Welcome) return host;
            await host.DisposeAsync();
            if (attempt == 20) throw new ShouldAssertException("The host seat never came free.");
            await Task.Delay(50);
        }
    }

    private static async Task<TestClient<IPlayerHub>> JoinAsync(GameServerFactory app, string name)
    {
        var client = await TestClient<IPlayerHub>.ConnectAsync(app);
        client.Hub.Send(new PlayerCommand.JoinGame(name));
        await client.NextAsync<Welcome>();
        return client;
    }

    private static string AsJson(ServerMessage message) => MessagePackSerializer.ConvertToJson(MessagePackSerializer.Serialize(message));
}
