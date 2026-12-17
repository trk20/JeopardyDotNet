using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;
using static Jeopardy.Tests.Rules.RulesHarness;

namespace Jeopardy.Tests.Rules;

public class InputRulesTests
{
    [Test]
    public void Names_are_tidied_and_must_be_visible_and_short()
    {
        var eve = new PlayerId(Guid.NewGuid());
        var lobby = Lobby();

        lobby.Apply(new Command.Join(eve, "  Eve\n  Smith ")).FindPlayer(eve)!.Name.ShouldBe("Eve Smith");
        lobby.Rejects(new Command.Join(eve, "​​")).ShouldBe(Rejection.NameRequired);
        lobby.Rejects(new Command.Join(eve, new string('x', GameRules.MaxNameLength + 1))).ShouldBe(Rejection.NameTooLong);
        lobby.Rejects(new Command.CreateTeam(P1, new TeamId(Guid.NewGuid()), new string('x', 25), TeamColour.Teal))
            .ShouldBe(Rejection.NameTooLong);
    }

    [Test]
    public void Team_colour_must_be_one_of_the_seven()
    {
        Lobby().Rejects(new Command.CreateTeam(P1, new TeamId(Guid.NewGuid()), "Odd", (TeamColour)42))
            .ShouldBe(Rejection.UnknownColour);
        Lobby().Rejects(new Command.ChangeTeamColour(P1, (TeamColour)(-1))).ShouldBe(Rejection.UnknownColour);
    }

    [Test]
    public void Player_alone_on_a_team_can_recreate_it_under_the_same_name_in_another_case()
    {
        var solo = GameState.New([Board]).Apply(
            new Command.Join(P1, "Ann"),
            new Command.CreateTeam(P1, Red, "Owls", TeamColour.Red));
        var renamed = new TeamId(Guid.NewGuid());

        solo.Apply(new Command.CreateTeam(P1, renamed, "owls", TeamColour.Red)).Team(renamed).Name.ShouldBe("owls");
    }

    [Test]
    public void Final_answer_must_not_be_blank_or_longer_than_the_limit()
    {
        var game = OnBoard().Apply(new Command.SkipToFinal(), new Command.Continue(), new Command.CloseWagers());

        game.Rejects(new Command.SubmitAnswer(P1, "   ")).ShouldBe(Rejection.AnswerRequired);
        game.Rejects(new Command.SubmitAnswer(P1, new string('x', GameRules.MaxAnswerLength + 1))).ShouldBe(Rejection.AnswerTooLong);
    }
}
