using System.Text.Json.Serialization;

namespace Jeopardy.Shared;

/// <summary>Command that a player's phone sends. The server knows which player sent it from the connection.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(JoinGame), "joinGame")]
[JsonDerivedType(typeof(CreateTeam), "createTeam")]
[JsonDerivedType(typeof(JoinTeam), "joinTeam")]
[JsonDerivedType(typeof(ChangeTeamColour), "changeTeamColour")]
[JsonDerivedType(typeof(Buzz), "buzz")]
[JsonDerivedType(typeof(SelectClue), "selectClue")]
[JsonDerivedType(typeof(SubmitWager), "submitWager")]
[JsonDerivedType(typeof(SubmitAnswer), "submitAnswer")]
public abstract record PlayerCommand
{
    public sealed record JoinGame(string Name) : PlayerCommand;

    public sealed record CreateTeam(string Name, TeamColour Colour) : PlayerCommand;

    public sealed record JoinTeam(TeamId Team) : PlayerCommand;

    /// <summary>New colour for the sender's team. Only the team's leader may send it, and only in the lobby.</summary>
    public sealed record ChangeTeamColour(TeamColour Colour) : PlayerCommand;

    public sealed record Buzz : PlayerCommand;

    public sealed record SelectClue(ClueRef Clue) : PlayerCommand;

    /// <summary>Wager for the team's Daily Double or Final Jeopardy. Only the team's leader may send it.</summary>
    public sealed record SubmitWager(int Amount) : PlayerCommand;

    /// <summary>Final Jeopardy answer for the team. Only the team's leader may send it.</summary>
    public sealed record SubmitAnswer(string Answer) : PlayerCommand;
}

/// <summary>
/// Command that the host sends. 
/// Commands that move the game on carry the step they were sent at (see <see cref="GameView.Step"/>),
/// and are refused once the game has moved past it so that a double click can't also press the button that replaces the first.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ChooseBoard), "chooseBoard")]
[JsonDerivedType(typeof(StartGame), "startGame")]
[JsonDerivedType(typeof(Continue), "continue")]
[JsonDerivedType(typeof(PickClue), "pickClue")]
[JsonDerivedType(typeof(OpenBuzzers), "openBuzzers")]
[JsonDerivedType(typeof(CloseBuzzers), "closeBuzzers")]
[JsonDerivedType(typeof(EnterDailyDoubleWager), "enterDailyDoubleWager")]
[JsonDerivedType(typeof(Judge), "judge")]
[JsonDerivedType(typeof(SkipToFinal), "skipToFinal")]
[JsonDerivedType(typeof(CloseWagers), "closeWagers")]
[JsonDerivedType(typeof(CloseAnswers), "closeAnswers")]
[JsonDerivedType(typeof(NewGame), "newGame")]
[JsonDerivedType(typeof(AdjustScore), "adjustScore")]
[JsonDerivedType(typeof(AssignLeader), "assignLeader")]
[JsonDerivedType(typeof(RemovePlayer), "removePlayer")]
public abstract record HostCommand
{
    /// <summary>Host command that moves the game on from the step it was sent at.</summary>
    public abstract record StepCommand(int Step) : HostCommand;

    public sealed record ChooseBoard(string BoardId) : HostCommand;

    public sealed record StartGame(int Step) : StepCommand(Step);

    public sealed record Continue(int Step) : StepCommand(Step);

    /// <summary>Clue that the host picks for the team in control, such as when the team calls it out.</summary>
    public sealed record PickClue(int Step, ClueRef Clue) : StepCommand(Step);

    public sealed record OpenBuzzers(int Step) : StepCommand(Step);

    public sealed record CloseBuzzers(int Step) : StepCommand(Step);

    /// <summary>Daily Double wager that the host enters for the team, such as when the team's phones are offline.</summary>
    public sealed record EnterDailyDoubleWager(int Step, int Amount) : StepCommand(Step);

    /// <summary>Verdict on the answer being given: a buzzed-in answer, a Daily Double or the next Final Jeopardy answer.</summary>
    public sealed record Judge(int Step, bool Correct) : StepCommand(Step);

    public sealed record SkipToFinal(int Step) : StepCommand(Step);

    public sealed record CloseWagers(int Step) : StepCommand(Step);

    public sealed record CloseAnswers(int Step) : StepCommand(Step);

    /// <summary>Start another game with the same players and teams, from the lobby with every score at 0.</summary>
    public sealed record NewGame(int Step) : StepCommand(Step);

    public sealed record AdjustScore(TeamId Team, int Delta) : HostCommand;

    public sealed record AssignLeader(TeamId Team, PlayerId Player) : HostCommand;

    /// <summary>
    /// Player to remove from the game. Once the game has started, removing a team's only player is refused unless
    /// the team is to be removed with them.
    /// </summary>
    public sealed record RemovePlayer(PlayerId Player, bool AlsoRemoveTeam) : HostCommand;
}
