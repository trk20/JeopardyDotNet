using System.Collections.Immutable;
using System.Globalization;
using Jeopardy.Shared;

namespace Jeopardy.Server.Game;

public static class GameRules
{
    /// <summary>
    /// The multiplier of the clue's value that wrong buzzed-in answers cost. 
    /// N/A for wagers - incorrect answers for those lose the full amount.
    /// </summary>
    public const decimal WrongAnswerPenalty = 0.5m;

    public const int MinimumFinalWagerLimit = 500;

    public static readonly TimeSpan EarlyBuzzLockout = TimeSpan.FromMilliseconds(250);

    public const int MaxNameLength = 24;

    public const int MaxAnswerLength = 200;

    /// <summary>The largest score magnitude that a host adjustment can leave a team with.</summary>
    public const int MaxAdjustedScore = 1_000_000;

    public static Result<GameState, Rejection> Apply(GameState game, Command command)
    {
        if (!ApplyCommand(game, command).TryGetValue(out var next, out var rejection)) return rejection;
        return game.Phase.GetType() != next.Phase.GetType() ? next with { Step = game.Step + 1 } : next;
    }

    private static Result<GameState, Rejection> ApplyCommand(GameState game, Command command) => command switch
    {
        Command.Join c => Join(game, c),
        Command.CreateTeam c => CreateTeam(game, c),
        Command.JoinTeam c => JoinTeam(game, c),
        Command.ChangeTeamColour c => ChangeTeamColour(game, c),
        Command.Buzz c => Buzz(game, c),
        Command.SelectClue c => SelectClue(game, c),
        Command.HostSelectClue c => HostSelectClue(game, c),
        Command.SubmitWager c => SubmitWager(game, c),
        Command.HostDailyDoubleWager c => HostDailyDoubleWager(game, c),
        Command.SubmitAnswer c => SubmitAnswer(game, c),
        Command.ChooseBoard c => ChooseBoard(game, c),
        Command.StartGame c => StartGame(game, c),
        Command.Continue => Continue(game),
        Command.OpenBuzzers => OpenBuzzers(game),
        Command.CloseBuzzers => CloseBuzzers(game),
        Command.Judge c => Judge(game, c),
        Command.CancelBuzz => CancelBuzz(game),
        Command.SkipToFinal => SkipToFinal(game),
        Command.CloseWagers => CloseWagers(game),
        Command.CloseAnswers => CloseAnswers(game),
        Command.NewGame => NewGame(game),
        Command.AdjustScore c => AdjustScore(game, c),
        Command.AssignLeader c => AssignLeader(game, c),
        Command.AssignControl c => AssignControl(game, c),
        Command.RemovePlayer c => RemovePlayer(game, c),
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unknown command."),
    };

    /// <summary>Returns the most the team can wager now if they have anything to wager on.</summary>
    public static int? WagerLimit(GameState game, Team team) => game.Phase switch
    {
        Phase.DailyDoubleWager p when p.Team == team.Id => Math.Max(team.Score, game.Board.HighestValue),
        Phase.FinalWagering => Math.Max(team.Score, MinimumFinalWagerLimit),
        _ => null,
    };

    private static Result<GameState, Rejection> Join(GameState game, Command.Join c)
    {
        var name = CleanName(c.Name);
        if (IsBlank(name)) return Rejection.NameRequired;
        if (name.Length > MaxNameLength) return Rejection.NameTooLong;
        if (game.FindPlayer(c.Player) is not null) return Rejection.AlreadyJoined;
        if (game.Players.Exists(p => SameName(p.Name, name))) return Rejection.NameTaken;
        return game with { Players = game.Players.Add(new Player(c.Player, name)) };
    }

    /// <summary>
    /// Create a team led by the player, who leaves their old team. 
    /// The name/colour of the team can be reused if they were its only player.
    /// </summary>
    private static Result<GameState, Rejection> CreateTeam(GameState game, Command.CreateTeam c)
    {
        var name = CleanName(c.Name);
        if (game.FindPlayer(c.Player) is null) return Rejection.UnknownPlayer;
        if (game.Phase is not Phase.Lobby) return Rejection.TeamsLocked;
        if (IsBlank(name)) return Rejection.NameRequired;
        if (name.Length > MaxNameLength) return Rejection.NameTooLong;
        if (!Enum.IsDefined(c.Colour)) return Rejection.UnknownColour;
        var left = LeaveTeam(game, c.Player);
        if (left.Teams.Exists(t => SameName(t.Name, name))) return Rejection.TeamNameTaken;
        if (left.Teams.Exists(t => t.Colour == c.Colour)) return Rejection.TeamColourTaken;
        var team = new Team(Id: c.Team, Name: name, Colour: c.Colour, Members: [c.Player], Leader: c.Player, Score: 0);
        return left with { Teams = left.Teams.Add(team) };
    }

    private static Result<GameState, Rejection> ChangeTeamColour(GameState game, Command.ChangeTeamColour c)
    {
        if (game.Phase is not Phase.Lobby) return Rejection.TeamsLocked;
        var team = game.TeamOf(c.Player);
        if (team is null) return Rejection.NotOnTeam;
        if (team.Leader != c.Player) return Rejection.NotLeader;
        if (!Enum.IsDefined(c.Colour)) return Rejection.UnknownColour;
        if (game.Teams.Exists(t => t.Id != team.Id && t.Colour == c.Colour)) return Rejection.TeamColourTaken;
        return game.WithTeam(team with { Colour = c.Colour });
    }

    private static Result<GameState, Rejection> JoinTeam(GameState game, Command.JoinTeam c)
    {
        if (game.FindPlayer(c.Player) is null) return Rejection.UnknownPlayer;
        if (game.FindTeam(c.Team) is null) return Rejection.UnknownTeam;
        var current = game.TeamOf(c.Player);
        if (current?.Id == c.Team) return game;
        if (current is not null && game.Phase is not Phase.Lobby) return Rejection.AlreadyOnTeam;
        var left = LeaveTeam(game, c.Player);
        var team = left.FindTeam(c.Team)!;
        return left.WithTeam(team with { Members = team.Members.Add(c.Player) });
    }

    /// <summary>
    /// Take the player off their team. 
    /// Leadership passes to the member who joined the team earliest.
    /// Teams with no players are removed.
    /// </summary>
    private static GameState LeaveTeam(GameState game, PlayerId player)
    {
        var team = game.TeamOf(player);
        if (team is null) return game;
        var members = team.Members.Remove(player);
        if (members.IsEmpty) return game with { Teams = game.Teams.Remove(team) };
        var leader = team.Leader == player ? members[0] : team.Leader;
        return game.WithTeam(team with { Members = members, Leader = leader });
    }

    private static Result<GameState, Rejection> AssignLeader(GameState game, Command.AssignLeader c)
    {
        var team = game.FindTeam(c.Team);
        if (team is null) return Rejection.UnknownTeam;
        if (!team.Members.Contains(c.Player)) return Rejection.NotOnTeam;
        return game.WithTeam(team with { Leader = c.Player });
    }

    private static Result<GameState, Rejection> AssignControl(GameState game, Command.AssignControl c)
    {
        if (game.Phase is not Phase.Board) return Rejection.WrongPhase;
        if (game.FindTeam(c.Team) is null) return Rejection.UnknownTeam;
        return game with { Control = c.Team };
    }

    private static Result<GameState, Rejection> AdjustScore(GameState game, Command.AdjustScore c)
    {
        var team = game.FindTeam(c.Team);
        if (team is null) return Rejection.UnknownTeam;
        var score = (long)team.Score + c.Delta;
        if (Math.Abs(score) > MaxAdjustedScore) return Rejection.ScoreOutOfRange;
        var adjusted = team with { Score = (int)score };
        var scored = game.WithTeam(adjusted);

        // A lower score can lower the team's Final wager limit, so that a wager already placed would be over it.
        if (scored.Phase is not Phase.FinalWagering p || !p.Wagers.TryGetValue(team.Id, out var wager)) return scored;
        var limit = WagerLimit(scored, adjusted) ?? 0;
        return wager <= limit ? scored : scored with { Phase = p with { Wagers = p.Wagers.SetItem(team.Id, limit) } };
    }

    /// <summary>
    /// Remove the player from the game and from their team.
    /// Once the game has started, removing a team's only player also removes the team and its score, so the host has
    /// to confirm that the team goes too.
    /// </summary>
    private static Result<GameState, Rejection> RemovePlayer(GameState game, Command.RemovePlayer c)
    {
        if (game.FindPlayer(c.Player) is not { } player) return Rejection.UnknownPlayer;
        if (IsInPlay(game.Phase, c.Player)) return Rejection.PlayerInPlay;
        var removed = game with { Players = game.Players.Remove(player), BuzzLockouts = game.BuzzLockouts.Remove(c.Player) };
        if (game.Phase is Phase.Lobby || game.TeamOf(c.Player) is not { Members.Count: 1 } team) return LeaveTeam(removed, c.Player);
        if (!c.AlsoRemoveTeam) return Rejection.OnlyTeamMember;
        if (IsInPlay(game.Phase, team.Id)) return Rejection.TeamInPlay;
        return RemoveTeam(removed, team);
    }

    private static bool IsInPlay(Phase phase, PlayerId player) => phase switch
    {
        Phase.ClueSelected p => p.SelectedBy == player,
        Phase.Answering p => p.Player == player,
        _ => false,
    };

    private static bool IsInPlay(Phase phase, TeamId team) => phase switch
    {
        Phase.FirstPickDraw p => p.Team == team,
        Phase.ClueSelected p => p.Team == team,
        Phase.Answering p => p.Team == team,
        Phase.DailyDoubleWager p => p.Team == team,
        Phase.DailyDoubleAnswering p => p.Team == team,
        Phase.Revealed p => p.Correct?.Team == team || p.DailyDouble?.Team == team,
        Phase.FinalJudging p => p.Pending.Exists(e => e.Team == team) || p.Judged.Exists(r => r.Entry.Team == team),
        Phase.FinalVerdict p => p.Pending.Exists(e => e.Team == team) || p.Judged.Exists(r => r.Entry.Team == team),
        Phase.GameOver p => p.Results.Exists(r => r.Entry.Team == team),
        _ => false,
    };

    /// <summary>Remove the team. Control passes to the team after it, or the first team when it was last.</summary>
    private static GameState RemoveTeam(GameState game, Team team)
    {
        var index = game.Teams.IndexOf(team);
        var teams = game.Teams.RemoveAt(index);
        var control = game.Control != team.Id ? game.Control : teams.IsEmpty ? null : teams[index % teams.Count].Id;
        return game with { Teams = teams, Control = control };
    }

    private static Result<GameState, Rejection> ChooseBoard(GameState game, Command.ChooseBoard c)
    {
        if (game.Phase is not Phase.Lobby) return Rejection.WrongPhase;
        var board = game.Catalog.FirstOrDefault(b => b.Id == c.BoardId);
        if (board is null) return Rejection.UnknownBoard;
        return game with { Board = board };
    }

    private static Result<GameState, Rejection> StartGame(GameState game, Command.StartGame c)
    {
        if (game.Phase is not Phase.Lobby) return Rejection.WrongPhase;
        if (game.Teams.IsEmpty) return Rejection.NoTeams;
        if (!game.Board.Contains(c.DailyDouble)) return Rejection.UnknownClue;
        var index = Math.Clamp((int)(c.Roll * game.Teams.Count), 0, game.Teams.Count - 1);
        var first = game.Teams[index].Id;
        return game with { Control = first, DailyDouble = c.DailyDouble, Phase = new Phase.FirstPickDraw(first) };
    }

    private static Result<GameState, Rejection> Continue(GameState game) => game.Phase switch
    {
        Phase.FirstPickDraw => game with { Phase = new Phase.Board() },
        Phase.ClueSelected p when p.Clue == game.DailyDouble =>
            game with { Phase = new Phase.DailyDoubleWager(p.Clue, p.Team) },
        Phase.ClueSelected p => game with { Phase = new Phase.Reading(p.Clue) },
        Phase.Revealed when game.UsedClues.Count < game.Board.ClueCount => game with { Phase = new Phase.Board() },
        Phase.Revealed => game with { Phase = new Phase.FinalCategory() },
        Phase.FinalCategory => game with { Phase = new Phase.FinalWagering(ImmutableDictionary<TeamId, int>.Empty) },
        Phase.FinalVerdict { Pending.IsEmpty: true } p => game with { Phase = new Phase.GameOver(p.Judged) },
        Phase.FinalVerdict p => game with { Phase = new Phase.FinalJudging(p.Pending, p.Judged) },
        _ => Rejection.WrongPhase,
    };

    private static Result<GameState, Rejection> SelectClue(GameState game, Command.SelectClue c)
    {
        if (game.Phase is not Phase.Board) return Rejection.WrongPhase;
        if (game.TeamOf(c.Player) is not { } team || team.Id != game.Control) return Rejection.NotInControl;
        return Select(game, c.Clue, c.Player, team.Id);
    }

    private static Result<GameState, Rejection> HostSelectClue(GameState game, Command.HostSelectClue c)
    {
        if (game.Phase is not Phase.Board || game.Control is not { } team) return Rejection.WrongPhase;
        return Select(game, c.Clue, selectedBy: null, team);
    }

    private static Result<GameState, Rejection> Select(GameState game, ClueRef clue, PlayerId? selectedBy, TeamId team)
    {
        if (!game.Board.Contains(clue)) return Rejection.UnknownClue;
        if (game.UsedClues.Contains(clue)) return Rejection.ClueUsed;
        return game with
        {
            UsedClues = game.UsedClues.Add(clue),
            Phase = new Phase.ClueSelected(clue, selectedBy, team),
        };
    }

    private static Result<GameState, Rejection> OpenBuzzers(GameState game) => game.Phase switch
    {
        Phase.Reading p => game with { Phase = new Phase.BuzzersOpen(p.Clue, []) },
        _ => Rejection.WrongPhase,
    };

    private static Result<GameState, Rejection> CloseBuzzers(GameState game) => game.Phase switch
    {
        Phase.BuzzersOpen p => game with { Phase = new Phase.Revealed(p.Clue, Correct: null) },
        _ => Rejection.WrongPhase,
    };

    /// <summary>
    /// Buzzing while a clue is up but before buzzers are open locks the player out for a moment, 
    /// so the game state changes even though it doesn't win the buzz.
    /// </summary>
    private static Result<GameState, Rejection> Buzz(GameState game, Command.Buzz c)
    {
        if (game.TeamOf(c.Player) is not { } team) return Rejection.NotOnTeam;
        switch (game.Phase)
        {
            case Phase.BuzzersOpen p:
                if (p.LockedOut.Contains(team.Id)) return Rejection.TeamLockedOut;
                if (game.BuzzLockouts.TryGetValue(c.Player, out var until) && c.ReceivedAt < until) return Rejection.TooEarly;
                return game with { Phase = new Phase.Answering(p.Clue, c.Player, team.Id, p.LockedOut) };
            case Phase.Answering p when p.LockedOut.Contains(team.Id):
                return Rejection.TeamLockedOut;
            case Phase.Reading or Phase.Answering:
                return game with { BuzzLockouts = game.BuzzLockouts.SetItem(c.Player, c.ReceivedAt + EarlyBuzzLockout) };
            default:
                return Rejection.WrongPhase;
        }
    }

    private static Result<GameState, Rejection> Judge(GameState game, Command.Judge c) => game.Phase switch
    {
        Phase.Answering p => JudgeBuzzedAnswer(game, p, c.Correct),
        Phase.DailyDoubleAnswering p => JudgeDailyDouble(game, p, c.Correct),
        Phase.FinalJudging p => JudgeFinalAnswer(game, p, c.Correct),
        _ => Rejection.WrongPhase,
    };

    private static Result<GameState, Rejection> CancelBuzz(GameState game) => game.Phase switch
    {
        Phase.Answering p => game with { Phase = new Phase.BuzzersOpen(p.Clue, p.LockedOut) },
        _ => Rejection.WrongPhase,
    };

    private static GameState JudgeBuzzedAnswer(GameState game, Phase.Answering p, bool correct)
    {
        var team = game.FindTeam(p.Team)!;
        var value = game.Board[p.Clue].Value;
        if (correct)
        {
            return game.WithTeam(team with { Score = team.Score + value }) with
            {
                Control = team.Id,
                Phase = new Phase.Revealed(p.Clue, new Answerer(team.Id, p.Player)),
            };
        }

        var penalised = game.WithTeam(team with { Score = team.Score - (int)Math.Round(value * WrongAnswerPenalty) });
        var lockedOut = p.LockedOut.Add(team.Id);
        Phase next = penalised.Teams.TrueForAll(t => lockedOut.Contains(t.Id))
            ? new Phase.Revealed(p.Clue, Correct: null)
            : new Phase.BuzzersOpen(p.Clue, lockedOut);
        return penalised with { Phase = next };
    }

    private static GameState JudgeDailyDouble(GameState game, Phase.DailyDoubleAnswering p, bool correct)
    {
        var team = game.FindTeam(p.Team)!;
        var score = correct ? team.Score + p.Wager : team.Score - p.Wager;
        return game.WithTeam(team with { Score = score }) with
        {
            Phase = new Phase.Revealed(p.Clue, correct ? new Answerer(team.Id, Player: null) : null, new TeamWager(team.Id, p.Wager)),
        };
    }

    private static GameState JudgeFinalAnswer(GameState game, Phase.FinalJudging p, bool correct)
    {
        var entry = p.Pending[0];
        var team = game.FindTeam(entry.Team)!;
        var score = correct ? team.Score + entry.Wager : team.Score - entry.Wager;
        var judged = p.Judged.Add(new FinalResult(entry, correct));
        var pending = p.Pending.RemoveAt(0);
        return game.WithTeam(team with { Score = score }) with { Phase = new Phase.FinalVerdict(pending, judged) };
    }

    private static Result<GameState, Rejection> SubmitWager(GameState game, Command.SubmitWager c)
    {
        if (game.TeamOf(c.Player) is not { } team) return Rejection.NotOnTeam;
        if (game.Phase is Phase.DailyDoubleWager dd && dd.Team != team.Id) return Rejection.NotInControl;
        if (WagerLimit(game, team) is null) return Rejection.WrongPhase;
        if (team.Leader != c.Player) return Rejection.NotLeader;
        return PlaceWager(game, team, c.Amount);
    }

    private static Result<GameState, Rejection> HostDailyDoubleWager(GameState game, Command.HostDailyDoubleWager c)
    {
        if (game.Phase is not Phase.DailyDoubleWager p) return Rejection.WrongPhase;
        return PlaceWager(game, game.FindTeam(p.Team)!, c.Amount);
    }

    private static Result<GameState, Rejection> PlaceWager(GameState game, Team team, int amount)
    {
        if (WagerLimit(game, team) is not { } limit) return Rejection.WrongPhase;
        if (amount < 0 || amount > limit) return Rejection.WagerOutOfRange;
        return game.Phase switch
        {
            Phase.DailyDoubleWager p => game with { Phase = new Phase.DailyDoubleAnswering(p.Clue, p.Team, amount) },
            Phase.FinalWagering p => game with { Phase = p with { Wagers = p.Wagers.SetItem(team.Id, amount) } },
            _ => Rejection.WrongPhase,
        };
    }

    private static Result<GameState, Rejection> SubmitAnswer(GameState game, Command.SubmitAnswer c)
    {
        if (game.Phase is not Phase.FinalClue p) return Rejection.WrongPhase;
        if (game.TeamOf(c.Player) is not { } team) return Rejection.NotOnTeam;
        if (team.Leader != c.Player) return Rejection.NotLeader;
        var answer = c.Answer.Trim();
        if (answer.Length == 0) return Rejection.AnswerRequired;
        if (answer.Length > MaxAnswerLength) return Rejection.AnswerTooLong;
        return game with { Phase = p with { Answers = p.Answers.SetItem(team.Id, answer) } };
    }

    private static Result<GameState, Rejection> SkipToFinal(GameState game) => game.Phase switch
    {
        Phase.Board => game with { Phase = new Phase.FinalCategory() },
        _ => Rejection.WrongPhase,
    };

    /// <summary>
    /// Close Final Jeopardy wagers. 
    /// No wager counts as zero, and a wager above the team's limit is clamped.
    /// </summary>
    private static Result<GameState, Rejection> CloseWagers(GameState game)
    {
        if (game.Phase is not Phase.FinalWagering p) return Rejection.WrongPhase;
        var wagers = game.Teams.ToImmutableDictionary(t => t.Id, t => p.Wagers.GetValueOrDefault(t.Id));
        return game with { Phase = new Phase.FinalClue(wagers, ImmutableDictionary<TeamId, string>.Empty) };
    }

    /// <summary>Close Final Jeopardy answers. Entries are judged from the lowest score up.</summary>
    private static Result<GameState, Rejection> CloseAnswers(GameState game)
    {
        if (game.Phase is not Phase.FinalClue p) return Rejection.WrongPhase;
        var pending = game.Teams
            .Where(t => p.Wagers.ContainsKey(t.Id))
            .OrderBy(t => t.Score)
            .Select(t => new FinalEntry(t.Id, p.Wagers[t.Id], p.Answers.GetValueOrDefault(t.Id, "")))
            .ToImmutableList();
        if (pending.IsEmpty) return game with { Phase = new Phase.GameOver([]) };
        return game with { Phase = new Phase.FinalJudging(pending, []) };
    }

    private static Result<GameState, Rejection> NewGame(GameState game) => game.Phase is Phase.GameOver
        ? game with
        {
            Teams = game.Teams.ConvertAll(t => t with { Score = 0 }),
            UsedClues = [],
            Control = null,
            DailyDouble = null,
            BuzzLockouts = [],
            Phase = new Phase.Lobby(),
        }
        : Rejection.WrongPhase;

    /// <summary>Returns the trimmed name, with each run of whitespace as a single space.</summary>
    private static string CleanName(string name) =>
        string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // Zero-width characters count as blank to avoid a name appearing empty.
    private static bool IsBlank(string name) =>
        name.All(ch => char.IsWhiteSpace(ch) || char.GetUnicodeCategory(ch) == UnicodeCategory.Format);

    private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
