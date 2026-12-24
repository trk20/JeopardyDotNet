using MessagePack;

namespace Jeopardy.Shared;

/// <summary>Command that a player's phone sends. The server knows which player sent it from the connection.</summary>
[MessagePackObject(keyAsPropertyName: true)]
[UnionTag(typeof(JoinGame), 0)]
[UnionTag(typeof(CreateTeam), 1)]
[UnionTag(typeof(JoinTeam), 2)]
[UnionTag(typeof(ChangeTeamColour), 3)]
[UnionTag(typeof(Buzz), 4)]
[UnionTag(typeof(SelectClue), 5)]
[UnionTag(typeof(SubmitWager), 6)]
[UnionTag(typeof(SubmitAnswer), 7)]
public abstract record PlayerCommand
{
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record JoinGame(string Name) : PlayerCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record CreateTeam(string Name, TeamColour Colour) : PlayerCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record JoinTeam(TeamId Team) : PlayerCommand;

    /// <summary>New colour for the sender's team. Only the team's leader may send it, and only in the lobby.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record ChangeTeamColour(TeamColour Colour) : PlayerCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Buzz : PlayerCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record SelectClue(ClueRef Clue) : PlayerCommand;

    /// <summary>Wager for the team's Daily Double or Final Jeopardy. Only the team's leader may send it.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record SubmitWager(int Amount) : PlayerCommand;

    /// <summary>Final Jeopardy answer for the team. Only the team's leader may send it.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record SubmitAnswer(string Answer) : PlayerCommand;
}

/// <summary>
/// Command that the host sends. 
/// Commands that move the game on carry the step they were sent at (see <see cref="GameView.Step"/>),
/// and are refused once the game has moved past it so that a double click can't also press the button that replaces the first.
/// </summary>
[MessagePackObject(keyAsPropertyName: true)]
[UnionTag(typeof(ChooseBoard), 0)]
[UnionTag(typeof(StartGame), 1)]
[UnionTag(typeof(Continue), 2)]
[UnionTag(typeof(PickClue), 3)]
[UnionTag(typeof(OpenBuzzers), 4)]
[UnionTag(typeof(CloseBuzzers), 5)]
[UnionTag(typeof(EnterDailyDoubleWager), 6)]
[UnionTag(typeof(Judge), 7)]
[UnionTag(typeof(CancelBuzz), 8)]
[UnionTag(typeof(SkipToFinal), 9)]
[UnionTag(typeof(CloseWagers), 10)]
[UnionTag(typeof(CloseAnswers), 11)]
[UnionTag(typeof(NewGame), 12)]
[UnionTag(typeof(AdjustScore), 13)]
[UnionTag(typeof(AssignLeader), 14)]
[UnionTag(typeof(RemovePlayer), 15)]
public abstract record HostCommand
{
    /// <summary>Host command that moves the game on from the step it was sent at.</summary>
    public abstract record StepCommand(int Step) : HostCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record ChooseBoard(string BoardId) : HostCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record StartGame(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Continue(int Step) : StepCommand(Step);

    /// <summary>Clue that the host picks for the team in control, such as when the team calls it out.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record PickClue(int Step, ClueRef Clue) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record OpenBuzzers(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record CloseBuzzers(int Step) : StepCommand(Step);

    /// <summary>Daily Double wager that the host enters for the team, such as when the team's phones are offline.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record EnterDailyDoubleWager(int Step, int Amount) : StepCommand(Step);

    /// <summary>Verdict on the answer being given: a buzzed-in answer, a Daily Double or the next Final Jeopardy answer.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Judge(int Step, bool Correct) : StepCommand(Step);

    /// <summary>Take back an accidental buzz, without a penalty, and open buzzers again.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record CancelBuzz(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record SkipToFinal(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record CloseWagers(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record CloseAnswers(int Step) : StepCommand(Step);

    /// <summary>Start another game with the same players and teams, from the lobby with every score at 0.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record NewGame(int Step) : StepCommand(Step);

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record AdjustScore(TeamId Team, int Delta) : HostCommand;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record AssignLeader(TeamId Team, PlayerId Player) : HostCommand;

    /// <summary>
    /// Player to remove from the game. Once the game has started, removing a team's only player is refused unless
    /// the team is to be removed with them.
    /// </summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record RemovePlayer(PlayerId Player, bool AlsoRemoveTeam) : HostCommand;
}
