using System.Collections.Immutable;
using Jeopardy.Shared;

namespace Jeopardy.Server.Game;

/// <summary>Projection of the game into the snapshot received by each kind of view.</summary>
public static class Projection
{
    public static GameView Public(GameState game, IReadOnlySet<PlayerId> connected)
    {
        PlayerView ViewOf(Player p) => new(p.Id, p.Name, connected.Contains(p.Id));

        var teams = game.Teams
            .Select(t => new TeamView(t.Id, t.Name, t.Colour, t.Score, t.Leader, [.. t.Members.Select(m => ViewOf(game.FindPlayer(m)!))]))
            .ToList();
        var unassigned = game.Players.Where(p => game.TeamOf(p.Id) is null).Select(ViewOf).ToList();
        var grid = game.Phase is Phase.Lobby ? null : Grid(game);
        return new GameView(game.Step, PublicPhase(game), game.Board.Title, grid, teams, unassigned, game.Control);
    }

    public static HostDetails Host(GameState game)
    {
        var boards = game.Catalog.Select(b => new BoardOption(b.Id, b.Title)).ToList();
        var clueRef = ClueInPlay(game.Phase);
        var clue = clueRef is { } c ? game.Board[c] : null;
        var final = IsFinal(game.Phase) ? game.Board.Final : null;
        return new HostDetails(
            boards,
            game.Board.Id,
            clue?.Prompt ?? final?.Prompt,
            clue?.Answer ?? final?.Answer,
            clueRef is not null && clueRef == game.DailyDouble,
            FinalEntries(game));
    }

    public static PlayerSeat? Seat(GameState game, PlayerId? playerId)
    {
        if (playerId is not { } id || game.FindPlayer(id) is not { } player) return null;
        var team = game.TeamOf(id);
        var (wager, answer) = team is null ? (null, null) : Submission(game.Phase, team.Id);
        return new PlayerSeat(
            id,
            player.Name,
            team?.Id,
            team?.Leader == id,
            team is null ? null : GameRules.WagerLimit(game, team),
            wager,
            answer);
    }

    private static BoardGrid Grid(GameState game) =>
        new([.. game.Board.Categories
            .Select((category, column) => new CategoryView(
                category.Name,
                [.. category.Clues
                    .Select((clue, row) => new ClueRef(column, row))
                    .Select(r => new CellView(r, game.Board[r].Value, game.UsedClues.Contains(r)))]))]);

    private static PhaseView PublicPhase(GameState game)
    {
        var board = game.Board;
        ClueInfo Info(ClueRef r) => new(r, board.Categories[r.Category].Name, board[r].Value);
        string Prompt(ClueRef r) => board[r].Prompt;

        return game.Phase switch
        {
            Phase.Lobby => new PhaseView.Lobby(),
            Phase.FirstPickDraw p => new PhaseView.FirstPickDraw(p.Team),
            Phase.Board => new PhaseView.Board(),
            Phase.ClueSelected p => new PhaseView.ClueSelected(Info(p.Clue), p.SelectedBy),
            Phase.Reading p => new PhaseView.Reading(Info(p.Clue), Prompt(p.Clue)),
            Phase.BuzzersOpen p => new PhaseView.BuzzersOpen(Info(p.Clue), Prompt(p.Clue), InTeamOrder(game, p.LockedOut)),
            Phase.Answering p => new PhaseView.Answering(
                Info(p.Clue), Prompt(p.Clue), p.Player, p.Team, InTeamOrder(game, p.LockedOut)),
            Phase.DailyDoubleWager p => new PhaseView.DailyDoubleWager(Info(p.Clue), p.Team, GameRules.WagerLimit(game, game.FindTeam(p.Team)!) ?? 0),
            Phase.DailyDoubleAnswering p => new PhaseView.DailyDoubleAnswering(Info(p.Clue), Prompt(p.Clue), p.Team, p.Wager),
            Phase.Revealed p => new PhaseView.Revealed(Info(p.Clue), Prompt(p.Clue), board[p.Clue].Answer, p.Correct, p.DailyDouble),
            Phase.FinalCategory => new PhaseView.FinalCategory(board.Final.Category),
            Phase.FinalWagering p => new PhaseView.FinalWagering(board.Final.Category, InTeamOrder(game, p.Wagers.Keys)),
            Phase.FinalClue p => new PhaseView.FinalClue(board.Final.Category, board.Final.Prompt, InTeamOrder(game, p.Answers.Keys)),
            Phase.FinalJudging p => new PhaseView.FinalJudging(
                board.Final.Category,
                board.Final.Prompt,
                [.. p.Judged.Select(ResultView)],
                new FinalResponseView(p.Pending[0].Team, p.Pending[0].Answer)),
            Phase.FinalVerdict p => new PhaseView.FinalVerdict(
                board.Final.Category,
                board.Final.Prompt,
                [.. p.Judged.SkipLast(1).Select(ResultView)],
                ResultView(p.Judged[^1]),
                IsLast: p.Pending.IsEmpty),
            Phase.GameOver p => new PhaseView.GameOver([.. p.Results.Select(ResultView)]),
            _ => throw new ArgumentOutOfRangeException(nameof(game), game.Phase, "Unknown phase."),
        };
    }

    private static FinalResultView ResultView(FinalResult r) => new(r.Entry.Team, r.Entry.Answer, r.Entry.Wager, r.Correct);

    private static List<TeamId> InTeamOrder(GameState game, IEnumerable<TeamId> teams)
    {
        var set = teams.ToHashSet();
        return [.. game.Teams.Select(t => t.Id).Where(set.Contains)];
    }

    private static ClueRef? ClueInPlay(Phase phase) => phase switch
    {
        Phase.ClueSelected p => p.Clue,
        Phase.Reading p => p.Clue,
        Phase.BuzzersOpen p => p.Clue,
        Phase.Answering p => p.Clue,
        Phase.DailyDoubleWager p => p.Clue,
        Phase.DailyDoubleAnswering p => p.Clue,
        Phase.Revealed p => p.Clue,
        _ => null,
    };

    private static bool IsFinal(Phase phase) =>
        phase is Phase.FinalCategory or Phase.FinalWagering or Phase.FinalClue or Phase.FinalJudging
            or Phase.FinalVerdict or Phase.GameOver;

    private static List<FinalEntryView> FinalEntries(GameState game) => game.Phase switch
    {
        Phase.FinalWagering p => [.. game.Teams.Select(t => new FinalEntryView(t.Id, Wager(p.Wagers, t.Id), null))],
        Phase.FinalClue p => [.. game.Teams.Select(t => new FinalEntryView(t.Id, Wager(p.Wagers, t.Id), p.Answers.GetValueOrDefault(t.Id)))],
        Phase.FinalJudging p => FinalEntries(p.Judged, p.Pending),
        Phase.FinalVerdict p => FinalEntries(p.Judged, p.Pending),
        Phase.GameOver p => [.. p.Results.Select(r => new FinalEntryView(r.Entry.Team, r.Entry.Wager, r.Entry.Answer))],
        _ => [],
    };

    private static List<FinalEntryView> FinalEntries(IEnumerable<FinalResult> judged, IEnumerable<FinalEntry> pending) =>
        [.. judged.Select(r => r.Entry).Concat(pending).Select(e => new FinalEntryView(e.Team, e.Wager, e.Answer))];

    private static (int? Wager, string? Answer) Submission(Phase phase, TeamId team) => phase switch
    {
        Phase.DailyDoubleAnswering p when p.Team == team => (p.Wager, null),
        Phase.FinalWagering p => (Wager(p.Wagers, team), null),
        Phase.FinalClue p => (Wager(p.Wagers, team), p.Answers.GetValueOrDefault(team)),
        _ => (null, null),
    };

    private static int? Wager(ImmutableDictionary<TeamId, int> wagers, TeamId team) =>
        wagers.TryGetValue(team, out var wager) ? wager : null;
}
