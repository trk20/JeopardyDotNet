using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;
using static Jeopardy.Tests.Rules.RulesHarness;

namespace Jeopardy.Tests.Rules;

public class WagerRulesTests
{
    private static GameState DailyDouble(int redScore) =>
        OnBoard().Apply(
            new Command.AdjustScore(Red, redScore),
            new Command.SelectClue(P2, A200DailyDouble),
            new Command.Continue());

    [Test]
    public void Daily_double_wager_is_limited_to_the_highest_clue_value_when_the_score_is_lower()
    {
        var game = DailyDouble(redScore: 50);

        game.Rejects(new Command.SubmitWager(P1, 201)).ShouldBe(Rejection.WagerOutOfRange);
        game.Apply(new Command.SubmitWager(P1, 200)).Phase.ShouldBeOfType<Phase.DailyDoubleAnswering>().Wager.ShouldBe(200);
    }

    [Test]
    public void Daily_double_wager_is_limited_to_the_score_when_that_is_higher()
    {
        var game = DailyDouble(redScore: 700);

        game.Rejects(new Command.SubmitWager(P1, 701)).ShouldBe(Rejection.WagerOutOfRange);
        game.Apply(new Command.SubmitWager(P1, 700));
    }

    [Test]
    public void Only_the_leader_of_the_team_that_picked_wagers_on_a_daily_double()
    {
        var game = DailyDouble(redScore: 0);

        game.Rejects(new Command.SubmitWager(P2, 100)).ShouldBe(Rejection.NotLeader);
        game.Rejects(new Command.SubmitWager(P3, 100)).ShouldBe(Rejection.NotInControl);
    }

    [Test]
    public void Wrong_daily_double_answer_loses_the_wager_and_keeps_control()
    {
        var game = DailyDouble(redScore: 300).Apply(new Command.SubmitWager(P1, 250), new Command.Judge(Correct: false));

        game.Team(Red).Score.ShouldBe(50);
        game.Control.ShouldBe(Red);
    }

    [Test]
    public void Final_wager_limit_is_the_score_or_500_so_a_team_below_zero_can_still_play()
    {
        var game = OnBoard().Apply(new Command.AdjustScore(Red, -300), new Command.AdjustScore(Blue, 800),
            new Command.SkipToFinal(), new Command.Continue());

        game.Rejects(new Command.SubmitWager(P1, 501)).ShouldBe(Rejection.WagerOutOfRange);
        game.Rejects(new Command.SubmitWager(P3, 801)).ShouldBe(Rejection.WagerOutOfRange);
        game.Apply(new Command.SubmitWager(P1, 500), new Command.SubmitWager(P3, 800));
    }

    [Test]
    public void Final_answers_are_judged_from_the_lowest_score_up_and_each_verdict_stays_until_the_host_continues()
    {
        var game = OnBoard().Apply(
            new Command.AdjustScore(Red, 1000),
            new Command.AdjustScore(Blue, 400),
            new Command.SkipToFinal(),
            new Command.Continue(),
            new Command.SubmitWager(P1, 600),
            new Command.CloseWagers(),
            new Command.SubmitAnswer(P1, "  guess  "),
            new Command.CloseAnswers());

        var judging = game.Phase.ShouldBeOfType<Phase.FinalJudging>();
        judging.Pending.Select(e => e.Team).ShouldBe([Blue, Red]);
        judging.Pending[0].Wager.ShouldBe(0);
        judging.Pending[1].Answer.ShouldBe("guess");

        game = game.Apply(new Command.Judge(Correct: true));
        game.Rejects(new Command.Judge(Correct: true)).ShouldBe(Rejection.WrongPhase);
        game = game.Apply(new Command.Continue(), new Command.Judge(Correct: false));
        game.Rejects(new Command.Judge(Correct: true)).ShouldBe(Rejection.WrongPhase);
        game = game.Apply(new Command.Continue());

        game.Phase.ShouldBeOfType<Phase.GameOver>().Results.Select(r => r.Correct).ShouldBe([true, false]);
        game.Team(Red).Score.ShouldBe(400);
        game.Team(Blue).Score.ShouldBe(400);
    }
}
