using System.Collections.Immutable;
using Jeopardy.Shared;

namespace Jeopardy.Server.Game;

/// <summary>
/// Whole state of the game. 
/// Board is chosen by the host, and starts as the first in the catalog.
/// Control is the team that picks the next clue. It and the Daily Double are set when the game starts. 
/// The step increments whenever the phase changes.
/// </summary>
public sealed record GameState(
    int Step,
    ImmutableArray<BoardDefinition> Catalog,
    BoardDefinition Board,
    ImmutableList<Player> Players,
    ImmutableList<Team> Teams,
    ImmutableHashSet<ClueRef> UsedClues,
    TeamId? Control,
    ClueRef? DailyDouble,
    ImmutableDictionary<PlayerId, DateTimeOffset> BuzzLockouts,
    Phase Phase)
{
    public static GameState New(ImmutableArray<BoardDefinition> catalog) =>
        new(
            Step: 0,
            Catalog: catalog,
            Board: catalog[0],
            Players: [],
            Teams: [],
            UsedClues: [],
            Control: null,
            DailyDouble: null,
            BuzzLockouts: [],
            Phase: new Phase.Lobby());

    public Team? TeamOf(PlayerId player) => Teams.Find(t => t.Members.Contains(player));

    public Team? FindTeam(TeamId team) => Teams.Find(t => t.Id == team);

    public Player? FindPlayer(PlayerId player) => Players.Find(p => p.Id == player);

    public GameState WithTeam(Team team) =>
        this with { Teams = Teams.Replace(Teams.Single(t => t.Id == team.Id), team) };
}

public sealed record Player(PlayerId Id, string Name);

/// <summary>Team of players, with its members in the order they joined it.</summary>
public sealed record Team(TeamId Id, string Name, TeamColour Colour, ImmutableList<PlayerId> Members, PlayerId Leader, int Score);

public sealed record FinalEntry(TeamId Team, int Wager, string Answer);

public sealed record FinalResult(FinalEntry Entry, bool Correct);

public abstract record Phase
{
    public sealed record Lobby : Phase;

    public sealed record FirstPickDraw(TeamId Team) : Phase;

    public sealed record Board : Phase;

    /// <summary>The clue picked for the team by one of its players, none meaning it was picked by the host.</summary>
    public sealed record ClueSelected(ClueRef Clue, PlayerId? SelectedBy, TeamId Team) : Phase;

    public sealed record Reading(ClueRef Clue) : Phase;

    public sealed record BuzzersOpen(ClueRef Clue, ImmutableHashSet<TeamId> LockedOut) : Phase;

    public sealed record Answering(ClueRef Clue, PlayerId Player, TeamId Team, ImmutableHashSet<TeamId> LockedOut) : Phase;

    public sealed record DailyDoubleWager(ClueRef Clue, TeamId Team) : Phase;

    public sealed record DailyDoubleAnswering(ClueRef Clue, TeamId Team, int Wager) : Phase;

    /// <summary>The clue with its correct response shown. The Daily Double wager is set when the clue was a Daily Double.</summary>
    public sealed record Revealed(ClueRef Clue, Answerer? Correct, TeamWager? DailyDouble = null) : Phase;

    public sealed record FinalCategory : Phase;

    public sealed record FinalWagering(ImmutableDictionary<TeamId, int> Wagers) : Phase;

    public sealed record FinalClue(ImmutableDictionary<TeamId, int> Wagers, ImmutableDictionary<TeamId, string> Answers)
        : Phase;

    /// <summary>The Final Jeopardy entries being judged.</summary>
    public sealed record FinalJudging(ImmutableList<FinalEntry> Pending, ImmutableList<FinalResult> Judged) : Phase;

    /// <summary>The verdict on a Final Jeopardy entry, which is the last one in the judged entries.</summary>
    public sealed record FinalVerdict(ImmutableList<FinalEntry> Pending, ImmutableList<FinalResult> Judged) : Phase;

    public sealed record GameOver(ImmutableList<FinalResult> Results) : Phase;
}
