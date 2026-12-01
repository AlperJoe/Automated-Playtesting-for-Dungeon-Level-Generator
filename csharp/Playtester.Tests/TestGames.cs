// A second game definition for the tests, so they show that the core works
// with games other than MiniDungeons. Same as tests/test_games.cpp.

using System.Collections.Generic;
using Playtester.Core;

namespace Playtester.Tests
{
    public static class TestGames
    {
        static ObjectDef Ground(string id, char symbol, List<string> tags, bool blocks)
        {
            return new ObjectDef
            {
                Id = id, Name = id, Category = Category.Environment, Layer = Layer.Ground,
                Symbol = symbol, Blocks = blocks, GeneratorTags = tags,
            };
        }

        static ObjectDef Thing(string id, char symbol, Category category, string tag)
        {
            return new ObjectDef
            {
                Id = id, Name = id, Category = category, Layer = Layer.Thing,
                Symbol = symbol, GeneratorTags = new List<string> { tag },
            };
        }

        public static GameDefinition BspTestDefinition()
        {
            var g = new GameDefinition { Id = "bsp_test", Name = "BSP test" };

            // The order matters when a tile has several tags: the first object
            // wins. It matches the playtester before the tool work: door, wall,
            // floor, and spawn, exit, player, enemy, item.
            ObjectDef floor = Ground("floor", '.', new List<string> { "level.F", "level.O" }, false);
            floor.DefaultGround = true;
            ObjectDef player = Thing("player", '@', Category.MainCharacter, "entities.P");
            player.HeroStart = true;

            g.Objects = new List<ObjectDef>
            {
                Ground("door", '+', new List<string> { "level.D" }, false),
                Ground("wall", '#', new List<string> { "level.W" }, true),
                floor,
                Thing("spawn", 's', Category.Environment, "entities.S"),
                Thing("exit", 'X', Category.Environment, "entities.E"),
                player,
                Thing("enemy", 'e', Category.Threat, "entities.N"),
                Thing("item", 'i', Category.Supplement, "entities.I"),
            };

            g.Goal.Win.Add(new Condition(ConditionKind.OnObject, "exit", "", 0, "Reach the exit."));
            g.Goal.Checks.Add(new Check { Id = "connectivity", Label = "Connectivity", Kind = CheckKind.Connectivity });

            g.Generator.Script = "roguelike.lvs";
            g.Generator.TryLimit = Def.Number("tries", "Tries", 1, 1, 1);
            return g;
        }
    }
}
