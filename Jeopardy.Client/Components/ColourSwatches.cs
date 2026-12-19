using System;
using System.Collections.Generic;
using System.Linq;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class ColourSwatches : Component
{
    public Prop<TeamColour?> Selected { get; set; } = default(TeamColour?);

    public Prop<IReadOnlyCollection<TeamColour>> Taken { get; set; } = Array.Empty<TeamColour>();

    public Action<TeamColour>? OnChoose { get; set; }

    protected override Node Build() =>
        Div(Class("swatches"), Attr("role", "radiogroup"),
            Each(() => TeamColours.All, colour => colour, Swatch));

    private Element Swatch(TeamColour colour) =>
        Button(Type("button"), Attr("role", "radio"), Attr("aria-label", TeamColours.NameOf(colour)),
            Classes(() => "swatch", () => TeamColours.ClassOf(colour), () => IsChosen(colour) ? "chosen" : null),
            Attr("aria-checked", () => IsChosen(colour) ? "true" : "false"),
            Disabled(() => Taken.Value.Contains(colour)),
            OnClick(() => OnChoose?.Invoke(colour)));

    private bool IsChosen(TeamColour colour) => colour == Selected.Value;
}
