using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using Jeopardy.Shared;
using NetWasm.UI.Reactive;

namespace Jeopardy.Client.Interop;

/// <summary>Player of the board's music and sound effects, which follow the game.</summary>
public sealed class BoardSounds : IDisposable
{
    private sealed record Sound(string FileName);

    private static readonly Sound Think = new("think");

    // 64 beats of think.mp3, from just before the first to just before the closing hits, so the beat carries on
    // across the loop. Another recording needs its own times.
    private const double ThinkLoopStartSeconds = 0.105;
    private const double ThinkLoopEndSeconds = 29.266;

    private static readonly Sound FirstPickRoll = new("rolling-starter");
    private static readonly Sound Intro = new("this-is-jeopardy");
    private static readonly Sound ClueChosen = new("choose-question");
    private static readonly Sound Buzz = new("buzz");
    private static readonly Sound Correct = new("correct");
    private static readonly Sound Incorrect = new("incorrect");
    private static readonly Sound NoAnswer = new("no-answer");
    private static readonly Sound DailyDouble = new("daily-double");
    private static readonly Sound Outro = new("outro");

    private static readonly IReadOnlyList<Sound> All =
        [Think, FirstPickRoll, Intro, ClueChosen, Buzz, Correct, Incorrect, NoAnswer, DailyDouble, Outro];

    private readonly JSObject sounds = SoundsJs.OpenSounds();
    private readonly Signal<bool> isBlocked = new(false);
    private GameView? last;

    public BoardSounds()
    {
        foreach (var sound in All) SoundsJs.Load(sounds, sound.FileName);
        SoundsJs.OnBlockedChange(sounds, blocked => isBlocked.Value = blocked);
    }

    /// <summary>Whether the browser is holding back sound until someone clicks the page.</summary>
    public IReadOnlySignal<bool> IsBlocked => isBlocked;

    public void Follow(GameView? game)
    {
        if (last is { } before && game is not null && before.Step != game.Step) PlayEffectFor(before, game);
        last = game;
        PlayMusicFor(game?.Phase);
    }

    public void Dispose() => SoundsJs.Dispose(sounds);

    private void PlayMusicFor(PhaseView? phase)
    {
        switch (phase)
        {
            case PhaseView.BuzzersOpen or PhaseView.FinalClue:
                SoundsJs.PlayMusic(sounds, Think.FileName, ThinkLoopStartSeconds, ThinkLoopEndSeconds);
                break;
            // The music picks up where it left off if buzzers open again.
            case PhaseView.Answering:
                SoundsJs.PauseMusic(sounds);
                break;
            default:
                SoundsJs.StopMusic(sounds);
                break;
        }
    }

    private void PlayEffectFor(GameView before, GameView after)
    {
        if (EffectFor(before, after) is { } effect)
        {
            SoundsJs.PlayEffect(sounds, effect.FileName);
        }
        else
        {
            SoundsJs.StopEffect(sounds);
        }
    }

    private static Sound? EffectFor(GameView before, GameView after) => (before.Phase, after.Phase) switch
    {
        (_, PhaseView.FirstPickDraw) => after.Teams.Count > 1 ? FirstPickRoll : null,
        (PhaseView.FirstPickDraw, PhaseView.Board) => Intro,
        (_, PhaseView.ClueSelected) => ClueChosen,
        (_, PhaseView.DailyDoubleWager) => DailyDouble,
        (PhaseView.BuzzersOpen, PhaseView.Answering) => Buzz,
        (PhaseView.BuzzersOpen, PhaseView.Revealed) => NoAnswer,
        (PhaseView.Answering or PhaseView.DailyDoubleAnswering, PhaseView.Revealed p) => p.Correct is null ? Incorrect : Correct,
        // Buzzers also open again after an accidental buzz which doesn't lock anybody out.
        (PhaseView.Answering a, PhaseView.BuzzersOpen b) => b.LockedOut.Count > a.LockedOut.Count ? Incorrect : null,
        (_, PhaseView.FinalVerdict p) => p.Result.Correct ? Correct : Incorrect,
        (_, PhaseView.GameOver) => Outro,
        _ => null,
    };
}
