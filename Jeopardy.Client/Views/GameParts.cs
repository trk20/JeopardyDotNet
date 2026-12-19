using System;
using Jeopardy.Client.Components;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Views;

public static class GameParts
{
    public static Element ScoreScreen(Func<int> score, string size = "", Func<ScoreChange?>? change = null) =>
        Span(Classes(() => "score-screen", () => size, () => GameViewExtensions.NegativeScoreClass(score())),
            Text(() => GameViewExtensions.Dollars(score())),
            change is null ? Spread() : new ScorePop { Change = new(change) });

    public static Element ScreenNote(Func<string> text) => P(Class("screen-note"), Text(text));

    public static Element ClueMeta(Func<string> text) => P(Class("clue-meta"), Text(text));

    public static Element CluePrompt(Func<PhaseView?> phase) => P(Class("clue-text"), Text(() => Phases.Prompt(phase())));

    public static Element FinalBadge() => P(Class("badge-big"), "Final Jeopardy!");

    public static Element CorrectResponse(Func<string> answer) =>
        P(Class("clue-answer"), Span(Class("clue-answer-label"), "Correct response"), " ", Text(answer));
}
