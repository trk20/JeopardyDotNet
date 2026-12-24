using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Components;

public sealed class NoticeToast : Component
{
    private const int ShowForMs = 3000;

    private readonly Signal<bool> visible = new(false);

    public Prop<Notice?> Current { get; set; } = default(Notice?);

    private string Message => Current.Value is { } notice ? Rejections.Describe(notice.Reason) : "";

    protected override Node Build()
    {
        _ = new Effect(() =>
        {
            if (Current.Value is null) return;
            visible.Value = true;
            _ = After(ShowForMs, () => visible.Value = false);
        });

        return Div(Class("toast-host"),
            When(() => visible.Value,
                () => Div(Class("toast"), Attr("role", "alert"), Text(() => Message))).AnimateExit());
    }
}
