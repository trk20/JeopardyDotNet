using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jeopardy.Client.Interop;
using Jeopardy.Client.Sessions;
using Jeopardy.Client.Views;
using Jeopardy.Shared;
using NetWasm.UI;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Pages;

public enum PlayerScreen
{
    Connecting,
    Join,
    Teams,
    Draw,
    Choosing,
    Selected,
    Buzzer,
    DailyDoubleWager,
    Clue,
    FinalCategory,
    FinalWager,
    FinalAnswer,
    Results,
    GameOver,
}

public enum BuzzerState
{
    Waiting,
    Open,
    Penalised,
    LockedOut,
    YouAnswering,
    TeamAnswering,
    OtherAnswering,
}

public sealed partial class PlayerPage
{
    private PlayerSession session = null!;
    private Computed<PlayerScreen> screen = null!;
    private Computed<BuzzerState> buzzer = null!;
    private readonly Signal<string> nameText = new("");
    private readonly Signal<string> teamText = new("");
    private readonly Signal<string> wagerText = new("");
    private readonly Signal<string> answerText = new("");
    private readonly Signal<bool> penalised = new(false);
    private readonly Signal<TeamColour?> chosenColour = new(null);
    private TeamId? shownTeam;
    private PlayerScreen? shownScreen;
    private bool shownAsLeader;

    private void Start(ServerAddress server)
    {
        session = new PlayerSession(server);
        OnCleanup(session.Dispose);
        screen = new Computed<PlayerScreen>(() => ScreenFor(session.Snapshot.Value));
        buzzer = new Computed<BuzzerState>(() => BuzzerFor(Game, You, penalised.Value));
        _ = new Effect(() => ResetFormsOnChange(You?.Team, screen.Value, You?.IsLeader == true));
        _ = new Effect(() => EndPenaltyOffTheBuzzer(screen.Value));
    }

    // The timer that ends an early press's lockout stops with the buzzer screen, so a press just before the screen
    // changed would otherwise lock the buzzer for the rest of the game.
    private void EndPenaltyOffTheBuzzer(PlayerScreen current)
    {
        if (current != PlayerScreen.Buzzer) penalised.Value = false;
    }

    // A new team's name is done with once the player is on a team. A wager or answer typed on one screen mustn't carry
    // over to the next, as from a Daily Double to Final Jeopardy or from one game to the next. A leader who arrives
    // mid-screen starts from the team's answer, so that "Change answer" doesn't send an empty one.
    private void ResetFormsOnChange(TeamId? team, PlayerScreen current, bool isLeader)
    {
        if (team != shownTeam)
        {
            teamText.Value = "";
            chosenColour.Value = null;
        }

        if (current != shownScreen || isLeader != shownAsLeader)
        {
            wagerText.Value = "";
            answerText.Value = session.Snapshot.Peek()?.You?.Answer ?? "";
        }

        shownTeam = team;
        shownScreen = current;
        shownAsLeader = isLeader;
    }

    private bool IsOffline => session.Status.Value != LinkStatus.Open;

    private GameView? Game => session.Snapshot.Value?.Game;

    private PlayerSeat? You => session.Snapshot.Value?.You;

    private TeamView? MyTeam => Game?.FindTeam(You?.Team);

    private bool InControl => You?.Team is { } team && Game?.Control == team;

    private static PlayerScreen ScreenFor(ServerMessage.PlayerSnapshot? snapshot) => snapshot switch
    {
        null => PlayerScreen.Connecting,
        { You: null } => PlayerScreen.Join,
        { You.Team: null, Game.Phase: PhaseView.GameOver } => PlayerScreen.GameOver,
        { You.Team: null, Game.Phase: PhaseView.FinalJudging or PhaseView.FinalVerdict } => PlayerScreen.Results,
        { You.Team: null } or { Game.Phase: PhaseView.Lobby } => PlayerScreen.Teams,
        _ => snapshot.Game.Phase switch
        {
            PhaseView.FirstPickDraw => PlayerScreen.Draw,
            PhaseView.Board => PlayerScreen.Choosing,
            PhaseView.ClueSelected => PlayerScreen.Selected,
            PhaseView.Reading or PhaseView.BuzzersOpen or PhaseView.Answering => PlayerScreen.Buzzer,
            PhaseView.DailyDoubleWager => PlayerScreen.DailyDoubleWager,
            PhaseView.DailyDoubleAnswering or PhaseView.Revealed => PlayerScreen.Clue,
            PhaseView.FinalCategory => PlayerScreen.FinalCategory,
            PhaseView.FinalWagering => PlayerScreen.FinalWager,
            PhaseView.FinalClue => PlayerScreen.FinalAnswer,
            PhaseView.GameOver => PlayerScreen.GameOver,
            _ => PlayerScreen.Results,
        },
    };

    private static BuzzerState BuzzerFor(GameView? game, PlayerSeat? you, bool penalised)
    {
        if (game is null || you?.Team is not { } team) return BuzzerState.Waiting;
        if (game.Phase is PhaseView.Answering answering)
        {
            if (answering.Player == you.Id) return BuzzerState.YouAnswering;
            if (answering.Team == team) return BuzzerState.TeamAnswering;
        }

        if (Phases.LockedOut(game.Phase).Contains(team)) return BuzzerState.LockedOut;
        if (penalised) return BuzzerState.Penalised;
        if (game.Phase is PhaseView.Answering) return BuzzerState.OtherAnswering;
        return game.Phase is PhaseView.BuzzersOpen ? BuzzerState.Open : BuzzerState.Waiting;
    }

    private string BuzzerLabel => buzzer.Value switch
    {
        BuzzerState.Open => "Buzz!",
        BuzzerState.Penalised => "Too early!",
        BuzzerState.LockedOut => "Locked out",
        BuzzerState.YouAnswering => "You buzzed in!",
        BuzzerState.TeamAnswering => "Your team buzzed in!",
        BuzzerState.OtherAnswering => AnsweringTeamName + " buzzed in",
        _ => "Wait…",
    };

    private string BuzzerStatus => buzzer.Value switch
    {
        BuzzerState.Open => "Buzz in if ready to answer.",
        BuzzerState.Penalised when Game?.Phase is PhaseView.Answering =>
            "Buzzers open again only if " + AnsweringTeamName + " gets it wrong.",
        BuzzerState.Penalised => "Wait for the host to open buzzers.",
        BuzzerState.LockedOut => "Your team already answered this clue.",
        BuzzerState.YouAnswering => "Give your answer to the host.",
        BuzzerState.TeamAnswering => AnsweringPlayerName + " is answering for your team.",
        BuzzerState.OtherAnswering => "Waiting for " + GameViewExtensions.Possessive(AnsweringPlayerName) + " answer…",
        _ => "Wait for the host to finish reading the clue.",
    };

    private string AnsweringTeamName => Game?.Phase is PhaseView.Answering a ? Game.TeamName(a.Team) : "";

    private string AnsweringPlayerName => Game?.Phase is PhaseView.Answering a ? Game.PlayerName(a.Player) : "";

    private const int EarlyBuzzLockoutMs = 250;

    /// <summary>
    /// Buzz in. A press before buzzers are open is still sent, because the server enforces the same lockout, and the
    /// button shows the lockout meanwhile.
    /// </summary>
    private void Press()
    {
        var state = buzzer.Peek();
        if (state is BuzzerState.LockedOut or BuzzerState.YouAnswering or BuzzerState.TeamAnswering or BuzzerState.Penalised) return;
        session.Send(new PlayerCommand.Buzz());
        if (state == BuzzerState.Open) return;
        penalised.Value = true;
        After(EarlyBuzzLockoutMs, () => penalised.Value = false);
    }

    private void Join() => session.Send(new PlayerCommand.JoinGame(nameText.Peek()));

    private ScoreChange? MyScoreChange => You?.Team is { } team ? session.ScoreChanges.Value.GetValueOrDefault(team) : null;

    private bool CanRecolour => IsLobby && You?.IsLeader == true && MyTeam is not null;

    private IReadOnlyCollection<TeamColour> TeamColoursInUse => Game?.Teams.Select(t => t.Colour).ToList() ?? [];

    private IReadOnlyCollection<TeamColour> OtherTeamColours =>
        Game?.Teams.Where(t => t.Id != You?.Team).Select(t => t.Colour).ToList() ?? [];

    /// <summary>
    /// Colour for a new team: the one the player tapped, or else a suggestion from the name. It's null when the tapped
    /// colour has since been taken, so that the player picks again instead of getting another without noticing.
    /// </summary>
    private TeamColour? NewTeamColour => chosenColour.Value is { } chosen
        ? TeamColoursInUse.Contains(chosen) ? null : chosen
        : TeamColours.Suggest(teamText.Value, TeamColoursInUse);

    private string NewTeamNote =>
        TeamColoursInUse.Count == TeamColours.All.Count ? "Every colour is taken, so join a team above."
        : NewTeamColour is null ? "Someone just took that colour. Pick another."
        : "";

    private void ChooseNewTeamColour(TeamColour colour) => chosenColour.Value = colour;

    private void ChangeTeamColour(TeamColour colour) => session.Send(new PlayerCommand.ChangeTeamColour(colour));

    private void CreateTeam()
    {
        if (NewTeamColour is { } colour) session.Send(new PlayerCommand.CreateTeam(teamText.Peek(), colour));
    }

    private void JoinTeam(TeamId team) => session.Send(new PlayerCommand.JoinTeam(team));

    private void PickClue(ClueRef clue) => session.Send(new PlayerCommand.SelectClue(clue));

    // The browser checks the field against its range before the form submits, and the number may come as "1e2".
    private void SubmitWager()
    {
        if (decimal.TryParse(wagerText.Peek().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var amount)
            && amount == decimal.Truncate(amount) && amount is >= 0 and <= int.MaxValue)
        {
            session.Send(new PlayerCommand.SubmitWager((int)amount));
        }
    }

    private void SubmitAnswer() => session.Send(new PlayerCommand.SubmitAnswer(answerText.Peek()));

    private string ControlTeamName => Game?.TeamName(Game.Control) ?? "";
}
