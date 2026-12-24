using Jeopardy.Shared;

namespace Jeopardy.Server.Game;

/// <summary>
/// A command as seen by rule enforcement. 
/// Names the sending player and carries anything the server decided outside the rules: 
/// new ids, when a buzz arrived, the random first pick, and the Daily Double.
/// </summary>
public abstract record Command
{
    public sealed record Join(PlayerId Player, string Name) : Command;

    public sealed record CreateTeam(PlayerId Player, TeamId Team, string Name, TeamColour Colour) : Command;

    public sealed record JoinTeam(PlayerId Player, TeamId Team) : Command;

    public sealed record ChangeTeamColour(PlayerId Player, TeamColour Colour) : Command;

    public sealed record Buzz(PlayerId Player, DateTimeOffset ReceivedAt) : Command;

    public sealed record SelectClue(PlayerId Player, ClueRef Clue) : Command;

    /// <summary>The clue that the host picks for the team in control.</summary>
    public sealed record HostSelectClue(ClueRef Clue) : Command;

    public sealed record SubmitWager(PlayerId Player, int Amount) : Command;

    public sealed record HostDailyDoubleWager(int Amount) : Command;

    public sealed record SubmitAnswer(PlayerId Player, string Answer) : Command;

    public sealed record ChooseBoard(string BoardId) : Command;

    /// <summary>The start of the game. The roll [0, 1) picks the team that chooses first.</summary>
    public sealed record StartGame(double Roll, ClueRef DailyDouble) : Command;

    public sealed record Continue : Command;

    public sealed record OpenBuzzers : Command;

    public sealed record CloseBuzzers : Command;

    public sealed record Judge(bool Correct) : Command;

    public sealed record CancelBuzz : Command;

    public sealed record SkipToFinal : Command;

    public sealed record CloseWagers : Command;

    public sealed record CloseAnswers : Command;

    public sealed record NewGame : Command;

    public sealed record AdjustScore(TeamId Team, int Delta) : Command;

    public sealed record AssignLeader(TeamId Team, PlayerId Player) : Command;

    /// <summary>Designates the team that picks the next clue, replacing the team in control.</summary>
    public sealed record AssignControl(TeamId Team) : Command;

    public sealed record RemovePlayer(PlayerId Player, bool AlsoRemoveTeam) : Command;
}
