using Jeopardy.Server.Game;
using Jeopardy.Shared;
using Shouldly;

namespace Jeopardy.Tests.Rules;

/// <summary>Game with four players on two teams: Red (P1 leads, P2) and Blue (P3 leads, P4).</summary>
internal static class RulesHarness
{
    public static readonly PlayerId P1 = new(Guid.NewGuid());
    public static readonly PlayerId P2 = new(Guid.NewGuid());
    public static readonly PlayerId P3 = new(Guid.NewGuid());
    public static readonly PlayerId P4 = new(Guid.NewGuid());
    public static readonly TeamId Red = new(Guid.NewGuid());
    public static readonly TeamId Blue = new(Guid.NewGuid());

    public static readonly DateTimeOffset T0 = new(2026, 12, 12, 20, 0, 0, TimeSpan.Zero);

    public static readonly ClueRef A100 = new(0, 0);
    public static readonly ClueRef A200DailyDouble = new(0, 1);
    public static readonly ClueRef B100 = new(1, 0);
    public static readonly ClueRef B200 = new(1, 1);

    public static readonly BoardDefinition Board = new(
        "test",
        "Test board",
        [
            new Category("A", [new Clue(100, "a1", "A one"), new Clue(200, "a2", "A two")]),
            new Category("B", [new Clue(100, "b1", "B one"), new Clue(200, "b2", "B two")]),
        ],
        new FinalClue("F", "final prompt", "Final answer"));

    public static GameState Lobby() =>
        GameState.New([Board]).Apply(
            new Command.Join(P1, "Ann"),
            new Command.Join(P2, "Bob"),
            new Command.Join(P3, "Cat"),
            new Command.Join(P4, "Dan"),
            new Command.CreateTeam(P1, Red, "Red", TeamColour.Red),
            new Command.JoinTeam(P2, Red),
            new Command.CreateTeam(P3, Blue, "Blue", TeamColour.Blue),
            new Command.JoinTeam(P4, Blue));

    /// <summary>Returns a started game on the board, with Red in control and the Daily Double on A200.</summary>
    public static GameState OnBoard() => Lobby().Apply(new Command.StartGame(Roll: 0, A200DailyDouble), new Command.Continue());

    /// <summary>Returns a game with buzzers open on A100, picked by Red.</summary>
    public static GameState BuzzersOpen() =>
        OnBoard().Apply(new Command.SelectClue(P1, A100), new Command.Continue(), new Command.OpenBuzzers());

    public static GameState Apply(this GameState game, params Command[] commands)
    {
        foreach (var command in commands)
        {
            GameRules.Apply(game, command).TryGetValue(out var next, out var rejection)
                .ShouldBeTrue($"{command} was rejected: {rejection}");
            game = next;
        }

        return game;
    }

    public static Rejection Rejects(this GameState game, Command command)
    {
        GameRules.Apply(game, command).TryGetValue(out _, out var rejection).ShouldBeFalse($"{command} was accepted");
        return rejection;
    }

    public static Team Team(this GameState game, TeamId team) => game.FindTeam(team).ShouldNotBeNull();
}
