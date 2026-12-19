using System;
using System.Globalization;
using System.Linq;
using Jeopardy.Client.Components;
using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using static Jeopardy.Client.Views.GameParts;
using static Jeopardy.Client.Views.GameViewExtensions;
using static Jeopardy.Client.Views.Markup;
using static Jeopardy.Client.Views.StatusLine;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Pages;

public sealed partial class PlayerPage : Component
{
    protected override Node Build()
    {
        Start(Inject<ServerAddress>());

        return Div(Classes(() => "phone", () => IsOffline ? "offline" : null),
            new LinkBanner { Status = new(() => session.Status.Value) },
            When(() => You is not null, PlayerHeader),
            Main(Class("phone-main"), Switch(() => screen.Value, ScreenView)),
            new NoticeToast { Current = new(() => session.Notice.Value) });
    }

    private Node ScreenView(PlayerScreen shown) => shown switch
    {
        PlayerScreen.Connecting => ScreenNote(() => "Connecting…"),
        PlayerScreen.Join => JoinScreen(),
        PlayerScreen.Teams => TeamsScreen(),
        PlayerScreen.Draw => new FirstPickReel { Game = new(() => Game), Spin = new(() => Game?.Step != session.FirstStep) }.Render(),
        PlayerScreen.Choosing => ChoosingScreen(),
        PlayerScreen.Selected => SelectedScreen(),
        PlayerScreen.Buzzer => BuzzerScreen(),
        PlayerScreen.DailyDoubleWager => DailyDoubleWagerScreen(),
        PlayerScreen.Clue => ClueScreen(),
        PlayerScreen.FinalCategory => FinalCategoryScreen(),
        PlayerScreen.FinalWager => FinalWagerScreen(),
        PlayerScreen.FinalAnswer => FinalAnswerScreen(),
        PlayerScreen.GameOver => GameOverScreen(),
        PlayerScreen.Results => ResultsScreen(),
        _ => throw new ArgumentOutOfRangeException(nameof(shown), shown, null),
    };

    private bool IsLeader => You?.IsLeader == true;

    private int WagerLimit => You?.WagerLimit ?? 0;

    private ClueInfo? Clue => Phases.Clue(Game?.Phase);

    private string MyColour => Game?.TeamColour(You?.Team) ?? "";

    private Element PlayerHeader() =>
        Header(Classes(() => "phone-header", () => MyColour),
            Div(Class("me"),
                Span(Class("me-name"), Text(() => You?.Name ?? "")),
                Span(Class("me-team"), Text(() => (MyTeam?.Name ?? "No team yet") + (IsLeader ? " · leader" : "")))),
            When(() => MyTeam is not null,
                () => ScoreScreen(() => MyTeam?.Score ?? 0, "score-small", () => MyScoreChange)));

    private Element JoinScreen() =>
        Form(Class("screen"), Submit(Join),
            Div(Class("screen-fill"), H1(Class("wordmark"), "Jeopardy!")),
            Div(Class("screen-foot"),
                TextField(nameText, "Your name", maxLength: 24),
                Button(Class("btn btn-primary btn-big"), Type("submit"), "Join the game")));

    private bool IsLobby => Game?.Phase is PhaseView.Lobby;

    private string TeamsHeading =>
        !IsLobby ? "The game has started. Pick a team to play"
        : MyTeam is null ? "Join a team"
        : Game?.Teams.Count > 1 ? "Your team. Tap another to switch"
        : "Your team";

    private Element TeamsScreen() =>
        Div(Class("screen"),
            P(Class("label"), Text(() => TeamsHeading)),
            Div(Class("team-list"), EachInPlace(() => Game?.Teams ?? [], t => t.Id, TeamOption)),
            Div(Class("screen-foot"),
                When(() => CanRecolour, () => Div(Class("team-form"),
                    P(Class("label"), "Your team's colour"),
                    new ColourSwatches { Selected = new(() => MyTeam?.Colour), Taken = new(() => OtherTeamColours), OnChoose = ChangeTeamColour })),
                When(() => IsLobby, NewTeamForm),
                ScreenNote(() => IsLobby ? "Waiting for the host to start…" : "")));

    private Element TeamOption(Func<TeamView> team) =>
        Button(Type("button"),
            Classes(() => "team-option", () => TeamColours.ClassOf(team().Colour), () => team().Id == You?.Team ? "mine" : null),
            OnClick(() => JoinTeam(team().Id)),
            Span(Class("team-option-name"), Text(() => team().Name)),
            Span(Class("team-option-members"), Text(() => MemberNames(team()))));

    private static string MemberNames(TeamView team) =>
        string.Join(", ", team.Members.Select(m => m.Id == team.Leader ? m.Name + " (leader)" : m.Name));

    private Element NewTeamForm() =>
        Form(Class("team-form"), Submit(CreateTeam),
            P(Class("label"), "Or start a new team"),
            TextField(teamText, "Team name", maxLength: 24),
            new ColourSwatches { Selected = new(() => NewTeamColour), Taken = new(() => TeamColoursInUse), OnChoose = ChooseNewTeamColour },
            Button(Class("btn btn-primary"), Type("submit"), Disabled(() => NewTeamColour is null), "Create team"),
            P(Class("form-note"), Text(() => NewTeamNote)));

    private Element ChoosingScreen() =>
        Div(Class("screen"),
            P(Class("screen-title"), Text(() => InControl ? "Your team picks!" : ControlTeamName + " is picking")),
            new ClueGrid { Grid = new(() => Game?.Grid), Selectable = new(() => InControl), OnPick = PickClue });

    private string SelectedByText => Game?.Phase switch
    {
        PhaseView.ClueSelected { SelectedBy: { } player } when player == You?.Id => "You picked this clue for " + ControlTeamName,
        PhaseView.ClueSelected { SelectedBy: { } player } => Game.PlayerName(player) + " picked this clue for " + ControlTeamName,
        PhaseView.ClueSelected => "The host picked this clue for " + ControlTeamName,
        _ => "",
    };

    private Element SelectedScreen() =>
        Div(Class("screen"),
            Div(Class("selected-card"),
                P(Class("selected-category"), Text(() => Clue?.Category ?? "")),
                P(Class("selected-value"), Text(() => Dollars(Clue?.Value ?? 0)))),
            ScreenNote(() => SelectedByText));

    private Element BuzzerScreen() =>
        Div(Class("screen"),
            ClueMeta(() => (Clue?.Category ?? "") + " · " + Dollars(Clue?.Value ?? 0)),
            CluePrompt(() => Game?.Phase),
            Button(Type("button"),
                Classes(() => "buzzer", () => "buzzer-" + buzzer.Value.ToString().ToLowerInvariant(), () => MyColour),
                On("pointerdown", Press),
                Text(() => BuzzerLabel)),
            P(Class("buzzer-status"), Text(() => BuzzerStatus)));

    private string DailyDoubleWaitText =>
        Game?.Phase is PhaseView.DailyDoubleWager dd && dd.Team == You?.Team
            ? "Your team leader places the wager."
            : (Game?.Phase is PhaseView.DailyDoubleWager d ? Game.TeamName(d.Team) : "") + " is wagering…";

    private Element DailyDoubleWagerScreen() =>
        Div(Class("screen"),
            ClueMeta(() => Clue?.Category ?? ""),
            P(Class("badge-big burst"), "Daily Double"),
            When(() => You is { IsLeader: true, WagerLimit: not null },
                () => WagerForm(() => "Lock in wager"),
                () => ScreenNote(() => DailyDoubleWaitText)));

    private Element WagerForm(Func<string> submitLabel) =>
        Form(Class("screen-foot"), Submit(SubmitWager),
            Label(Class("label center"), Text(() => "Wager from $0 to " + Dollars(WagerLimit))),
            NumberField(wagerText, Class("field field-big"), Attr("min", "0"), Attr("max", () => WagerLimit.ToString(CultureInfo.InvariantCulture)),
                Attr("required", ""), Placeholder("$")),
            Button(Class("btn btn-primary btn-big"), Type("submit"), Text(submitLabel)));

    // Another team's result (or nobody's) isn't coloured as a win or a loss.
    private string ClueStatusClass => Game?.Phase switch
    {
        PhaseView.Revealed { Correct: { } c } when c.Team == You?.Team => "correct",
        PhaseView.Revealed { DailyDouble: { } dd } when dd.Team == You?.Team => "wrong",
        PhaseView.Revealed => "neutral",
        _ => "",
    };

    private StatusLine ClueStatus => Game?.Phase switch
    {
        null => StatusLine.Empty,
        PhaseView.Revealed { Correct.Player: { } player } when player == You?.Id => Line(Words("You answered correctly!")),
        PhaseView.Revealed { DailyDouble: { } dd, Correct: not null } when dd.Team == You?.Team =>
            Line(Words("Your team won " + Dollars(dd.Amount) + "!")),
        PhaseView.Revealed { DailyDouble: { } dd } when dd.Team == You?.Team => Line(Words("Your team lost " + Dollars(dd.Amount))),
        PhaseView.Revealed { Correct: { Player: { } player } c } when c.Team == You?.Team =>
            Line(Player(player), Words(" answered correctly for your team!")),
        _ => Phases.ClueStatus(Game),
    };

    private Element ClueScreen() =>
        Div(Class("screen"),
            ClueMeta(() => (Clue?.Category ?? "") + " · " + Phases.ClueValue(Game?.Phase)),
            CluePrompt(() => Game?.Phase),
            When(() => !ClueStatus.IsEmpty,
                () => P(Classes(() => "clue-status", () => ClueStatusClass), StatusText(() => Game, () => ClueStatus))),
            When(() => Game?.Phase is PhaseView.Revealed,
                () => CorrectResponse(() => (Game?.Phase as PhaseView.Revealed)?.Answer ?? "")),
            When(() => Game?.Phase is PhaseView.DailyDoubleAnswering dd && dd.Team == You?.Team,
                () => ScreenNote(() => "Give your team's answer to the host.")));

    private string FinalCategory => Game?.Phase switch
    {
        PhaseView.FinalCategory p => p.Category,
        PhaseView.FinalWagering p => p.Category,
        PhaseView.FinalClue p => p.Category,
        _ => "",
    };

    private Element FinalCategoryScreen() =>
        Div(Class("screen"),
            FinalBadge(),
            P(Class("final-category"), Text(() => FinalCategory)),
            ScreenNote(() => "Wagers open next."));

    private string FinalWagerNote => You switch
    {
        { Wager: { } wager } => "Your team's wager: " + Dollars(wager),
        { IsLeader: true } => "Only your team and the host see the wager.",
        _ => "Your team leader places the wager.",
    };

    private Element FinalWagerScreen() =>
        Div(Class("screen"),
            FinalBadge(),
            P(Class("final-category"), Text(() => FinalCategory)),
            When(() => IsLeader, () => WagerForm(() => You?.Wager is null ? "Lock in wager" : "Change wager")),
            ScreenNote(() => FinalWagerNote),
            When(() => IsLeader && WagerLimit > (MyTeam?.Score ?? 0),
                () => P(Class("form-note"), Text(() => "Every team can wager up to " + Dollars(WagerLimit) + ", even with a lower score."))));

    private string FinalAnswerNote => You switch
    {
        { Answer: { } answer } => "Your team's answer: " + answer,
        { IsLeader: true } => "Only your team and the host see the answer until it's revealed.",
        _ => "Your team leader submits the answer.",
    };

    private Element FinalAnswerScreen() =>
        Div(Class("screen"),
            ClueMeta(() => "Final Jeopardy! · " + FinalCategory),
            CluePrompt(() => Game?.Phase),
            When(() => IsLeader, () => Form(Class("screen-foot"), Submit(SubmitAnswer),
                TextField(answerText, "What is…?", maxLength: 200, extraClass: "field-answer"),
                Button(Class("btn btn-primary btn-big"), Type("submit"),
                    Text(() => You?.Answer is null ? "Submit answer" : "Change answer")))),
            ScreenNote(() => FinalAnswerNote),
            When(() => You?.Wager is not null, () => ScreenNote(() => "Your team's wager: " + Dollars(You?.Wager ?? 0))));

    private string WinnerLine => Game?.WinnerLine() ?? "";

    private Element GameOverScreen() =>
        Div(Class("screen"),
            P(Classes(() => "splash-title", () => LengthClass(WinnerLine, 14, 30)), Text(() => WinnerLine)),
            new FinalStandings { Game = new(() => Game), Highlight = new(() => You?.Team) });

    private Element ResultsScreen() =>
        Div(Class("screen"),
            P(Class("final-category winner-line"), "Final Jeopardy!"),
            P(Class("label"), "Scores so far"),
            Ol(Class("standings"), EachInPlace(() => Game?.Placings() ?? [], p => p.Team.Id, Standing)));

    private Element Standing(Func<Placing> placing) =>
        Li(Classes(() => "standing", () => TeamColours.ClassOf(placing().Team.Colour), () => placing().Team.Id == You?.Team ? "mine" : null),
            Span(Classes(() => "standing-place", () => placing().Place == 1 ? "first" : null), Text(() => placing().Place)),
            Span(Class("standing-name"), Text(() => placing().Team.Name)),
            ScoreScreen(() => placing().Team.Score, "score-small"));
}
