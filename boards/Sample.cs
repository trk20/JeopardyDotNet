using Jeopardy.Server.Game;

namespace Jeopardy.Boards;

public sealed class SampleBoard : IBoard
{
    public BoardDefinition Definition { get; } = new(
        Id: "sample",
        Title: "General knowledge",
        Categories:
        [
            new("Cake",
            [
                new(200, "This German classic layers chocolate sponge with cherries and whipped cream.", "Black Forest cake"),
                new(400, "The icing on a carrot cake is traditionally made with this.", "Cream cheese"),
                new(600, "This coffee-soaked Italian dessert has a name that means \"pick me up\".", "Tiramisu"),
                new(800, "This Viennese chocolate cake hides a layer of apricot jam.", "Sachertorte"),
                new(1000, "This American sponge uses egg whites, but no yolks or butter.", "Angel food cake"),
            ]),
            new("Potatoes",
            [
                new(200, "Quebec's best-known dish covers fries with gravy and this.", "Cheese curds"),
                new(400, "Potatoes were first farmed in this mountain range.", "The Andes"),
                new(600, "Add a zinc nail and a copper coin, and a potato becomes part of this.", "A battery"),
                new(800, "Potatoes, tomatoes and belladonna all belong to this plant family.", "Nightshade"),
                new(1000, "In 1995, the potato became the first vegetable to be grown here.", "Space"),
            ]),
            new("Turtles",
            [
                new(200, "Turtles have a beak instead of these.", "Teeth"),
                new(400, "The largest living species of turtle.", "The leatherback"),
                new(600, "These Pacific islands take their name from an old Spanish word for tortoise.", "The Galápagos Islands"),
                new(800, "For most turtles, this decides whether an egg hatches as male or female.", "Temperature"),
                new(1000, "Two tortoises flew around this in 1968, months before any human did.", "The Moon"),
            ]),
            new("Going postal",
            [
                new(200, "The Penny Black, issued in Britain in 1840, was the first of these.", "A postage stamp"),
                new(400, "Its riders carried mail between Missouri and California from 1860 to 1861.", "The Pony Express"),
                new(600, "The formal name for the study of stamps.", "Philately"),
                new(800, "Towers with moving arms sent messages across Napoleon's France using this system.", "Semaphore"),
                new(1000, "The only country that doesn't have to put its name on its stamps.", "The United Kingdom"),
            ]),
            new("Death & taxes",
            [
                new(200, "The Grim Reaper traditionally carries this farming tool.", "A scythe"),
                new(400, "This Chicago gangster went to prison for tax evasion in 1932.", "Al Capone"),
                new(600, "In a 1789 letter, this American wrote that nothing is certain except death and taxes.", "Benjamin Franklin"),
                new(800, "England began taxing these in 1696, so some homeowners bricked theirs up.", "Windows"),
                new(1000, "The number on the Death card in a tarot deck.", "Thirteen"),
            ]),
            new("For science",
            [
                new(200, "This fibrous mineral was a popular insulator until it was linked to lung disease.", "Asbestos"),
                new(400, "Multiply an object's mass by its velocity to get this.", "Momentum"),
                new(600, "In 1935, this physicist imagined a cat in a box that was both alive and dead.", "Erwin Schrödinger"),
                new(800, "The layer of dust and broken rock that covers the Moon.", "Regolith"),
                new(1000, "The neurotoxin that makes pufferfish a risky dinner.", "Tetrodotoxin"),
            ]),
        ],
        Final: new(
            "Colours",
            "Isaac Newton is said to have included this colour so that the rainbow would have seven, like the notes in a musical scale.",
            "Indigo"));
}
