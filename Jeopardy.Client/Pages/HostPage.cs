using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Pages;

public sealed partial class HostPage
{
    private const int ConfirmWindowMs = 3000;

    // Longer than a double click, so that its second click can't press the button that replaced the first.
    private const int NewButtonsHoldMs = 600;

    private ServerAddress server = null!;
    private HostSession session = null!;
    private readonly Signal<string> stepText = new("100");
    private readonly Signal<bool> confirmingSkip = new(false);
    private readonly Signal<string> ddWagerText = new("");
    private readonly Signal<int?> confirmingStep = new(null);
    private long confirmationShownAt;
    private long skipArmedAt;
    private readonly Signal<PlayerId?> confirmingTeamRemoval = new(null);
    private long teamRemovalArmedAt;

    private void Start(ServerAddress server)
    {
        this.server = server;
        session = new HostSession(server);
        OnCleanup(session.Dispose);
        new Effect(DisarmSkipOffTheBoard);
    }

    // The timer that disarms the skip button stops with the button, so a tap made just before a clue was picked would
    // otherwise still count when the board comes back.
    private void DisarmSkipOffTheBoard()
    {
        if (Game?.Phase is not PhaseView.Board) confirmingSkip.Value = false;
    }

    private GameView? Game => session.Snapshot.Value?.Game;

    private HostDetails? Details => session.Snapshot.Value?.Host;

    private bool Refused => session.Status.Value == LinkStatus.Stopped;

    private void Send(HostCommand command) => session.Send(command);

    /// <summary>
    /// Move the game on, from the step that the host is looking at. A click that comes just after the buttons changed
    /// is ignored. Returns whether the command was sent.
    /// </summary>
    private bool Advance(Func<int, HostCommand.StepCommand> command)
    {
        if (Game is not { } game) return false;
        if (IsWithinNewButtonsHold(session.StepChangedAt)) return false;
        Send(command(game.Step));
        return true;
    }

    private bool IsConfirming => confirmingStep.Value is { } step && step == Game?.Step;

    private void AskToConfirm()
    {
        if (Game is not { } game || IsWithinNewButtonsHold(session.StepChangedAt)) return;
        confirmationShownAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        confirmingStep.Value = game.Step;
    }

    private void CancelConfirmation()
    {
        if (!IsWithinNewButtonsHold(confirmationShownAt)) confirmingStep.Value = null;
    }

    private void Confirm(Action action)
    {
        if (!IsWithinNewButtonsHold(confirmationShownAt)) action();
    }

    private static bool IsWithinNewButtonsHold(long shownAt) =>
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - shownAt < NewButtonsHoldMs;

    private void PickClue(ClueRef clue) => Advance(step => new HostCommand.PickClue(step, clue));

    /// <summary>Amount in the "Adjust by" field, or null when it isn't a whole number from 1 to 1,000,000.</summary>
    private int? AdjustStep =>
        int.TryParse(stepText.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var step) && step is >= 1 and <= 1_000_000
            ? step
            : null;

    private void Adjust(TeamId team, int direction)
    {
        if (AdjustStep is { } step) Send(new HostCommand.AdjustScore(team, direction * step));
    }

    private int DailyDoubleWagerLimit => (Game?.Phase as PhaseView.DailyDoubleWager)?.WagerLimit ?? 0;

    /// <summary>Wager in the host's Daily Double field, or null when it isn't a whole number within the team's limit.</summary>
    private int? DailyDoubleWager =>
        int.TryParse(ddWagerText.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var wager)
        && wager >= 0 && wager <= DailyDoubleWagerLimit
            ? wager
            : null;

    private void EnterDailyDoubleWager()
    {
        if (DailyDoubleWager is { } wager && Advance(step => new HostCommand.EnterDailyDoubleWager(step, wager))) ddWagerText.Value = "";
    }

    /// <summary>
    /// Skip to Final Jeopardy on a second tap, so that a stray tap doesn't end the board. The second click of a double
    /// click comes too soon to count.
    /// </summary>
    private void SkipToFinal()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (!confirmingSkip.Peek())
        {
            confirmingSkip.Value = true;
            skipArmedAt = now;
            After(ConfirmWindowMs, () => confirmingSkip.Value = confirmingSkip.Peek() && skipArmedAt != now);
            return;
        }

        if (now - skipArmedAt < NewButtonsHoldMs) return;
        confirmingSkip.Value = false;
        Advance(step => new HostCommand.SkipToFinal(step));
    }

    /// <summary>
    /// Returns whether the host can remove the player: they're offline, they aren't picking or answering, and the team
    /// isn't in play if it goes with them.
    /// </summary>
    private bool CanRemove(PlayerView player, TeamView? team) =>
        !player.Connected
        && Game is { } game
        && Phases.PlayerInPlay(game.Phase) != player.Id
        && (!RemovesTeam(team) || !IsInPlay(game, team.Id));

    /// <summary>Returns whether removing a player from the team removes the team too: they're its only player in a started game.</summary>
    private bool RemovesTeam([NotNullWhen(true)] TeamView? team) =>
        Game?.Phase is not (null or PhaseView.Lobby) && team is { Members.Count: 1 };

    // Same rule as the server's. A clue is always selected for the team in control.
    private bool IsInPlay(GameView game, TeamId team) => game.Phase switch
    {
        PhaseView.FirstPickDraw p => p.Team == team,
        PhaseView.ClueSelected => game.Control == team,
        PhaseView.Answering p => p.Team == team,
        PhaseView.DailyDoubleWager p => p.Team == team,
        PhaseView.DailyDoubleAnswering p => p.Team == team,
        PhaseView.Revealed p => p.Correct?.Team == team || p.DailyDouble?.Team == team,
        PhaseView.FinalJudging or PhaseView.FinalVerdict or PhaseView.GameOver => FinalEntries.Any(e => e.Team == team),
        _ => false,
    };

    private string RemoveLabel(PlayerView player, TeamView? team) =>
        !RemovesTeam(team) ? "remove"
        : confirmingTeamRemoval.Value == player.Id ? "tap again to remove " + team.Name
        : "remove with team";

    /// <summary>
    /// Remove the player. When their team goes with them, it takes a second tap, so that a stray tap doesn't lose a
    /// team and its score. The second click of a double click comes too soon to count.
    /// </summary>
    private void Remove(PlayerView player, TeamView? team)
    {
        if (!RemovesTeam(team))
        {
            Send(new HostCommand.RemovePlayer(player.Id, AlsoRemoveTeam: false));
            return;
        }

        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (confirmingTeamRemoval.Peek() != player.Id)
        {
            confirmingTeamRemoval.Value = player.Id;
            teamRemovalArmedAt = now;
            After(ConfirmWindowMs, () =>
            {
                if (teamRemovalArmedAt == now) confirmingTeamRemoval.Value = null;
            });
            return;
        }

        if (now - teamRemovalArmedAt < NewButtonsHoldMs) return;
        confirmingTeamRemoval.Value = null;
        Send(new HostCommand.RemovePlayer(player.Id, AlsoRemoveTeam: true));
    }

    private bool ShowsClue => Phases.Clue(Game?.Phase) is not null || FinalCategory is not null;

    private string ClueLine
    {
        get
        {
            if (FinalCategory is { } category) return "Final Jeopardy! · " + category;
            return Game?.Phase switch
            {
                PhaseView.ClueSelected p when Details?.IsDailyDouble == true =>
                    p.Clue.Category + " · " + GameViewExtensions.Dollars(p.Clue.Value) + " · Daily Double",
                PhaseView.DailyDoubleWager p => p.Clue.Category + " · Daily Double",
                var phase => Phases.Clue(phase) is { } clue ? clue.Category + " · " + Phases.ClueValue(phase) : "",
            };
        }
    }

    // The board has nothing left to pick once Final Jeopardy starts, so the clue and the table take its place.
    private bool ShowsBoard => FinalCategory is null && Game?.Phase is not (null or PhaseView.Lobby or PhaseView.GameOver);

    private string? FinalCategory => Game?.Phase switch
    {
        PhaseView.FinalCategory p => p.Category,
        PhaseView.FinalWagering p => p.Category,
        PhaseView.FinalClue p => p.Category,
        PhaseView.FinalJudging p => p.Category,
        PhaseView.FinalVerdict p => p.Category,
        _ => null,
    };

    private string PhaseTitle => Game?.Phase switch
    {
        PhaseView.Lobby => "Lobby",
        PhaseView.FirstPickDraw => "First pick",
        PhaseView.Board => "Board",
        PhaseView.ClueSelected => "Clue selected",
        PhaseView.Reading => "Read the clue",
        PhaseView.BuzzersOpen => "Buzzers open",
        PhaseView.Answering => "Answering",
        PhaseView.DailyDoubleWager => "Daily Double",
        PhaseView.DailyDoubleAnswering => "Daily Double",
        PhaseView.Revealed => "Revealed",
        PhaseView.FinalCategory => "Final category",
        PhaseView.FinalWagering => "Final wagers",
        PhaseView.FinalClue => "Final clue",
        PhaseView.FinalJudging or PhaseView.FinalVerdict => "Final judging",
        PhaseView.GameOver => "Game over",
        _ => "",
    };

    private string Note
    {
        get
        {
            var game = Game;
            if (game is null) return "";
            var playerCount = game.Teams.Sum(t => t.Members.Count) + game.Unassigned.Count;
            return game.Phase switch
            {
                PhaseView.Lobby => GameViewExtensions.Count(playerCount, "player") + ", " + GameViewExtensions.Count(game.Teams.Count, "team") + ". Join at "
                    + server.JoinAddress + ".",
                PhaseView.FirstPickDraw p => game.TeamName(p.Team) + " picks first.",
                PhaseView.Board => "Waiting for " + game.TeamName(game.Control) + " to pick a clue (you can also pick it for them).",
                PhaseView.ClueSelected { SelectedBy: { } player } => game.PlayerName(player) + " picked this clue.",
                PhaseView.ClueSelected => "You picked this clue for " + game.TeamName(game.Control) + ".",
                PhaseView.Reading => "Open buzzers when you're done reading.",
                PhaseView.BuzzersOpen p => p.LockedOut.Count == 0
                    ? "Waiting for buzz."
                    : GameViewExtensions.Sentence("Locked out: " + string.Join(", ", p.LockedOut.Select(t => game.TeamName(t)))),
                PhaseView.Answering p => GameViewExtensions.Sentence(game.PlayerName(p.Player) + " buzzed in for " + game.TeamName(p.Team)),
                PhaseView.DailyDoubleWager p => "Waiting for " + GameViewExtensions.Possessive(game.TeamName(p.Team)) + " leader to wager.",
                PhaseView.DailyDoubleAnswering p => game.TeamName(p.Team) + " wagered " + GameViewExtensions.Dollars(p.Wager) + ".",
                PhaseView.Revealed => GameViewExtensions.Sentence(Phases.ClueStatus(game).Text(game)),
                PhaseView.FinalCategory => "Read out the category and open wagers.",
                PhaseView.FinalWagering p => "Wagers locked in: " + p.Submitted.Count + " of " + game.Teams.Count + ".",
                PhaseView.FinalClue p => "Answers in: " + p.Submitted.Count + " of " + game.Teams.Count + ".",
                PhaseView.FinalJudging p => GameViewExtensions.Sentence("Judge " + game.TeamName(p.Current.Team)),
                PhaseView.FinalVerdict p => GameViewExtensions.Sentence(
                    game.TeamName(p.Result.Team) + (p.Result.Correct ? " got it right" : " got it wrong")),
                PhaseView.GameOver => GameViewExtensions.Sentence(game.WinnerLine()),
                _ => "",
            };
        }
    }

    private string ContinueLabel => Game?.Phase switch
    {
        PhaseView.FirstPickDraw => "Show the board",
        PhaseView.ClueSelected when Details?.IsDailyDouble == true => "Reveal the Daily Double",
        PhaseView.ClueSelected => "Show the clue",
        PhaseView.Revealed when Game.Grid?.Categories.All(c => c.Cells.All(cell => cell.Used)) == true => "Go to Final Jeopardy",
        PhaseView.Revealed => "Back to the board",
        PhaseView.FinalCategory => "Open wagers",
        PhaseView.FinalVerdict { IsLast: true } => "Show the winner",
        PhaseView.FinalVerdict => "Next answer",
        _ => "Continue",
    };

    private IReadOnlyList<FinalEntryView> FinalEntries => Details?.FinalEntries ?? [];

    private string MissingWagersNote =>
        FinalEntries.Where(e => e.Wager is null).Select(e => Game?.TeamName(e.Team) ?? "").ToList() is { Count: > 0 } missing
            ? "No wager yet, so $0: " + string.Join(", ", missing)
            : "Every team has wagered.";

    private string MissingAnswersNote =>
        FinalEntries.Where(e => e.Answer is null).Select(e => Game?.TeamName(e.Team) ?? "").ToList() is { Count: > 0 } missing
            ? "No answer yet: " + string.Join(", ", missing)
            : "Every team has answered.";

    private bool IsJudgingNow(FinalEntryView entry) => Game?.Phase is PhaseView.FinalJudging p && p.Current.Team == entry.Team;

    private string FinalResult(FinalEntryView entry) =>
        Phases.FinalResults(Game?.Phase).FirstOrDefault(r => r.Team == entry.Team) is { } result
            ? result.Correct ? "✓" : "✗"
            : "";
}
