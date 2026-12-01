// A game definition: MiniDungeons, from Liapis, Holmgard, Yannakakis and
// Togelius (2015), "Procedural Personas as Critics for Dungeon Generation".
//
// The rules follow the paper and the game code of the MiniDungeons 1
// repository (github.com/sentientdesigns/minidungeons): the hero starts with
// 40 HP, a monster deals 5 to 14 damage and dies, a potion heals 10 up to
// 40, a treasure adds 1. The symbols are the characters of that repository's
// level files. The generator limits come from measuring its 11 levels.
//
// The game's core rules are fixed here: the designer sees them but cannot
// change them, because changing them would make a different game. The map
// size, the hero's HP, the damage, the healing, the treasure value and how many
// monsters, treasures and potions a level has are such rules. The designer
// changes the walls and the goals (the checks). The C++ definition in
// src/games/minidungeons.cpp is the frozen first version and still lets the
// designer change the rules; the values themselves are the same.

using System.Collections.Generic;
using static Playtester.Core.Def;

namespace Playtester.Core.Games
{
    // Every game the tool knows (C++: all_games()).
    public static class GameList
    {
        public static List<GameDefinition> All()
        {
            return new List<GameDefinition> { MiniDungeons.Create() };
        }
    }

    public static class MiniDungeons
    {
        public static GameDefinition Create()
        {
            var g = new GameDefinition
            {
                Id = "minidungeons",
                Name = "MiniDungeons",
                Description = "A turn-based dungeon on a small grid. The hero walks from the entrance " +
                              "to the exit, fighting monsters, collecting treasure and drinking potions.",
                Tagline = "Twelve by twelve. Eight monsters. One exit.",
            };

            // ── Environment ─────────────────────────────────────────────────
            var map = new ObjectDef
            {
                Id = "map",
                Name = "Map",
                Description = "The size of the level in tiles. Every MiniDungeons level is 12 by 12.",
                Category = Category.Environment,
                Properties =
                {
                    Fixed(Bound(Number("width", "Width", 12, 8, 20,
                                       "Tiles from left to right. Every MiniDungeons level is 12 tiles wide. " +
                                       "A rule of MiniDungeons."), "map_width")),
                    Fixed(Bound(Number("height", "Height", 12, 8, 20,
                                       "Tiles from top to bottom. Every MiniDungeons level is 12 tiles high. " +
                                       "A rule of MiniDungeons."), "map_height")),
                },
            };

            var floor = new ObjectDef
            {
                Id = "floor",
                Name = "Floor",
                Description = "An empty tile the hero can walk on.",
                Category = Category.Environment,
                Layer = Layer.Ground,
                Symbol = '.',
                Look = new Look(0x363E54, Shape.Fill),
                DefaultGround = true,
                GeneratorTags = { "level.floor" },
            };

            var wall = new ObjectDef
            {
                Id = "wall",
                Name = "Wall",
                Description = "Blocks movement.",
                Category = Category.Environment,
                Layer = Layer.Ground,
                Symbol = '#',
                Look = new Look(0x0D1018, Shape.Fill),
                Blocks = true,
                GeneratorTags = { "level.wall" },
                Placement =
                {
                    Bound(AmountRange("count", "Walls", 54, 76, 0, 200,
                                      "How many tiles are walls. With Random, each level picks a number " +
                                      "in the range. The paper levels have 54 to 76 walls out of 144 tiles."),
                          "walls"),
                },
            };

            var entrance = new ObjectDef
            {
                Id = "entrance",
                Name = "Entrance",
                Description = "The hero starts here.",
                Category = Category.Environment,
                Layer = Layer.Thing,
                Symbol = 'E',
                Look = new Look(0x7CC576, Shape.Circle, "entrance"),
                HeroStart = true,
                GeneratorTags = { "entities.entrance" },
                Placement = { Fixed(Number("count", "Count", 1, 1, 1, "A level has one entrance. A rule of MiniDungeons.")) },
            };

            var exit = new ObjectDef
            {
                Id = "exit",
                Name = "Exit",
                Description = "Reaching it wins the level.",
                Category = Category.Environment,
                Layer = Layer.Thing,
                Symbol = 'X',
                Look = new Look(0xB392F0, Shape.Diamond, "exit"),
                GeneratorTags = { "entities.exit" },
                Placement = { Fixed(Number("count", "Count", 1, 1, 1, "A level has one exit. A rule of MiniDungeons.")) },
            };

            // ── Main character ──────────────────────────────────────────────
            var hero = new ObjectDef
            {
                Id = "hero",
                Name = "Hero",
                Description = "Starts at the entrance and moves one tile per turn.",
                Category = Category.MainCharacter,
                Look = new Look(0xA8F0A0, Shape.Circle, "hero"),
                Properties =
                {
                    Fixed(Number("hp", "Start HP", 40, 1, 100,
                                 "The hero starts with 40 hit points and dies at 0. A rule of MiniDungeons.")),
                    Fixed(Number("max_hp", "Max HP", 40, 1, 100,
                                 "Potions never heal the hero above 40 HP. A rule of MiniDungeons.")),
                    Fixed(Choice("moves", "Movement", new[] { "1 tile, 4 directions" }, 0,
                                 "Each turn the hero moves one tile up, down, left or right. A rule of MiniDungeons.")),
                },
            };

            // ── Threat ──────────────────────────────────────────────────────
            var monster = new ObjectDef
            {
                Id = "monster",
                Name = "Monster",
                Description = "Does not move. When the hero steps on it, it deals damage and dies.",
                Category = Category.Threat,
                Layer = Layer.Thing,
                Symbol = 'm',
                Look = new Look(0xE5534B, Shape.Triangle, "monster"),
                GeneratorTags = { "entities.monster" },
                Properties =
                {
                    Fixed(AmountRange("damage", "Damage", 5, 14, 0, 40,
                                      "Each monster deals a random 5 to 14 damage when the hero steps on it. " +
                                      "A rule of MiniDungeons.")),
                },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("hp", "damage", -1), RemoveSelf()) },
                Placement =
                {
                    Fixed(Bound(Number("count", "Count", 8, 0, 20,
                                       "Every MiniDungeons level has 8 monsters (only map9 of the paper levels has 7). " +
                                       "A rule of MiniDungeons."), "monsters")),
                },
            };

            // ── Supplement / items ──────────────────────────────────────────
            var treasure = new ObjectDef
            {
                Id = "treasure",
                Name = "Treasure",
                Description = "Picked up when the hero steps on it. It only raises the treasure count.",
                Category = Category.Supplement,
                Layer = Layer.Thing,
                Symbol = 'r',
                Look = new Look(0xF2C14E, Shape.Square, "treasure"),
                GeneratorTags = { "entities.treasure" },
                Properties = { Fixed(Number("value", "Value", 1, 1, 1, "Each treasure adds 1 to the treasure count. A rule of MiniDungeons.")) },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("treasures", "value"), RemoveSelf()) },
                Placement =
                {
                    Fixed(Bound(Number("count", "Count", 7, 0, 20,
                                       "Every MiniDungeons level has 7 treasures. A rule of MiniDungeons."), "treasures")),
                },
            };

            var potion = new ObjectDef
            {
                Id = "potion",
                Name = "Potion",
                Description = "Drunk when the hero steps on it. It heals, up to Max HP.",
                Category = Category.Supplement,
                Layer = Layer.Thing,
                Symbol = 'p',
                Look = new Look(0x5CC8E6, Shape.Circle, "potion"),
                GeneratorTags = { "entities.potion" },
                Properties =
                {
                    Fixed(Number("heal", "Heal", 10, 0, 40,
                                 "A potion heals 10 HP, but never above 40. A rule of MiniDungeons.")),
                },
                Behaviors = { new Behavior(Trigger.OnEnter, ChangeStat("hp", "heal"), RemoveSelf()) },
                Placement =
                {
                    Fixed(Bound(Number("count", "Count", 4, 0, 20,
                                       "Every MiniDungeons level has 4 potions. A rule of MiniDungeons."), "potions")),
                },
            };

            g.Objects = new List<ObjectDef> { map, floor, wall, entrance, exit, hero, monster, treasure, potion };

            g.Stats = new List<Stat>
            {
                new Stat("hp", "HP", "hero", "hp", "max_hp"),
                new Stat("max_hp", "Max HP", "hero", "max_hp", ""),
                new Stat("treasures", "Treasures", "", "", ""),
            };

            // ── Goal ────────────────────────────────────────────────────────
            g.Goal.Win.Add(new Condition(ConditionKind.OnObject, "exit", "", 0, "The hero reaches the exit."));
            g.Goal.Lose.Add(new Condition(ConditionKind.StatAtMost, "", "hp", 0, "The hero's HP drops to 0."));

            var connectivity = new Check
            {
                Id = "connectivity",
                Label = "Everything reachable",
                Help = "Every monster, treasure, potion and the exit can be reached from the entrance.",
                Hint = "Lower the number of walls, so fewer tiles are cut off.",
                Kind = CheckKind.Connectivity,
                Settings = { Fixed(Toggle("enabled", "On", true, "Always on.")) },
            };

            var distance = new Check
            {
                Id = "distance",
                Label = "Entrance to exit",
                Help = "The shortest path from the entrance to the exit must be at least this many " +
                       "steps. In the paper levels it is 14 to 34.",
                Hint = "Lower the minimum distance, or change the number of walls.",
                Kind = CheckKind.Distance,
                Settings =
                {
                    Toggle("enabled", "On", true),
                    Number("min", "At least", 14, 1, 60, "The shortest path must have at least this many steps."),
                },
            };

            var threats = new Check
            {
                Id = "threats_on_way",
                Label = "Monsters on the way",
                Help = "The fewest monsters the hero must fight to reach the exit. " +
                       "In the paper levels it is 0 to 4.",
                Hint = "Widen the allowed range, or change the number of walls.",
                Kind = CheckKind.ThreatsOnWay,
                Settings =
                {
                    Toggle("enabled", "On", false),
                    Number("min", "At least", 0, 0, 20),
                    Number("max", "At most", 4, 0, 20),
                },
            };

            var survival = new Check
            {
                Id = "survival",
                Label = "Hero can survive to the exit",
                Help = "There is a way from the entrance to the exit on which the hero stays alive. " +
                       "The solver looks at every way, with potions, and counts monster damage as chosen below.",
                Hint = "Change the number of walls, so the generator makes other layouts, or count monster " +
                       "damage as Fair fight.",
                Kind = CheckKind.Survival,
                Settings =
                {
                    Toggle("enabled", "On", true),
                    Choice("random", "Monster damage", new[] { "Fate", "Fortune", "Fair fight", "Doom" }, 0,
                           "Fate rolls each monster's damage once when the level starts, like the real game, so " +
                           "the answer is the game that will be played for this level. Fortune counts every " +
                           "monster as 5, the least it can deal. Fair fight counts 9, the middle of 5 to 14. " +
                           "Doom counts 14, the most. With Doom, one of the 11 paper levels (map8) cannot be " +
                           "survived."),
                },
            };

            var testGoals = new Check
            {
                Id = "test_goals",
                Label = "Test goals",
                Help = "Goals the designer picks, for example \"collect 2 treasures and reach the " +
                       "exit\". Agents test whether they can be reached. Comes with agents.",
                Kind = CheckKind.TestGoals,
                NeedsAgents = true,
            };

            g.Goal.Checks = new List<Check> { connectivity, distance, threats, survival, testGoals };

            // ── Generator and level files ───────────────────────────────────
            g.Generator.Script = "minidungeons.lvs";
            g.Generator.TryLimit = Number("tries", "Tries", 50, 1, 500,
                                          "How many seeds to try before giving up. Each try makes a new " +
                                          "level and runs the checks.");

            g.LevelDir = "minidungeons";
            for (int i = 0; i <= 10; ++i) g.LevelFiles.Add("map" + i + ".txt");
            return g;
        }
    }
}
