using System.Runtime.InteropServices.JavaScript;
using Jeopardy.Client.Sessions;
using NetWasm.UI;
using NetWasm.UI.Browser;

namespace Jeopardy.Client;

public static partial class Program
{
    /// <summary>Start the app. The page passes its origin, which also serves the game's WebSocket.</summary>
    [JSExport("start")]
    public static void Start(string origin)
    {
        var services = new Services().Add(new ServerAddress(origin));
        BrowserApp.Start(new AppRoot(), services, "#app");
    }
}
