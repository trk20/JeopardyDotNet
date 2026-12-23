using System;
using System.Collections.Generic;
using System.Linq;
using Jeopardy.Client.Components;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static Jeopardy.Client.Views.GameParts;
using static Jeopardy.Client.Views.GameViewExtensions;
using static Jeopardy.Client.Views.Markup;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Pages;

public sealed class BoardPage : Component
{
    private enum TvScreen
    {
        Connecting,
        Lobby,
        Draw,
        Board,
        DailyDouble,
        Clue,
        FinalCategory,
        FinalClue,
        FinalJudging,
        GameOver,
    }

    private ServerAddress server = null!;
    private BoardSession session = null!;
    private BoardSounds sounds = null!;
    private Computed<TvScreen> screen = null!;

    protected override Node Build()
    {
        server = Inject<ServerAddress>();
        session = new BoardSession(server);
        OnCleanup(session.Dispose);
        sounds = new BoardSounds();
        OnCleanup(sounds.Dispose);
        _ = new Effect(() => sounds.Follow(Game));
        screen = new Computed<TvScreen>(() => ScreenFor(session.Snapshot.Value?.Game.Phase));

        return Div(Class("tv"),
            new LinkBanner { Status = new(() => session.Status.Value) },
            When(() => sounds.IsBlocked.Value && screen.Value is not TvScreen.Lobby, () => SoundPrompt("tv-sound-hint")),
            Main(Class("tv-main"), Switch(() => screen.Value, ScreenView)),
            When(() => sounds.IsBlocked.Value && screen.Value is TvScreen.Lobby, () => SoundPrompt("tv-sound-banner")),
            When(() => screen.Value is not (TvScreen.Connecting or TvScreen.Lobby or TvScreen.GameOver),
                () => Footer(Class("tv-footer"), new Scoreboard { Game = new(() => Game), Changes = new(() => session.ScoreChanges.Value) })));
    }

    private static Element SoundPrompt(string style) => P(Class(style), "Click anywhere to turn on sound");

    private static TvScreen ScreenFor(PhaseView? phase) => phase switch
    {
        null => TvScreen.Connecting,
        PhaseView.Lobby => TvScreen.Lobby,
        PhaseView.FirstPickDraw => TvScreen.Draw,
        PhaseView.Board or PhaseView.ClueSelected => TvScreen.Board,
        PhaseView.DailyDoubleWager => TvScreen.DailyDouble,
        PhaseView.FinalCategory or PhaseView.FinalWagering => TvScreen.FinalCategory,
        PhaseView.FinalClue => TvScreen.FinalClue,
        PhaseView.FinalJudging or PhaseView.FinalVerdict => TvScreen.FinalJudging,
        PhaseView.GameOver => TvScreen.GameOver,
        _ => TvScreen.Clue,
    };

    private Node ScreenView(TvScreen shown) => shown switch
    {
        TvScreen.Connecting => P(Class("tv-message muted"), "Connecting…"),
        TvScreen.Lobby => LobbyScreen(),
        TvScreen.Draw => new FirstPickReel { Game = new(() => Game), Spin = new(() => Game?.Step != session.FirstStep) }.Render(),
        TvScreen.Board => BoardScreen(),
        TvScreen.DailyDouble => DailyDoubleScreen(),
        TvScreen.Clue => ClueScreen(),
        TvScreen.FinalCategory => FinalCategoryScreen(),
        TvScreen.FinalClue => FinalClueScreen(),
        TvScreen.FinalJudging => FinalJudgingScreen(),
        TvScreen.GameOver => GameOverScreen(),
        _ => throw new ArgumentOutOfRangeException(nameof(shown), shown, null),
    };

    private GameView? Game => session.Snapshot.Value?.Game;

    private ClueInfo? Clue => Phases.Clue(Game?.Phase);

    private string Unassigned =>
        Game is { Unassigned.Count: > 0 } game ? "Not on a team yet: " + string.Join(", ", game.Unassigned.Select(p => p.Name)) : "";

    private Element LobbyScreen() =>
        Div(Class("tv-lobby"),
            H1(Class("wordmark"), "Jeopardy!"),
            Div(Class("tv-join"),
                Img(Class("join-code"), Src("/join-code.svg"), Alt("QR code that opens the game on a phone")),
                Div(Class("tv-join-text"),
                    P(Class("join-call"), "Scan to join!"),
                    P(Class("label"), "Or go to"),
                    P(Class("join-url"), server.JoinAddress),
                    P(Class("label muted"), Text(() => "Board: " + (Game?.BoardTitle ?? ""))))),
            Div(Class("tv-teams"), EachInPlace(() => Game?.Teams ?? [], t => t.Id, LobbyTeam)),
            P(Class("tv-unassigned"), Text(() => Unassigned)));

    private static Element LobbyTeam(Func<TeamView> team) =>
        Div(Classes(() => "tv-team", () => TeamColours.ClassOf(team().Colour)),
            H3(Class("tv-team-name"), Text(() => team().Name)),
            P(Class("tv-team-members"), Text(() => string.Join(" · ", team().Members.Select(m => m.Name)))));

    private Element BoardScreen() =>
        Div(Class("tv-board"),
            new ClueGrid { Grid = new(() => Game?.Grid), Selected = new(() => Clue?.Ref) },
            Div(Class("tv-board-overlay"),
                When(() => Game?.Phase is PhaseView.ClueSelected, () => Div(Class("selected-card tv-selected"),
                    P(Class("selected-category"), Text(() => Clue?.Category ?? "")),
                    P(Class("selected-value"), Text(() => Dollars(Clue?.Value ?? 0)))))));

    private Element DailyDoubleScreen() =>
        Div(Class("tv-splash dd"),
            P(Class("splash-title"), "Daily Double"),
            P(Class("splash-sub"), Text(() => Clue?.Category ?? "")),
            P(Class("splash-note"), Text(() => (Game?.Phase is PhaseView.DailyDoubleWager dd ? Game.TeamName(dd.Team) : "") + " is wagering…")));

    private string ClueStatusClass => Game?.Phase switch
    {
        PhaseView.BuzzersOpen => "open",
        PhaseView.Revealed { Correct: not null } => "correct",
        PhaseView.Revealed => "wrong",
        _ => "",
    };

    private Element ClueScreen() =>
        Div(Class("tv-clue"),
            P(Class("tv-clue-meta"), Text(() => (Clue?.Category ?? "") + " · " + Phases.ClueValue(Game?.Phase))),
            ClueText(),
            P(Classes(() => "tv-clue-status", () => ClueStatusClass), StatusText(() => Game, () => Game is null ? StatusLine.Empty : Phases.ClueStatus(Game))),
            When(() => Game?.Phase is PhaseView.Revealed,
                () => CorrectResponse(() => (Game?.Phase as PhaseView.Revealed)?.Answer ?? "")));

    private Element ClueText() =>
        P(Class("tv-clue-text"), Style(() => $"--length: {Phases.Prompt(Game?.Phase).Length}"), Text(() => Phases.Prompt(Game?.Phase)));

    private string FinalCategory => Game?.Phase switch
    {
        PhaseView.FinalCategory p => p.Category,
        PhaseView.FinalWagering p => p.Category,
        PhaseView.FinalClue p => p.Category,
        _ => "",
    };

    private Element FinalCategoryScreen() =>
        Div(Class("tv-splash"),
            P(Class("splash-kicker"), "Final Jeopardy!"),
            P(Class("final-category"), Text(() => FinalCategory)));

    private Element FinalClueScreen() =>
        Div(Class("tv-clue"),
            P(Class("tv-clue-meta"), Text(() => "Final Jeopardy! · " + FinalCategory)),
            ClueText());

    private FinalResultView? Verdict => (Game?.Phase as PhaseView.FinalVerdict)?.Result;

    private FinalResponseView? ShownResponse =>
        Verdict is { } verdict ? new(verdict.Team, verdict.Answer) : (Game?.Phase as PhaseView.FinalJudging)?.Current;

    private static string VerdictClass(FinalResultView result) => result.Correct ? "correct" : "wrong";

    private static string WagerOutcome(FinalResultView result) => SignedDollars(result.Correct ? result.Wager : -result.Wager);

    private IReadOnlyList<FinalResultView> EarlierVerdicts =>
        Phases.FinalResults(Game?.Phase).Where(r => r.Team != ShownResponse?.Team).ToList();

    private static string ResponseText(string? answer) => string.IsNullOrWhiteSpace(answer) ? "(no answer)" : answer;

    private Element FinalJudgingScreen() =>
        Div(Class("tv-final"),
            P(Class("tv-clue-meta"), "Final Jeopardy!"),
            P(Class("tv-final-prompt"), Text(() => Phases.Prompt(Game?.Phase))),
            Div(Classes(() => "tv-response", () => Game?.TeamColour(ShownResponse?.Team), () => Verdict is { } v ? VerdictClass(v) : null),
                P(Class("tv-response-team"), Text(() => Game?.TeamName(ShownResponse?.Team) ?? "")),
                P(Classes(() => "tv-response-answer", () => LengthClass(ResponseText(ShownResponse?.Answer), 24, 70)),
                    Text(() => ResponseText(ShownResponse?.Answer))),
                When(() => Verdict is not null, () => P(Class("tv-response-verdict"),
                    Text(() => Verdict is { } v ? (v.Correct ? "Correct! " : "Incorrect ") + WagerOutcome(v) : "")))),
            Ul(Class("tv-judged"), EachInPlace(() => EarlierVerdicts, r => r.Team, JudgedRow)));

    private Element JudgedRow(Func<FinalResultView> result) =>
        Li(Classes(() => "tv-judged-row", () => Game?.TeamColour(result().Team), () => VerdictClass(result())),
            Span(Class("tv-judged-team"), Text(() => Game?.TeamName(result().Team) ?? "")),
            Span(Class("tv-judged-answer"), Text(() => ResponseText(result().Answer))),
            Span(Class("tv-judged-wager"), Text(() => WagerOutcome(result()))));

    private string WinnerLine => Game?.WinnerLine() ?? "";

    private Element GameOverScreen() =>
        Div(Class("tv-gameover"),
            P(Classes(() => "splash-title", () => LengthClass(WinnerLine, 22, 44)), Text(() => WinnerLine)),
            new FinalStandings { Game = new(() => Game) });
}
