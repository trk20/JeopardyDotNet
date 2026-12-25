using Jeopardy.Client.Pages;
using NetWasm.UI;
using NetWasm.UI.Routing;
using static NetWasm.UI.Html;

namespace Jeopardy.Client;

/// <summary>Routes to the three views: a player's client, the public board, and the host's controls.</summary>
public sealed class AppRoot : Component
{
    protected override Node Build() =>
        Div(
            Class("app"),
            Routes(
                NotFound,
                Route("/", () => new PlayerPage().Render()),
                Route("/board", () => new BoardPage().Render()),
                Route("/host", () => new HostPage().Render()))); // limited to one connection, no auth (game is for LAN anyway)

    private static Node NotFound() =>
        Section(
            Class("not-found"),
            H1("Nothing here"),
            P("Join at ", Link("/", "the home page"), ". The board shows ", Link("/board", "/board"),
                " and the host runs the game from ", Link("/host", "/host"), "."));
}
