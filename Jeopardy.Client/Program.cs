using System.Runtime.InteropServices.JavaScript;
using Jeopardy.Client.Sessions;
using NetWasm.UI;
using NetWasm.UI.Browser;

namespace Jeopardy.Client;

public static partial class Program
{
    /// <summary>Start the app. The page passes its origin (which also serves the game's WebSocket), and the join address that the server gave it.</summary>
    [JSExport("start")]
    public static void Start(string origin, string joinAddress)
    {
        var services = new Services().Add(new ServerAddress(origin, joinAddress));
        BrowserApp.Start(new AppRoot(), services, "#app");
    }
}
