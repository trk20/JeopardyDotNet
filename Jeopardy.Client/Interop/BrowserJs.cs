using System;
using System.Runtime.InteropServices.JavaScript;

namespace Jeopardy.Client.Interop;

internal static class BrowserJs
{
    private const string Module = "jeopardy.browser";

    [JSImport("openSocket", Module)]
    public static extern JSObject OpenSocket(string url, string protocol);

    [JSImport("onOpen", Module)]
    public static extern JSSubscription OnOpen(JSObject socket, Action handler);

    [JSImport("onMessage", Module)]
    public static extern JSSubscription OnMessage(JSObject socket, Action<byte[]> handler);

    [JSImport("onClose", Module)]
    public static extern JSSubscription OnClose(JSObject socket, Action handler);

    [JSImport("send", Module)]
    public static extern void Send(JSObject socket, byte[] data);

    [JSImport("close", Module)]
    public static extern void Close(JSObject socket);

    [JSImport("loadItem", Module)]
    public static extern string? LoadItem(string key);

    [JSImport("saveItem", Module)]
    public static extern void SaveItem(string key, string value);
}
