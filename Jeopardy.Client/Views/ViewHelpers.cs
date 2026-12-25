using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jeopardy.Shared;
using static Jeopardy.Client.Views.StatusLine;

namespace Jeopardy.Client.Views;

public static class GameViewExtensions
{
    public static TeamView? FindTeam(this GameView game, TeamId? team) =>
        team is null ? null : game.Teams.FirstOrDefault(t => t.Id == team);

    public static string TeamName(this GameView game, TeamId? team) => game.FindTeam(team)?.Name ?? "";

    public static string TeamColour(this GameView game, TeamId? team) =>
        game.FindTeam(team) is { } found ? TeamColours.ClassOf(found.Colour) : "";

    public static string PlayerName(this GameView game, PlayerId player) =>
        game.Teams.SelectMany(t => t.Members).Concat(game.Unassigned).FirstOrDefault(p => p.Id == player)?.Name ?? "";

    public static string Dollars(int value) => (value < 0 ? Minus + "$" : "$") + Magnitude(value);

    public static IReadOnlyList<TeamView> Standings(this GameView game) => game.Teams.OrderByDescending(t => t.Score).ToList();

    public static string WinnerLine(this GameView game)
    {
        var standings = game.Standings();
        if (standings.Count == 0) return "Game over";
        var top = standings.TakeWhile(t => t.Score == standings[0].Score).Select(t => t.Name).ToList();
        return top.Count switch
        {
            1 => top[0] + " wins!",
            <= 3 => string.Join(", ", top.Take(top.Count - 1)) + " and " + top[^1] + " tie!",
            _ => top.Count + "-way tie!",
        };
    }

    public static string NegativeScoreClass(int score) => score < 0 ? "negative" : "";

    public static string SignedDollars(int value) => (value switch { < 0 => Minus + "$", 0 => "$", _ => Plus + "$" }) + Magnitude(value);

    // Line shouldn't break between the sign and the following "$".
    private const string Minus = "-\u2060";
    private const string Plus = "+\u2060";

    /// <summary>Returns the name with an apostrophe for possession: "Red's", but "Owls'".</summary>
    public static string Possessive(string name) => name + (name.EndsWith('s') || name.EndsWith('S') ? "'" : "'s");

    // Widened first, because the magnitude of int.MinValue doesn't fit in an int.
    private static string Magnitude(int value) => Math.Abs((long)value).ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Returns "long" or "very-long" for text that needs smaller type to fit. Empty otherwise.</summary>
    public static string LengthClass(string text, int longFrom, int veryLongFrom) =>
        text.Length >= veryLongFrom ? "very-long" : text.Length >= longFrom ? "long" : "";

    /// <summary>Returns the count with the noun after it, adding "s" for any count but one.</summary>
    public static string Count(int count, string singular) => count + " " + singular + (count == 1 ? "" : "s");

    /// <summary>Returns the text as a sentence, with a full stop unless it already ends with punctuation.</summary>
    public static string Sentence(string text) => text.Length > 0 && char.IsPunctuation(text[^1]) ? text : text + ".";

    /// <summary>Returns the teams by score with their places. Tied teams share a place, and the next place skips past them.</summary>
    public static IReadOnlyList<Placing> Placings(this GameView game)
    {
        var standings = game.Standings();
        return [.. standings.Select(t => new Placing(standings.Count(other => other.Score > t.Score) + 1, t))];
    }
}

public sealed record Placing(int Place, TeamView Team);

public static class TeamColours
{
    public static readonly IReadOnlyList<TeamColour> All =
        [TeamColour.Red, TeamColour.Blue, TeamColour.Green, TeamColour.Orange, TeamColour.Purple, TeamColour.Pink, TeamColour.Teal];

    // Spelled out instead of using ToString, because the app is built without type names.
    public static string NameOf(TeamColour colour) => colour switch
    {
        TeamColour.Red => "red",
        TeamColour.Blue => "blue",
        TeamColour.Green => "green",
        TeamColour.Orange => "orange",
        TeamColour.Purple => "purple",
        TeamColour.Pink => "pink",
        TeamColour.Teal => "teal",
        _ => "",
    };

    public static string ClassOf(TeamColour colour) => "team-" + NameOf(colour);

    /// <summary>Returns the first free colour normally, or the first free colour mentioned in the team's name if any.</summary>
    public static TeamColour? Suggest(string teamName, IReadOnlyCollection<TeamColour> taken)
    {
        var words = teamName.ToLowerInvariant().Split(' ', '-', '_', '.', ',', '!', '\'', '&');
        var free = All.Where(c => !taken.Contains(c)).ToList();
        foreach (var colour in free)
        {
            if (words.Contains(NameOf(colour))) return colour;
        }

        return free.Count > 0 ? free[0] : null;
    }
}

/// <summary>
/// Change in a team's score, numbered so that two equal changes in a row still count as different. 
/// Time in Unix milliseconds.
/// </summary>
public sealed record ScoreChange(int Delta, int Number, long At);

public static class ScoreChanges
{
    /// <summary>
    /// Returns how much each team's score moved between two snapshots, for the teams whose score moved. 
    /// Scores reset in a new game aren't counted.
    /// </summary>
    public static IReadOnlyList<(TeamId Team, int Delta)> Between(GameView? before, GameView after) =>
        before is null || (before.Phase, after.Phase) is (PhaseView.GameOver, PhaseView.Lobby)
            ? []
            : after.Teams
                .Select(t => (t.Id, Delta: t.Score - (before.FindTeam(t.Id)?.Score ?? t.Score)))
                .Where(c => c.Delta != 0)
                .ToList();
}

/// <summary>Piece of a status line. Each name is a piece of its own, so it can be shown the way that kind of name is shown elsewhere.</summary>
public abstract record LinePart
{
    public sealed record Words(string Text) : LinePart;

    public sealed record PlayerName(PlayerId Player) : LinePart;

    public sealed record TeamName(TeamId Team) : LinePart;
}

/// <summary>Line of text that says what's happening, with the players and teams it names kept apart from its words.</summary>
public sealed record StatusLine(IReadOnlyList<LinePart> Parts)
{
    public static readonly StatusLine Empty = new([]);

    public static StatusLine Line(params LinePart[] parts) => new(parts);

    public static LinePart Words(string text) => new LinePart.Words(text);

    public static LinePart Player(PlayerId player) => new LinePart.PlayerName(player);

    public static LinePart Team(TeamId team) => new LinePart.TeamName(team);

    public bool IsEmpty => Parts.Count == 0;

    public string Text(GameView game) => string.Concat(Parts.Select(part => PartText(game, part)));

    public static string PartText(GameView game, LinePart part) => part switch
    {
        LinePart.Words w => w.Text,
        LinePart.PlayerName p => game.PlayerName(p.Player),
        LinePart.TeamName t => game.TeamName(t.Team),
        _ => "",
    };
}

/// <summary>Reads the parts that several phases have in common.</summary>
public static class Phases
{
    public static ClueInfo? Clue(PhaseView? phase) => phase switch
    {
        PhaseView.ClueSelected p => p.Clue,
        PhaseView.Reading p => p.Clue,
        PhaseView.BuzzersOpen p => p.Clue,
        PhaseView.Answering p => p.Clue,
        PhaseView.DailyDoubleWager p => p.Clue,
        PhaseView.DailyDoubleAnswering p => p.Clue,
        PhaseView.Revealed p => p.Clue,
        _ => null,
    };

    /// <summary>Returns what the clue is worth: the wager once a Daily Double has one, otherwise just its value.</summary>
    public static string ClueValue(PhaseView? phase) => phase switch
    {
        PhaseView.DailyDoubleAnswering p => "Daily Double · " + GameViewExtensions.Dollars(p.Wager),
        PhaseView.Revealed { DailyDouble: { } dd } => "Daily Double · " + GameViewExtensions.Dollars(dd.Amount),
        _ => GameViewExtensions.Dollars(Clue(phase)?.Value ?? 0),
    };

    public static string Prompt(PhaseView? phase) => phase switch
    {
        PhaseView.Reading p => p.Prompt,
        PhaseView.BuzzersOpen p => p.Prompt,
        PhaseView.Answering p => p.Prompt,
        PhaseView.DailyDoubleAnswering p => p.Prompt,
        PhaseView.Revealed p => p.Prompt,
        PhaseView.FinalClue p => p.Prompt,
        PhaseView.FinalJudging p => p.Prompt,
        PhaseView.FinalVerdict p => p.Prompt,
        _ => "",
    };

    /// <summary>Returns the player who picked the clue on screen or is answering it when applicable.</summary>
    public static PlayerId? PlayerInPlay(PhaseView? phase) => phase switch
    {
        PhaseView.ClueSelected p => p.SelectedBy,
        PhaseView.Answering p => p.Player,
        _ => null,
    };

    public static IReadOnlyList<TeamId> LockedOut(PhaseView? phase) => phase switch
    {
        PhaseView.BuzzersOpen p => p.LockedOut,
        PhaseView.Answering p => p.LockedOut,
        _ => [],
    };

    public static IReadOnlyList<FinalResultView> FinalResults(PhaseView? phase) => phase switch
    {
        PhaseView.FinalJudging p => p.Judged,
        PhaseView.FinalVerdict p => [.. p.JudgedBefore, p.Result],
        PhaseView.GameOver p => p.Results,
        _ => [],
    };

    public static bool IsClueUp(PhaseView? phase) =>
        phase is PhaseView.Reading or PhaseView.BuzzersOpen or PhaseView.Answering
            or PhaseView.DailyDoubleAnswering or PhaseView.Revealed;

    /// <summary>Returns the line under a clue that says what's happening with it.</summary>
    public static StatusLine ClueStatus(GameView game) => game.Phase switch
    {
        PhaseView.BuzzersOpen => Line(Words("Buzzers open!")),
        PhaseView.Answering p => Line(Player(p.Player), Words(" buzzed in for "), Team(p.Team)),
        PhaseView.DailyDoubleAnswering p => Line(Team(p.Team), Words(" wagered " + GameViewExtensions.Dollars(p.Wager))),
        PhaseView.Revealed { DailyDouble: { } dd, Correct: not null } => Line(Team(dd.Team), Words(" won " + GameViewExtensions.Dollars(dd.Amount))),
        PhaseView.Revealed { DailyDouble: { } dd } => Line(Team(dd.Team), Words(" lost " + GameViewExtensions.Dollars(dd.Amount))),
        PhaseView.Revealed { Correct: { Player: { } player } c } => Line(Player(player), Words(" answered correctly for "), Team(c.Team)),
        PhaseView.Revealed { Correct: { } c } => Line(Team(c.Team), Words(" answered correctly")),
        PhaseView.Revealed => Line(Words("Nobody answered correctly")),
        _ => StatusLine.Empty,
    };
}

public static class Rejections
{
    public static string Describe(Rejection reason) => reason switch
    {
        Rejection.WrongPhase => "You can't do that right now.",
        Rejection.NotJoined => "Join the game first.",
        Rejection.AlreadyJoined => "You've already joined, what's going on?",
        Rejection.HostTaken => "Someone else is already hosting this game.",
        Rejection.WrongHostPassword => "Wrong or missing host password. Add it as a query parameter like /host?password=…",
        Rejection.NameRequired => "Enter a name.",
        Rejection.NameTaken => "Someone already has that name.",
        Rejection.TeamNameTaken => "There's already a team with that name.",
        Rejection.TeamColourTaken => "That colour is already taken by another team.",
        Rejection.TeamsLocked => "You can't create teams after the game starts.",
        Rejection.AlreadyOnTeam => "You can't switch teams after the game starts.",
        Rejection.NotOnTeam => "Join a team first.",
        Rejection.UnknownPlayer or Rejection.UnknownTeam or Rejection.UnknownBoard or Rejection.UnknownClue =>
            "Uh oh, that no longer exists.",
        Rejection.ClueUsed => "That clue was already played.",
        Rejection.NoTeams => "You need at least one team to start.",
        Rejection.NotInControl => "It's another team's turn.",
        Rejection.NotLeader => "Only the team leader can do that.",
        Rejection.TeamLockedOut => "Your team is locked out of this clue.",
        Rejection.TooEarly => "Too early!",
        Rejection.WagerOutOfRange => "That wager is out of range.",
        Rejection.NameTooLong => "Names can only be up to 24 characters.",
        Rejection.AnswerTooLong => "Answers can only be up to 200 characters.",
        Rejection.AnswerRequired => "Type an answer first.",
        Rejection.UnknownColour => "You entered a colour you shouldn't be able to enter.",
        Rejection.ScoreOutOfRange => "Scores can't go past $1,000,000 either way (what's going on?).",
        Rejection.OnlyTeamMember => "Removing a team's only player would remove that team too.",
        Rejection.PlayerInPlay => "That player is picking or answering right now.",
        Rejection.TeamInPlay => "That team is picking, answering, or in the results right now.",
        _ => reason.ToString(),
    };
}
