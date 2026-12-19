using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jeopardy.Shared;

/// <summary>
/// Public part of the game, which every view receives. 
/// Holds a clue's correct response once the clue has been revealed. 
/// The step is the number of the step the game is at: it goes up whenever the phase changes or a Final Jeopardy answer is judged.
/// </summary>
public sealed record GameView(
    int Step,
    PhaseView Phase,
    string BoardTitle,
    BoardGrid? Grid,
    IReadOnlyList<TeamView> Teams,
    IReadOnlyList<PlayerView> Unassigned,
    TeamId? Control);

public sealed record TeamView(TeamId Id, string Name, TeamColour Colour, int Score, PlayerId Leader, IReadOnlyList<PlayerView> Members);

public sealed record PlayerView(PlayerId Id, string Name, bool Connected);

/// <summary>Clue values by category. Left out until the game starts so categories are hidden in the lobby.</summary>
public sealed record BoardGrid(IReadOnlyList<CategoryView> Categories);

public sealed record CategoryView(string Name, IReadOnlyList<CellView> Cells);

public sealed record CellView(ClueRef Ref, int Value, bool Used);

public sealed record ClueInfo(ClueRef Ref, string Category, int Value);

/// <summary>Wager that a team placed on a Daily Double.</summary>
public sealed record TeamWager(TeamId Team, int Amount);

/// <summary>Team that answered a clue, with the player who buzzed in. The player is null for a Daily Double, which the whole team answers.</summary>
public sealed record Answerer(TeamId Team, PlayerId? Player);

public sealed record FinalResultView(TeamId Team, string Answer, int Wager, bool Correct);

/// <summary>Final Jeopardy answer that is about to be judged. Its wager is shown once it has been judged.</summary>
public sealed record FinalResponseView(TeamId Team, string Answer);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "phase")]
[JsonDerivedType(typeof(Lobby), "lobby")]
[JsonDerivedType(typeof(FirstPickDraw), "firstPickDraw")]
[JsonDerivedType(typeof(Board), "board")]
[JsonDerivedType(typeof(ClueSelected), "clueSelected")]
[JsonDerivedType(typeof(Reading), "reading")]
[JsonDerivedType(typeof(BuzzersOpen), "buzzersOpen")]
[JsonDerivedType(typeof(Answering), "answering")]
[JsonDerivedType(typeof(DailyDoubleWager), "dailyDoubleWager")]
[JsonDerivedType(typeof(DailyDoubleAnswering), "dailyDoubleAnswering")]
[JsonDerivedType(typeof(Revealed), "revealed")]
[JsonDerivedType(typeof(FinalCategory), "finalCategory")]
[JsonDerivedType(typeof(FinalWagering), "finalWagering")]
[JsonDerivedType(typeof(FinalClue), "finalClue")]
[JsonDerivedType(typeof(FinalJudging), "finalJudging")]
[JsonDerivedType(typeof(GameOver), "gameOver")]
public abstract record PhaseView
{
    public sealed record Lobby : PhaseView;

    public sealed record FirstPickDraw(TeamId Team) : PhaseView;

    public sealed record Board : PhaseView;

    /// <summary>Clue that a player picked, or that the host picked when there's no player.</summary>
    public sealed record ClueSelected(ClueInfo Clue, PlayerId? SelectedBy) : PhaseView;

    public sealed record Reading(ClueInfo Clue, string Prompt) : PhaseView;

    public sealed record BuzzersOpen(ClueInfo Clue, string Prompt, IReadOnlyList<TeamId> LockedOut) : PhaseView;

    public sealed record Answering(ClueInfo Clue, string Prompt, PlayerId Player, TeamId Team, IReadOnlyList<TeamId> LockedOut)
        : PhaseView;

    public sealed record DailyDoubleWager(ClueInfo Clue, TeamId Team, int WagerLimit) : PhaseView;

    public sealed record DailyDoubleAnswering(ClueInfo Clue, string Prompt, TeamId Team, int Wager) : PhaseView;

    /// <summary>Clue with its correct response. The Daily Double wager is set when the clue was a Daily Double.</summary>
    public sealed record Revealed(ClueInfo Clue, string Prompt, string Answer, Answerer? Correct, TeamWager? DailyDouble)
        : PhaseView;

    public sealed record FinalCategory(string Category) : PhaseView;

    public sealed record FinalWagering(string Category, IReadOnlyList<TeamId> Submitted) : PhaseView;

    public sealed record FinalClue(string Category, string Prompt, IReadOnlyList<TeamId> Submitted) : PhaseView;

    public sealed record FinalJudging(
        string Category,
        string Prompt,
        IReadOnlyList<FinalResultView> Judged,
        FinalResponseView Current) : PhaseView;

    public sealed record GameOver(IReadOnlyList<FinalResultView> Results) : PhaseView;
}

/// <summary>
/// What only the host sees: the board choice, the clue in play with its answer and every team's Final Jeopardy entry.
/// </summary>
public sealed record HostDetails(
    IReadOnlyList<BoardOption> Boards,
    string BoardId,
    string? Prompt,
    string? Answer,
    bool IsDailyDouble,
    IReadOnlyList<FinalEntryView> FinalEntries);

public sealed record BoardOption(string Id, string Title);

/// <summary>Team's Final Jeopardy entry as far as it has been submitted.</summary>
public sealed record FinalEntryView(TeamId Team, int? Wager, string? Answer);

/// <summary>Player's own seat. The wager limit is set while the player's team can wager.</summary>
public sealed record PlayerSeat(
    PlayerId Id,
    string Name,
    TeamId? Team,
    bool IsLeader,
    int? WagerLimit,
    int? Wager,
    string? Answer);
