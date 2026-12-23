using System;
using System.Runtime.InteropServices.JavaScript;

namespace Jeopardy.Client.Interop;

internal static class SoundsJs
{
    private const string Module = "jeopardy.sounds";

    [JSImport("openSounds", Module)]
    public static extern JSObject OpenSounds();

    [JSImport("load", Module)]
    public static extern void Load(JSObject sounds, string name);

    [JSImport("playMusic", Module)]
    public static extern void PlayMusic(JSObject sounds, string name, double loopStartSeconds, double loopEndSeconds);

    [JSImport("pauseMusic", Module)]
    public static extern void PauseMusic(JSObject sounds);

    [JSImport("stopMusic", Module)]
    public static extern void StopMusic(JSObject sounds);

    [JSImport("playEffect", Module)]
    public static extern void PlayEffect(JSObject sounds, string name);

    [JSImport("stopEffect", Module)]
    public static extern void StopEffect(JSObject sounds);

    [JSImport("onBlockedChange", Module)]
    public static extern void OnBlockedChange(JSObject sounds, Action<bool> handler);

    [JSImport("dispose", Module)]
    public static extern void Dispose(JSObject sounds);
}
