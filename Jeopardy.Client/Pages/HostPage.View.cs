using System;
using System.Collections.Generic;
using System.Globalization;
using Jeopardy.Client.Components;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.GameParts;
using static Jeopardy.Client.Views.GameViewExtensions;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Pages;

public sealed partial class HostPage : Component
{
    private enum HostView
    {
        Refused,
        Connecting,
        Game,
    }

    private enum HostAction
    {
        None,
        StartGame,
        Continue,
        SkipToFinal,
        EnterDailyDoubleWager,
        OpenBuzzers,
        CloseBuzzers,
        Judge,
        CloseWagers,
        CloseAnswers,
        NewGame,
    }

    protected override Node Build()
    {
        Start(Inject<ServerAddress>());

        return Div(Classes(() => "host", () => session.Status.Value == LinkStatus.Open ? null : "offline"),
            new LinkBanner { Status = new(() => session.Status.Value) },
            Header(Class("host-header"),
                Span(Class("wordmark wordmark-small"), "Jeopardy!"),
                Span(Class("host-role"), "Host"),
                Span(Class("host-phase"), Text(() => PhaseTitle))),
            Switch(() => Refused ? HostView.Refused : Game is null ? HostView.Connecting : HostView.Game, shown => shown switch
            {
                HostView.Refused => P(Class("host-message"),
                    Text(() => session.Notice.Value is { } notice ? Rejections.Describe(notice.Reason) : "")),
                HostView.Connecting => P(Class("host-message muted"), "Connecting…"),
                _ => GameLayout(),
            }),
            new NoticeToast { Current = new(() => session.Notice.Value) });
    }

    private Element GameLayout() =>
        Div(Class("host-layout"),
            Div(Class("host-main"),
                Section(Class("panel host-status"),
                    P(Class("host-note"), Text(() => Note)),
                    When(() => ShowsClue, ClueCard),
                    Div(Class("host-actions"), Switch(() => ActionFor(Game?.Phase), ActionView)),
                    When(() => FinalEntries.Count > 0, FinalTable)),
                When(() => Game?.Phase is PhaseView.Lobby, BoardChoice),
                When(() => ShowsBoard, () => Section(Class("panel host-board"),
                    new ClueGrid
                    {
                        Grid = new(() => Game?.Grid),
                        Selected = new(() => Phases.Clue(Game?.Phase)?.Ref),
                        Selectable = new(() => Game?.Phase is PhaseView.Board),
                        OnPick = PickClue,
                    }))),
            TeamsPanel());

    private Element ClueCard() =>
        Div(Class("host-clue"),
            ClueMeta(() => ClueLine),
            P(Class("host-prompt"), Text(() => Details?.Prompt ?? "")),
            P(Class("host-answer"), Span(Class("host-answer-label"), "Correct response"), " ", Text(() => Details?.Answer ?? "")));

    private static HostAction ActionFor(PhaseView? phase) => phase switch
    {
        PhaseView.Lobby => HostAction.StartGame,
        PhaseView.FirstPickDraw or PhaseView.ClueSelected or PhaseView.Revealed or PhaseView.FinalCategory
            or PhaseView.FinalVerdict => HostAction.Continue,
        PhaseView.Board => HostAction.SkipToFinal,
        PhaseView.DailyDoubleWager => HostAction.EnterDailyDoubleWager,
        PhaseView.Reading => HostAction.OpenBuzzers,
        PhaseView.BuzzersOpen => HostAction.CloseBuzzers,
        PhaseView.Answering or PhaseView.DailyDoubleAnswering or PhaseView.FinalJudging => HostAction.Judge,
        PhaseView.FinalWagering => HostAction.CloseWagers,
        PhaseView.FinalClue => HostAction.CloseAnswers,
        PhaseView.GameOver => HostAction.NewGame,
        _ => HostAction.None,
    };

    private Node ActionView(HostAction action) => action switch
    {
        HostAction.StartGame => AdvanceButton("btn btn-primary btn-big", "Start game", step => new HostCommand.StartGame(step)),
        HostAction.Continue => AdvanceButton("btn btn-primary btn-big", Text(() => ContinueLabel), step => new HostCommand.Continue(step)),
        HostAction.SkipToFinal => Button(Type("button"), Class("btn btn-danger"), OnClick(SkipToFinal),
            Text(() => confirmingSkip.Value ? "Tap again to skip to Final Jeopardy" : "Skip to Final Jeopardy")),
        HostAction.EnterDailyDoubleWager => DailyDoubleWagerEntry(),
        HostAction.OpenBuzzers => AdvanceButton("btn btn-primary btn-big", "Open buzzers", step => new HostCommand.OpenBuzzers(step)),
        HostAction.CloseBuzzers => AdvanceButton("btn btn-big", "Close buzzers (nobody)", step => new HostCommand.CloseBuzzers(step)),
        HostAction.Judge => JudgeButtons(),
        HostAction.CloseWagers => ConfirmedAdvanceButton("Close wagers and show the clue", () => MissingWagersNote, "Keep wagers open",
            step => new HostCommand.CloseWagers(step)),
        HostAction.CloseAnswers => ConfirmedAdvanceButton("Close answers", () => MissingAnswersNote, "Keep answers open",
            step => new HostCommand.CloseAnswers(step)),
        HostAction.NewGame => AdvanceButton("btn btn-primary btn-big", "New game with the same teams", step => new HostCommand.NewGame(step)),
        _ => Text(""),
    };

    private Element AdvanceButton(string classes, Content label, Func<int, HostCommand.StepCommand> command) =>
        Button(Type("button"), Class(classes), OnClick(() => Advance(command)), label);

    private Element JudgeButtons() =>
        Div(Class("host-choices"),
            Div(Class("row"),
                AdvanceButton("btn btn-success btn-big", "Correct", step => new HostCommand.Judge(step, Correct: true)),
                AdvanceButton("btn btn-danger btn-big", "Incorrect", step => new HostCommand.Judge(step, Correct: false))),
            When(() => Game?.Phase is PhaseView.Answering,
                () => AdvanceButton("btn", "Accidental buzz: reopen buzzers", step => new HostCommand.CancelBuzz(step))));

    private Element ConfirmedAdvanceButton(string label, Func<string> note, string keepOpenLabel, Func<int, HostCommand.StepCommand> command) =>
        Div(When(() => IsConfirming,
            () => ConfirmationButtons(note, keepOpenLabel, () => label, () => Advance(command)),
            () => Button(Type("button"), Class("btn btn-primary btn-big"), OnClick(AskToConfirm), label)));

    // Cancel takes the place of the button that asked, so that pressing it repeatedly can't confirm.
    private Element ConfirmationButtons(Func<string> note, string cancelLabel, Func<string> confirmLabel, Action confirm) =>
        Div(Class("host-choices"),
            Button(Type("button"), Class("btn btn-big"), OnClick(CancelConfirmation), cancelLabel),
            P(Class("form-note"), Text(note)),
            Button(Type("button"), Class("btn btn-danger btn-big"), OnClick(() => Confirm(confirm)), Text(confirmLabel)));

    private string DailyDoubleTeamName => Game?.Phase is PhaseView.DailyDoubleWager p ? Game.TeamName(p.Team) : "";

    private Element DailyDoubleWagerEntry() =>
        Div(When(() => IsConfirming && DailyDoubleWager is not null,
            () => ConfirmationButtons(() => "Wagers can't be changed once they're in.", "Go back",
                () => "Wager " + Dollars(DailyDoubleWager ?? 0) + " for " + DailyDoubleTeamName, EnterDailyDoubleWager),
            DailyDoubleWagerForm));

    private Element DailyDoubleWagerForm() =>
        Form(Class("row"), Submit(AskToConfirm),
            NumberField(ddWagerText,
                Classes(() => "field", () => DailyDoubleWager is null && ddWagerText.Value.Trim().Length > 0 ? "invalid" : null),
                Attr("min", "0"), Attr("max", () => DailyDoubleWagerLimit.ToString(CultureInfo.InvariantCulture)),
                Attr("placeholder", () => "$0 to " + Dollars(DailyDoubleWagerLimit)), Attr("aria-label", "Wager")),
            Button(Class("btn"), Type("submit"), Disabled(() => DailyDoubleWager is null), "Enter wager for them"));

    private Element FinalTable() =>
        Table(Class("final-table"),
            Thead(Tr(Th("Team"), Th("Wager"), Th("Answer"), Th())),
            Tbody(EachInPlace(() => FinalEntries, e => e.Team, FinalRow)));

    private Element FinalRow(Func<FinalEntryView> entry) =>
        Tr(Classes(() => Game?.TeamColour(entry().Team), () => IsJudgingNow(entry()) ? "current" : null),
            Td(Class("final-team"), Text(() => Game?.TeamName(entry().Team) ?? "")),
            Td(Class("num"), Text(() => entry().Wager is { } wager ? Dollars(wager) : "—")),
            Td(Class("final-answer"), Text(() => entry().Answer is { Length: > 0 } answer ? answer : "—")),
            Td(Class("mark"), Text(() => FinalResult(entry()))));

    private Element BoardChoice() =>
        Section(Class("panel"),
            P(Class("label"), "Board"),
            EachInPlace(() => Details?.Boards ?? [], b => b.Id, board =>
                Button(Type("button"),
                    Classes(() => "board-option", () => board().Id == Details?.BoardId ? "chosen" : null),
                    OnClick(() => Send(new HostCommand.ChooseBoard(board().Id))),
                    Text(() => board().Title))));

    private Element TeamsPanel() =>
        Section(Class("panel host-side"),
            Div(Class("panel-head"),
                P(Class("label"), "Teams"),
                Label(Class("step"), "Adjust by ",
                    NumberField(stepText, Classes(() => "field field-small", () => AdjustStep is null ? "invalid" : null)))),
            Div(Class("host-teams"), EachInPlace(() => Game?.Teams ?? [], t => t.Id, TeamCard)),
            When(() => Game is { Unassigned.Count: > 0 }, () => Div(Class("host-unassigned"),
                P(Class("label"), "Not on a team"),
                Ul(Class("host-members"), EachInPlace(() => Game?.Unassigned ?? [], p => p.Id, player => MemberRow(player, null))))));

    private Element TeamCard(Func<TeamView> team) =>
        Div(Classes(() => "host-team", () => TeamColours.ClassOf(team().Colour)),
            Div(Class("host-team-head"),
                Span(Class("host-team-name"), Text(() => team().Name)),
                When(() => Game?.Control is not null, () => PickControl(team)),
                Span(Class("host-score"),
                    AdjustButton("Subtract", "-", () => Adjust(team().Id, -1)),
                    ScoreScreen(() => team().Score, "score-small", () => session.ScoreChanges.Value.GetValueOrDefault(team().Id)),
                    AdjustButton("Add", "+", () => Adjust(team().Id, 1)))),
            Ul(Class("host-members"), EachInPlace(() => team().Members, m => m.Id, member => MemberRow(member, team))));

    private Element PickControl(Func<TeamView> team) =>
        Div(Classes(() => "host-pick", () => Game?.Phase is PhaseView.Board ? null : "unavailable"),
            When(() => Game?.Control == team().Id,
                () => Span(Class("badge"), "picking"),
                () => Button(Type("button"), Class("link-btn"),
                    OnClick(() => Send(new HostCommand.AssignControl(team().Id))),
                    "give pick")));

    private Element AdjustButton(string label, string symbol, Action adjust) =>
        Button(Type("button"), Class("btn btn-small"), Attr("aria-label", label), Disabled(() => AdjustStep is null), OnClick(adjust), symbol);

    private Element MemberRow(Func<PlayerView> player, Func<TeamView>? team) =>
        Li(Classes(() => "host-member", () => player().Connected ? null : "offline"),
            Span(Class("dot")),
            Span(Class("host-member-name"), Text(() => player().Name)),
            When(() => CanRemove(player(), team?.Invoke()), () => Button(Type("button"), Class("link-btn"),
                OnClick(() => Remove(player(), team?.Invoke())),
                Text(() => RemoveLabel(player(), team?.Invoke())))),
            team is null ? Spread() : LeaderControl(player, team));

    private Content LeaderControl(Func<PlayerView> player, Func<TeamView> team) =>
        When(() => player().Id == team().Leader,
            () => Span(Class("badge"), "leader"),
            () => Button(Type("button"), Class("link-btn"),
                OnClick(() => Send(new HostCommand.AssignLeader(team().Id, player().Id))),
                "make leader"));
}
