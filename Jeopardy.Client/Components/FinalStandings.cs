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

public sealed class FinalStandings : Component
{
    public Prop<GameView?> Game { get; set; } = default(GameView?);

    public Prop<TeamId?> Highlight { get; set; } = default(TeamId?);

    protected override Node Build() =>
        Div(Class("final-standings"),
            Div(Class("winners"), EachInPlace(() => PodiumOrder, p => p.Team.Id, PodiumPlace)),
            Ol(Class("ranking"), EachInPlace(() => Placings, p => p.Team.Id, RankingRow)));

    private static Element PodiumPlace(Func<Placing> placing) =>
        Div(Classes(() => "place", () => "place-" + placing().Place, () => TeamColours.ClassOf(placing().Team.Colour)),
            Span(Class("place-name"), Text(() => placing().Team.Name)),
            ScoreScreen(() => placing().Team.Score, "score-small"),
            Div(Class("place-block"), Span(Class("place-number"), Text(() => placing().Place))));

    private Element RankingRow(Func<Placing> placing) =>
        Li(Classes(() => "ranking-row", () => TeamColours.ClassOf(placing().Team.Colour), () => placing().Team.Id == Highlight.Value ? "mine" : null),
            Span(Class("ranking-place"), Text(() => placing().Place)),
            Span(Class("ranking-name"), Text(() => placing().Team.Name)),
            ScoreScreen(() => placing().Team.Score, "score-small"));

    private IReadOnlyList<Placing> Placings => Game.Value?.Placings() ?? [];

    // Every team placed 1st to 3rd stands on the podium, ties included. The best place stands in the middle and the
    // rest go alternately left and right of it, as on a real winners' podium: 2nd, 1st, 3rd.
    private IReadOnlyList<Placing> PodiumOrder
    {
        get
        {
            var order = new List<Placing>();
            foreach (var (placing, i) in Placings.Where(p => p.Place <= 3).Select((p, i) => (p, i)))
            {
                if (i % 2 == 1) order.Insert(0, placing);
                else order.Add(placing);
            }

            return order;
        }
    }
}
