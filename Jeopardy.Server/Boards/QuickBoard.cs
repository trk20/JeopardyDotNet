using Jeopardy.Server.Game;

namespace Jeopardy.Server.Boards;

/// <summary>Four-clue board for trying out a whole game quickly.</summary>
public static class QuickBoard
{
    public static BoardDefinition Board { get; } = new(
        Id: "quick",
        Title: "Quick game",
        Categories:
        [
            new("Numbers",
            [
                new(100, "The number of sides on a hexagon.", "Six"),
                new(200, "The number of minutes in three hours.", "180", DailyDouble: true),
            ]),
            new("Colours",
            [
                new(100, "Mixing blue and yellow paint gives this colour.", "Green"),
                new(200, "Mixing red and white paint gives this colour.", "Pink"),
            ]),
        ],
        Final: new("Calendar", "The number of days in a leap year.", "366"));
}
