using System.Collections.Generic;
using System.Linq;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class FirstPickReel : Component
{
    private const int Cycles = 4;

    private sealed record Entry(string Name, string Colour);

    public Prop<GameView?> Game { get; set; } = default(GameView?);

    public Prop<bool> Spin { get; set; } = true;

    // The strip is built once, from the snapshot at the start of the draw, so the animation doesn't restart when a
    // later snapshot arrives.
    protected override Node Build()
    {
        IReadOnlyList<Entry> strip = [];
        var chosenName = "";
        var chosenColour = "";
        if (Game.Value is { Phase: PhaseView.FirstPickDraw draw } game)
        {
            strip = Strip(game.Teams, draw.Team);
            chosenName = game.TeamName(draw.Team);
            chosenColour = game.TeamColour(draw.Team);
        }

        return Div(Classes(() => "reel", () => Spin.Value && Game.Value?.Teams.Count > 1 ? null : "settled"),
            Div(Class("reel-spin"),
                P(Class("reel-label"), "Picking the starting team…"),
                Div(Class("reel-window"),
                    Div([Class("reel-strip"), Style($"--stop: {strip.Count - 1}"),
                        .. strip.Select(entry => Div(Class("reel-item " + entry.Colour), entry.Name))]))),
            Div(Class("reel-reveal " + chosenColour),
                P(Class("reel-reveal-team"), chosenName),
                P(Class("reel-reveal-line"), "starts!")));
    }

    private static IReadOnlyList<Entry> Strip(IReadOnlyList<TeamView> teams, TeamId chosen)
    {
        var chosenIndex = teams.ToList().FindIndex(t => t.Id == chosen);
        return [.. Enumerable.Range(0, Cycles * teams.Count + chosenIndex + 1).Select(i => new Entry(teams[i % teams.Count].Name, TeamColours.ClassOf(teams[i % teams.Count].Colour)))];
    }
}
