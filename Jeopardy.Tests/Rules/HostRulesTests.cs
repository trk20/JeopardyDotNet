using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;
using static Jeopardy.Tests.Rules.RulesHarness;

namespace Jeopardy.Tests.Rules;

public class HostRulesTests
{
    [Test]
    public void Removing_a_player_passes_on_leadership_and_a_started_game_removes_a_team_with_its_last_player_only_when_told_to()
    {
        var lobby = Lobby().Apply(new Command.RemovePlayer(P1, AlsoRemoveTeam: false));
        lobby.Team(Red).Leader.ShouldBe(P2);
        lobby.FindPlayer(P1).ShouldBeNull();
        lobby.Apply(new Command.RemovePlayer(P2, AlsoRemoveTeam: false)).FindTeam(Red).ShouldBeNull();

        var started = OnBoard().Apply(new Command.RemovePlayer(P1, AlsoRemoveTeam: false));
        started.Team(Red).Members.ShouldBe([P2]);
        started.Rejects(new Command.RemovePlayer(P2, AlsoRemoveTeam: false)).ShouldBe(Rejection.OnlyTeamMember);

        var removed = started.Apply(new Command.RemovePlayer(P2, AlsoRemoveTeam: true));
        removed.FindTeam(Red).ShouldBeNull();
        removed.FindPlayer(P2).ShouldBeNull();
    }

    [Test]
    public void Removing_the_team_in_control_passes_control_to_the_next_team()
    {
        var game = OnBoard().Apply(
            new Command.RemovePlayer(P2, AlsoRemoveTeam: false),
            new Command.RemovePlayer(P1, AlsoRemoveTeam: true));

        game.Control.ShouldBe(Blue);
        game.Apply(new Command.HostSelectClue(B100)).Phase.ShouldBeOfType<Phase.ClueSelected>().Team.ShouldBe(Blue);
    }

    [Test]
    public void Player_who_is_answering_cannot_be_removed()
    {
        var game = BuzzersOpen().Apply(new Command.Buzz(P2, T0));

        game.Rejects(new Command.RemovePlayer(P2, AlsoRemoveTeam: false)).ShouldBe(Rejection.PlayerInPlay);
    }

    [Test]
    public void Team_that_a_clue_was_picked_for_or_that_has_a_final_result_cannot_be_removed()
    {
        var picked = OnBoard().Apply(new Command.RemovePlayer(P2, AlsoRemoveTeam: false), new Command.HostSelectClue(B100));
        picked.Rejects(new Command.RemovePlayer(P1, AlsoRemoveTeam: true)).ShouldBe(Rejection.TeamInPlay);

        var over = OnBoard().Apply(
            new Command.RemovePlayer(P2, AlsoRemoveTeam: false),
            new Command.SkipToFinal(),
            new Command.Continue(),
            new Command.CloseWagers(),
            new Command.CloseAnswers(),
            new Command.Judge(Correct: false),
            new Command.Continue(),
            new Command.Judge(Correct: false),
            new Command.Continue());
        over.Rejects(new Command.RemovePlayer(P1, AlsoRemoveTeam: true)).ShouldBe(Rejection.TeamInPlay);
    }

    [Test]
    public void Host_can_pick_a_clue_for_the_team_in_control()
    {
        var game = OnBoard().Apply(new Command.HostSelectClue(B100));

        var selected = game.Phase.ShouldBeOfType<Phase.ClueSelected>();
        selected.SelectedBy.ShouldBeNull();
        selected.Team.ShouldBe(Red);
        game.Rejects(new Command.HostSelectClue(B200)).ShouldBe(Rejection.WrongPhase);
    }

    [Test]
    public void Host_can_hand_the_pick_to_another_team_until_a_clue_is_picked()
    {
        var game = OnBoard().Apply(new Command.AssignControl(Blue));

        game.Rejects(new Command.SelectClue(P1, A100)).ShouldBe(Rejection.NotInControl);
        var picked = game.Apply(new Command.SelectClue(P3, A100));
        picked.Phase.ShouldBeOfType<Phase.ClueSelected>().Team.ShouldBe(Blue);
        picked.Rejects(new Command.AssignControl(Red)).ShouldBe(Rejection.WrongPhase);
        game.Rejects(new Command.AssignControl(new TeamId(Guid.NewGuid()))).ShouldBe(Rejection.UnknownTeam);
    }

    [Test]
    public void New_game_goes_back_to_the_lobby_with_the_same_teams_and_every_score_at_zero()
    {
        var over = OnBoard().Apply(
            new Command.SelectClue(P1, A100),
            new Command.AdjustScore(Red, 700),
            new Command.AdjustScore(Blue, -200),
            new Command.Continue(),
            new Command.OpenBuzzers(),
            new Command.CloseBuzzers(),
            new Command.Continue(),
            new Command.SkipToFinal(),
            new Command.Continue(),
            new Command.CloseWagers(),
            new Command.CloseAnswers(),
            new Command.Judge(Correct: false),
            new Command.Continue(),
            new Command.Judge(Correct: false),
            new Command.Continue());
        Lobby().Rejects(new Command.NewGame()).ShouldBe(Rejection.WrongPhase);

        var again = over.Apply(new Command.NewGame());

        again.Phase.ShouldBeOfType<Phase.Lobby>();
        again.Teams.Select(t => (t.Id, t.Members.Count, t.Score)).ShouldBe([(Red, 2, 0), (Blue, 2, 0)]);
        again.UsedClues.ShouldBeEmpty();
        again.Control.ShouldBeNull();
    }

    [Test]
    public void Final_wager_above_a_limit_that_a_score_adjustment_lowered_is_cut_to_the_limit()
    {
        var game = OnBoard().Apply(
            new Command.AdjustScore(Red, 1000),
            new Command.SkipToFinal(),
            new Command.Continue(),
            new Command.SubmitWager(P1, 1000),
            new Command.AdjustScore(Red, -800));

        game.Phase.ShouldBeOfType<Phase.FinalWagering>().Wagers[Red].ShouldBe(500);
    }

    [Test]
    public void Host_can_enter_the_daily_double_wager_within_the_same_limit_as_the_team()
    {
        var wagering = OnBoard().Apply(new Command.SelectClue(P1, A200DailyDouble), new Command.Continue());
        wagering.Phase.ShouldBeOfType<Phase.DailyDoubleWager>();

        wagering.Rejects(new Command.HostDailyDoubleWager(201)).ShouldBe(Rejection.WagerOutOfRange);
        var answering = wagering.Apply(new Command.HostDailyDoubleWager(200));

        answering.Phase.ShouldBeOfType<Phase.DailyDoubleAnswering>().Wager.ShouldBe(200);
        OnBoard().Rejects(new Command.HostDailyDoubleWager(100)).ShouldBe(Rejection.WrongPhase);
    }

    [Test]
    public void Score_adjustment_that_would_pass_a_million_is_refused()
    {
        var game = OnBoard().Apply(new Command.AdjustScore(Red, 1_000_000));

        game.Rejects(new Command.AdjustScore(Red, 1)).ShouldBe(Rejection.ScoreOutOfRange);
        game.Rejects(new Command.AdjustScore(Blue, int.MinValue)).ShouldBe(Rejection.ScoreOutOfRange);
    }

    [Test]
    public void Step_moves_on_with_the_phase_and_with_each_final_answer_judged_but_not_with_wagers()
    {
        var wagering = OnBoard().Apply(new Command.SkipToFinal(), new Command.Continue());
        var step = wagering.Step;

        wagering.Apply(new Command.SubmitWager(P1, 100)).Step.ShouldBe(step);
        var judging = wagering.Apply(new Command.CloseWagers(), new Command.CloseAnswers());
        judging.Step.ShouldBe(step + 2);
        judging.Apply(new Command.Judge(Correct: true)).Step.ShouldBe(step + 3);
    }
}
