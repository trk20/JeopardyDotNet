using System;
using System.Collections.Generic;
using Jeopardy.Client.Views;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class ScorePop : Component
{
    // Matches the longest animation in app.css.
    private const int ShowForMs = 2600;

    public Prop<ScoreChange?> Change { get; set; } = default(ScoreChange?);

    protected override Node Build() =>
        Span(Class("score-pop-host"),
            Each(() => Shown, change => change.Number, change =>
                Span(Class(change.Delta < 0 ? "score-pop down" : "score-pop up"), Style($"--since: {MillisecondsSince(change)}"),
                    Span(Class("score-pop-amount"), GameViewExtensions.SignedDollars(change.Delta)))));

    // Podiums and rows around a score popup get rebuilt by later snapshots, so it needs to start the animation advanced to the time since the change
    private IReadOnlyList<ScoreChange> Shown => Change.Value is { } change && MillisecondsSince(change) < ShowForMs ? [change] : [];

    private static long MillisecondsSince(ScoreChange change) => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - change.At;
}
