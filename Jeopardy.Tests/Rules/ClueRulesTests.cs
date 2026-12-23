using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;
using static Jeopardy.Tests.Rules.RulesHarness;

namespace Jeopardy.Tests.Rules;

public class ClueRulesTests
{
    [Test]
    public void Only_the_team_in_control_can_pick_a_clue()
    {
        var game = OnBoard();

        game.Rejects(new Command.SelectClue(P3, A100)).ShouldBe(Rejection.NotInControl);
        game.Apply(new Command.SelectClue(P2, A100)).Phase.ShouldBeOfType<Phase.ClueSelected>();
    }

    [Test]
    public void Daily_double_is_the_clue_placed_when_the_game_starts()
    {
        var game = Lobby().Apply(new Command.StartGame(Roll: 0, B100), new Command.Continue());

        game.Apply(new Command.SelectClue(P1, B100), new Command.Continue()).Phase.ShouldBeOfType<Phase.DailyDoubleWager>();
        game.Apply(new Command.SelectClue(P1, A200DailyDouble), new Command.Continue()).Phase.ShouldBeOfType<Phase.Reading>();
        Lobby().Rejects(new Command.StartGame(Roll: 0, new ClueRef(5, 0))).ShouldBe(Rejection.UnknownClue);
    }

    [Test]
    public void Buzzing_before_buzzers_open_locks_out_that_player_for_a_quarter_second()
    {
        var game = OnBoard()
            .Apply(new Command.SelectClue(P1, A100), new Command.Continue())
            .Apply(new Command.Buzz(P3, T0), new Command.OpenBuzzers());

        game.Rejects(new Command.Buzz(P3, T0.AddMilliseconds(200))).ShouldBe(Rejection.TooEarly);
        game.Apply(new Command.Buzz(P3, T0.AddMilliseconds(250))).Phase.ShouldBeOfType<Phase.Answering>().Player.ShouldBe(P3);
        game.Apply(new Command.Buzz(P4, T0.AddMilliseconds(1))).Phase.ShouldBeOfType<Phase.Answering>().Player.ShouldBe(P4);
    }

    [Test]
    public void Buzzing_while_another_team_answers_counts_as_early()
    {
        var game = BuzzersOpen().Apply(
            new Command.Buzz(P1, T0),
            new Command.Buzz(P3, T0.AddMilliseconds(10)),
            new Command.Judge(Correct: false));

        game.Rejects(new Command.Buzz(P3, T0.AddMilliseconds(100))).ShouldBe(Rejection.TooEarly);
    }

    [Test]
    public void Wrong_answer_costs_points_and_locks_out_the_whole_team()
    {
        var game = BuzzersOpen().Apply(new Command.Buzz(P1, T0), new Command.Judge(Correct: false));

        game.Team(Red).Score.ShouldBeLessThan(0);
        game.Phase.ShouldBeOfType<Phase.BuzzersOpen>().LockedOut.ShouldBe([Red]);
        game.Rejects(new Command.Buzz(P2, T0.AddSeconds(1))).ShouldBe(Rejection.TeamLockedOut);
    }

    [Test]
    public void Cancelled_buzz_costs_nothing_and_lets_the_same_team_buzz_again()
    {
        var game = BuzzersOpen().Apply(
            new Command.Buzz(P3, T0),
            new Command.Judge(Correct: false),
            new Command.Buzz(P1, T0.AddSeconds(1)),
            new Command.CancelBuzz());

        game.Team(Red).Score.ShouldBe(0);
        game.Phase.ShouldBeOfType<Phase.BuzzersOpen>().LockedOut.ShouldBe([Blue]);
        game.Apply(new Command.Buzz(P1, T0.AddSeconds(2))).Phase.ShouldBeOfType<Phase.Answering>().Player.ShouldBe(P1);
    }

    [Test]
    public void Correct_answer_scores_and_takes_control()
    {
        var game = BuzzersOpen().Apply(new Command.Buzz(P4, T0), new Command.Judge(Correct: true));

        game.Team(Blue).Score.ShouldBe(100);
        game.Control.ShouldBe(Blue);
        game.Phase.ShouldBeOfType<Phase.Revealed>().Correct.ShouldBe(new Answerer(Blue, P4));
    }

    [Test]
    public void When_every_team_is_wrong_the_clue_is_revealed_and_control_stays_with_the_picker()
    {
        var game = BuzzersOpen().Apply(
            new Command.Buzz(P3, T0),
            new Command.Judge(Correct: false),
            new Command.Buzz(P1, T0.AddSeconds(1)),
            new Command.Judge(Correct: false));

        game.Phase.ShouldBeOfType<Phase.Revealed>().Correct.ShouldBeNull();
        game.Control.ShouldBe(Red);
    }

    [Test]
    public void Continuing_after_the_last_clue_goes_to_final_jeopardy()
    {
        var game = OnBoard();
        foreach (var clue in new[] { A100, B100, B200 })
        {
            game = game.Apply(new Command.SelectClue(P1, clue), new Command.Continue(), new Command.OpenBuzzers(),
                new Command.CloseBuzzers(), new Command.Continue());
        }

        game = game.Apply(new Command.SelectClue(P1, A200DailyDouble), new Command.Continue(),
            new Command.SubmitWager(P1, 0), new Command.Judge(Correct: true));

        game.Apply(new Command.Continue()).Phase.ShouldBeOfType<Phase.FinalCategory>();
    }
}
