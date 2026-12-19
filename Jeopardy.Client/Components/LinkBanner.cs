using Jeopardy.Client.Interop;
using NetWasm.UI;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class LinkBanner : Component
{
    public Prop<LinkStatus> Status { get; set; } = LinkStatus.Open;

    protected override Node Build() =>
        Div(Class("link-banner-host"),
            When(() => Status.Value is LinkStatus.Reconnecting, () => Div(Class("link-banner"), "Reconnecting…")));
}
