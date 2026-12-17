using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jeopardy.Shared;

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

    // Signs with a word joiner, so that a line can't break between the sign and the "$" that follows.
    private const string Minus = "−\u2060";
    private const string Plus = "+\u2060";

    /// <summary>Returns the name with an apostrophe for possession: "Red's", but "Owls'".</summary>
    public static string Possessive(string name) => name + (name.EndsWith('s') || name.EndsWith('S') ? "'" : "'s");

    // Widened first, because the magnitude of int.MinValue doesn't fit in an int.
    private static string Magnitude(int value) => Math.Abs((long)value).ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Returns "long" or "very-long" for text that needs smaller type to fit, or else an empty string.</summary>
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
        return standings.Select(t => new Placing(standings.Count(other => other.Score > t.Score) + 1, t)).ToList();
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

    /// <summary>Returns the first free colour that the team's name mentions, or else the first free colour.</summary>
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
/// Change in a team's score, numbered so that two equal changes in a row still count as different. The time is in
/// Unix milliseconds.
/// </summary>
public sealed record ScoreChange(int Delta, int Number, long At);

public static class ScoreChanges
{
    /// <summary>
    /// Returns how much each team's score moved between two snapshots, for the teams whose score moved. Scores that a
    /// new game resets aren't moves.
    /// </summary>
    public static IReadOnlyList<(TeamId Team, int Delta)> Between(GameView? before, GameView after) =>
        before is null || (before.Phase, after.Phase) is (PhaseView.GameOver, PhaseView.Lobby)
            ? []
            : after.Teams
                .Select(t => (t.Id, Delta: t.Score - (before.FindTeam(t.Id)?.Score ?? t.Score)))
                .Where(c => c.Delta != 0)
                .ToList();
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

    /// <summary>Returns what the clue is worth: the wager once a Daily Double has one, or else its value.</summary>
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
        _ => "",
    };

    /// <summary>Returns the player who picked the clue on screen or is answering it, or null when there is none.</summary>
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

    public static bool IsClueUp(PhaseView? phase) =>
        phase is PhaseView.Reading or PhaseView.BuzzersOpen or PhaseView.Answering
            or PhaseView.DailyDoubleAnswering or PhaseView.Revealed;

    /// <summary>Returns the line under a clue that says what's happening with it.</summary>
    public static string ClueStatus(GameView game) => game.Phase switch
    {
        PhaseView.Reading => "",
        PhaseView.BuzzersOpen => "Buzzers open!",
        PhaseView.Answering p => game.PlayerName(p.Player) + " buzzed in for " + game.TeamName(p.Team),
        PhaseView.DailyDoubleAnswering p => game.TeamName(p.Team) + " wagered " + GameViewExtensions.Dollars(p.Wager),
        PhaseView.Revealed { DailyDouble: { } dd, CorrectTeam: not null } =>
            "Correct: " + game.TeamName(dd.Team) + " " + GameViewExtensions.SignedDollars(dd.Amount),
        PhaseView.Revealed { DailyDouble: { } dd } =>
            game.TeamName(dd.Team) + " missed it " + GameViewExtensions.SignedDollars(-dd.Amount),
        PhaseView.Revealed { CorrectTeam: { } team } => "Correct: " + game.TeamName(team),
        PhaseView.Revealed => "Nobody got it",
        _ => "",
    };
}

public static class Rejections
{
    public static string Describe(Rejection reason) => reason switch
    {
        Rejection.WrongPhase => "That can't be done right now.",
        Rejection.NotJoined => "Join the game first.",
        Rejection.AlreadyJoined => "You've already joined.",
        Rejection.HostTaken => "Someone else is already hosting this game.",
        Rejection.NameRequired => "Enter a name.",
        Rejection.NameTaken => "Someone already has that name.",
        Rejection.TeamNameTaken => "There's already a team with that name.",
        Rejection.TeamColourTaken => "Another team has that colour.",
        Rejection.TeamsLocked => "Teams can't be created once the game has started.",
        Rejection.AlreadyOnTeam => "You can't switch teams once the game has started.",
        Rejection.NotOnTeam => "Join a team first.",
        Rejection.UnknownPlayer or Rejection.UnknownTeam or Rejection.UnknownBoard or Rejection.UnknownClue =>
            "That no longer exists.",
        Rejection.ClueUsed => "That clue has already been played.",
        Rejection.NoTeams => "At least one team is needed to start.",
        Rejection.NotInControl => "It's another team's turn.",
        Rejection.NotLeader => "Only the team leader can do that.",
        Rejection.TeamLockedOut => "Your team is locked out of this clue.",
        Rejection.TooEarly => "Too early!",
        Rejection.WagerOutOfRange => "That wager is out of range.",
        Rejection.NameTooLong => "Names can be up to 24 characters.",
        Rejection.AnswerTooLong => "Answers can be up to 200 characters.",
        Rejection.AnswerRequired => "Type an answer first.",
        Rejection.UnknownColour => "That colour isn't available.",
        Rejection.ScoreOutOfRange => "Scores can't go past $1,000,000 either way.",
        Rejection.OnlyTeamMember => "Removing a team's only player removes the team too.",
        Rejection.PlayerInPlay => "That player is picking or answering right now.",
        Rejection.TeamInPlay => "That team is picking, answering or in the results right now.",
        _ => reason.ToString(),
    };
}
