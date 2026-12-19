using System;
using System.Collections.Generic;
using System.Linq;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.GameParts;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class Scoreboard : Component
{
    public Prop<GameView?> Game { get; set; } = default(GameView?);

    public Prop<IReadOnlyDictionary<TeamId, ScoreChange>> Changes { get; set; } = new Dictionary<TeamId, ScoreChange>();

    protected override Node Build() =>
        Div(Class("stage"), EachInPlace(() => Game.Value?.Teams ?? [], t => t.Id, Podium));

    private Element Podium(Func<TeamView> team) =>
        Div(Classes(() => "podium", () => TeamColours.ClassOf(team().Colour), () => State(team())),
            Span(Class("podium-note"), Text(() => Note(team()))),
            Div(Class("podium-ledge")),
            Div(Class("podium-front"),
                ScoreScreen(() => team().Score, change: () => Changes.Value.GetValueOrDefault(team().Id)),
                Span(Class("podium-name"), Text(() => team().Name)),
                Span(Class("podium-lamp"))),
            Div(Class("podium-base")));

    private string State(TeamView team)
    {
        var game = Game.Value;
        if (game is null) return "";
        if (game.Phase is PhaseView.Answering a && a.Team == team.Id) return "answering";
        if (game.Phase is PhaseView.DailyDoubleWager d && d.Team == team.Id) return "answering";
        if (game.Phase is PhaseView.DailyDoubleAnswering dd && dd.Team == team.Id) return "answering";
        if (game.Phase is PhaseView.GameOver) return team.Score == game.Teams.Max(t => t.Score) ? "winner" : "";
        if (Phases.LockedOut(game.Phase).Contains(team.Id)) return "locked";
        return game.Control == team.Id && game.Phase is PhaseView.Board or PhaseView.ClueSelected
            ? "control"
            : "";
    }

    private string Note(TeamView team)
    {
        var phase = Game.Value?.Phase;
        return phase switch
        {
            PhaseView.FinalWagering p when p.Submitted.Contains(team.Id) => "Wager in",
            PhaseView.FinalClue p when p.Submitted.Contains(team.Id) => "Answer in",
            PhaseView.Answering a when a.Team == team.Id => "Buzzed in",
            PhaseView.BuzzersOpen or PhaseView.Answering when Phases.LockedOut(phase).Contains(team.Id) => "Locked out",
            PhaseView.Board or PhaseView.ClueSelected when Game.Value?.Control == team.Id => "Picking",
            _ => "",
        };
    }
}
