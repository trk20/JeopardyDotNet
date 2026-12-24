using System.Collections.Generic;
using MessagePack;

namespace Jeopardy.Shared;

/// <summary>
/// The public part of the game received by every view. 
/// Holds a clue's correct response once the clue has been revealed. 
/// The step is the number of the step the game is at and increments when the phase changes.
/// </summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record GameView(
    int Step,
    PhaseView Phase,
    string BoardTitle,
    BoardGrid? Grid,
    IReadOnlyList<TeamView> Teams,
    IReadOnlyList<PlayerView> Unassigned,
    TeamId? Control);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record TeamView(TeamId Id, string Name, TeamColour Colour, int Score, PlayerId Leader, IReadOnlyList<PlayerView> Members);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record PlayerView(PlayerId Id, string Name, bool Connected);

/// <summary>All the clue values by category. Left out until the game starts so categories are hidden while in the lobby.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record BoardGrid(IReadOnlyList<CategoryView> Categories);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record CategoryView(string Name, IReadOnlyList<CellView> Cells);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record CellView(ClueRef Ref, int Value, bool Used);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record ClueInfo(ClueRef Ref, string Category, int Value);

/// <summary>The wager placed by a team on a Daily Double.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record TeamWager(TeamId Team, int Amount);

/// <summary>The team that answered a clue, with the player who buzzed in. The player is null for a Daily Double because it's answered by the whole team.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record Answerer(TeamId Team, PlayerId? Player);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record FinalResultView(TeamId Team, string Answer, int Wager, bool Correct);

/// <summary>The Final Jeopardy answer that is about to be judged. Its wager is shown once judged.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record FinalResponseView(TeamId Team, string Answer);

[MessagePackObject(keyAsPropertyName: true)]
[UnionTag(typeof(Lobby), 0)]
[UnionTag(typeof(FirstPickDraw), 1)]
[UnionTag(typeof(Board), 2)]
[UnionTag(typeof(ClueSelected), 3)]
[UnionTag(typeof(Reading), 4)]
[UnionTag(typeof(BuzzersOpen), 5)]
[UnionTag(typeof(Answering), 6)]
[UnionTag(typeof(DailyDoubleWager), 7)]
[UnionTag(typeof(DailyDoubleAnswering), 8)]
[UnionTag(typeof(Revealed), 9)]
[UnionTag(typeof(FinalCategory), 10)]
[UnionTag(typeof(FinalWagering), 11)]
[UnionTag(typeof(FinalClue), 12)]
[UnionTag(typeof(FinalJudging), 13)]
[UnionTag(typeof(FinalVerdict), 14)]
[UnionTag(typeof(GameOver), 15)]
public abstract record PhaseView
{
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Lobby : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FirstPickDraw(TeamId Team) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Board : PhaseView;

    /// <summary>The clue that a player picked, or null if it was chosen by the host.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record ClueSelected(ClueInfo Clue, PlayerId? SelectedBy) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Reading(ClueInfo Clue, string Prompt) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record BuzzersOpen(ClueInfo Clue, string Prompt, IReadOnlyList<TeamId> LockedOut) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Answering(ClueInfo Clue, string Prompt, PlayerId Player, TeamId Team, IReadOnlyList<TeamId> LockedOut)
        : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record DailyDoubleWager(ClueInfo Clue, TeamId Team, int WagerLimit) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record DailyDoubleAnswering(ClueInfo Clue, string Prompt, TeamId Team, int Wager) : PhaseView;

    /// <summary>The clue with its correct response. The Daily Double wager is set when the clue was a Daily Double.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record Revealed(ClueInfo Clue, string Prompt, string Answer, Answerer? Correct, TeamWager? DailyDouble)
        : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FinalCategory(string Category) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FinalWagering(string Category, IReadOnlyList<TeamId> Submitted) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FinalClue(string Category, string Prompt, IReadOnlyList<TeamId> Submitted) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FinalJudging(
        string Category,
        string Prompt,
        IReadOnlyList<FinalResultView> Judged,
        FinalResponseView Current) : PhaseView;

    /// <summary>The verdict on a team's Final Jeopardy answer and verdict of the teams already judged.</summary>
    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record FinalVerdict(
        string Category,
        string Prompt,
        IReadOnlyList<FinalResultView> JudgedBefore,
        FinalResultView Result,
        bool IsLast) : PhaseView;

    [MessagePackObject(keyAsPropertyName: true)]
    public sealed record GameOver(IReadOnlyList<FinalResultView> Results) : PhaseView;
}

/// <summary>
/// Details that only the host can see: the board choice, the clue in play with its answer and every team's Final Jeopardy entry.
/// </summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record HostDetails(
    IReadOnlyList<BoardOption> Boards,
    string BoardId,
    string? Prompt,
    string? Answer,
    bool IsDailyDouble,
    IReadOnlyList<FinalEntryView> FinalEntries);

[MessagePackObject(keyAsPropertyName: true)]
public sealed record BoardOption(string Id, string Title);

/// <summary>The team's Final Jeopardy entry as far as it has been submitted.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record FinalEntryView(TeamId Team, int? Wager, string? Answer);

/// <summary>The player's seat. The wager limit is set while the player's team can wager.</summary>
[MessagePackObject(keyAsPropertyName: true)]
public sealed record PlayerSeat(
    PlayerId Id,
    string Name,
    TeamId? Team,
    bool IsLeader,
    int? WagerLimit,
    int? Wager,
    string? Answer);
