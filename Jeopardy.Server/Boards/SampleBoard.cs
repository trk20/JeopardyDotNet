using Jeopardy.Server.Game;

namespace Jeopardy.Server.Boards;

public static class SampleBoard
{
    public static BoardDefinition Board { get; } = new(
        Id: "sample",
        Title: "General knowledge",
        Categories:
        [
            new("Space",
            [
                new(200, "The planet known as the Red Planet.", "Mars"),
                new(400, "The largest planet in our solar system.", "Jupiter"),
                new(600, "The galaxy that contains our solar system.", "The Milky Way"),
                new(800, "The planet with the most extensive ring system.", "Saturn"),
                new(1000, "The first person to walk on the Moon, in 1969.", "Neil Armstrong"),
            ]),
            new("Animals",
            [
                new(200, "The largest animal known to have ever lived.", "The blue whale"),
                new(400, "A group of these birds is called a parliament.", "Owls"),
                new(600, "The largest living bird, which cannot fly.", "The ostrich", DailyDouble: true),
                new(800, "The only mammals capable of sustained flight.", "Bats"),
                new(1000, "This Australian animal's fingerprints are remarkably similar to a human's.", "The koala"),
            ]),
            new("Geography",
            [
                new(200, "The longest river in South America.", "The Amazon"),
                new(400, "The smallest country in the world by area.", "Vatican City"),
                new(600, "The country with the most natural lakes.", "Canada"),
                new(800, "The capital city of Australia.", "Canberra"),
                new(1000, "The largest hot desert in the world.", "The Sahara"),
            ]),
            new("Food & drink",
            [
                new(200, "Guacamole is made mainly from this fruit.", "Avocado"),
                new(400, "This Italian dish layers sheets of pasta with sauce and cheese.", "Lasagna"),
                new(600, "This spice comes from the dried stigmas of a crocus flower.", "Saffron"),
                new(800, "Paella comes from this country.", "Spain"),
                new(1000, "Sake is brewed from this grain.", "Rice"),
            ]),
            new("Science",
            [
                new(200, "H₂O is the chemical formula for this.", "Water"),
                new(400, "The hardest naturally occurring substance.", "Diamond"),
                new(600, "The element whose chemical symbol is Au.", "Gold"),
                new(800, "The force that keeps the planets in orbit around the Sun.", "Gravity"),
                new(1000, "The part of a cell often called its powerhouse.", "The mitochondria"),
            ]),
            new("Inventions",
            [
                new(200, "Alexander Graham Bell patented this device in 1876.", "The telephone"),
                new(400, "The Wright brothers made the first powered flight in one of these in 1903.", "An aeroplane"),
                new(600, "Johannes Gutenberg brought this to Europe around 1440.", "The printing press"),
                new(800, "Tim Berners-Lee proposed this in 1989.", "The World Wide Web"),
                new(1000, "This Scottish scientist discovered penicillin in 1928.", "Alexander Fleming"),
            ]),
        ],
        Final: new(
            "Wonders of the world",
            "The only one of the Seven Wonders of the Ancient World that is still largely standing.",
            "The Great Pyramid of Giza"));
}
