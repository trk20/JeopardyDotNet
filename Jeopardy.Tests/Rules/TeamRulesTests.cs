using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;
using static Jeopardy.Tests.Rules.RulesHarness;

namespace Jeopardy.Tests.Rules;

public class TeamRulesTests
{
    [Test]
    public void Leader_who_switches_teams_hands_leadership_to_the_earliest_remaining_member()
    {
        var game = Lobby().Apply(
            new Command.JoinTeam(P3, Red),
            new Command.JoinTeam(P1, Blue));

        var red = game.Team(Red);
        red.Leader.ShouldBe(P2);
        red.Members.ShouldBe([P2, P3]);
        game.Team(Blue).Members.ShouldBe([P4, P1]);
    }

    [Test]
    public void Team_left_with_no_players_is_removed()
    {
        var game = Lobby().Apply(
            new Command.JoinTeam(P3, Red),
            new Command.JoinTeam(P4, Red));

        game.FindTeam(Blue).ShouldBeNull();
    }

    [Test]
    public void Once_started_players_on_a_team_cannot_switch_or_create_teams_but_a_player_without_one_can_join()
    {
        var late = new PlayerId(Guid.NewGuid());
        var game = OnBoard().Apply(new Command.Join(late, "Eve"));

        game.Rejects(new Command.JoinTeam(P1, Blue)).ShouldBe(Rejection.AlreadyOnTeam);
        game.Rejects(new Command.CreateTeam(late, new TeamId(Guid.NewGuid()), "Green", TeamColour.Green)).ShouldBe(Rejection.TeamsLocked);
        game.Apply(new Command.JoinTeam(late, Blue)).Team(Blue).Members.ShouldContain(late);
    }

    [Test]
    public void New_team_cannot_take_a_colour_that_another_team_has_but_can_take_one_its_creator_leaves_behind()
    {
        var eve = new PlayerId(Guid.NewGuid());
        var game = Lobby().Apply(new Command.Join(eve, "Eve"));

        game.Rejects(new Command.CreateTeam(eve, new TeamId(Guid.NewGuid()), "Crimson", TeamColour.Red))
            .ShouldBe(Rejection.TeamColourTaken);

        var solo = GameState.New([Board]).Apply(
            new Command.Join(P1, "Ann"),
            new Command.CreateTeam(P1, Red, "Red", TeamColour.Red));
        var renamed = new TeamId(Guid.NewGuid());
        solo.Apply(new Command.CreateTeam(P1, renamed, "Crimson", TeamColour.Red)).Team(renamed).Colour.ShouldBe(TeamColour.Red);
    }

    [Test]
    public void Only_the_leader_can_change_the_team_colour_and_only_to_a_free_one()
    {
        var game = Lobby();

        game.Rejects(new Command.ChangeTeamColour(P2, TeamColour.Green)).ShouldBe(Rejection.NotLeader);
        game.Rejects(new Command.ChangeTeamColour(P1, TeamColour.Blue)).ShouldBe(Rejection.TeamColourTaken);
        game.Apply(new Command.ChangeTeamColour(P1, TeamColour.Green)).Team(Red).Colour.ShouldBe(TeamColour.Green);
        OnBoard().Rejects(new Command.ChangeTeamColour(P1, TeamColour.Green)).ShouldBe(Rejection.TeamsLocked);
    }

    [Test]
    public void Game_cannot_start_without_a_team()
    {
        var game = GameState.New([Board]).Apply(new Command.Join(P1, "Ann"));

        game.Rejects(new Command.StartGame(0, A200DailyDouble)).ShouldBe(Rejection.NoTeams);
    }

    [Test]
    public void Start_roll_picks_the_team_in_control()
    {
        Lobby().Apply(new Command.StartGame(Roll: 0.99, A200DailyDouble)).Control.ShouldBe(Blue);
    }
}
