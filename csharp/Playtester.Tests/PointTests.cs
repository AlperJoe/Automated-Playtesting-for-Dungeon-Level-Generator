// Tests for the point on the square (PlayerSquare, PointPlay), the measures it
// is read by (Measures) and the map facts (MapFacts). See the decisions of
// 29 December: a persona's goal measures the price of its preference, against
// the regular player on the same level with the same damage.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        static void TestPriceMeasures()
        {
            Console.WriteLine("a price is read against the regular player on the same level with the same damage");
            GameDefinition game = FixedDamage(9);
            Persona regular = game.FindPersona("regular");
            Playtrace As(GameDefinition g, Level l, string id, ulong seed = 1) => Agents.Play(g, l, seed, g.FindPersona(id));

            // A treasure two steps off the way: the hunter adds 2 steps and
            // gives up no HP.
            Level side = LevelFile.Parse(game, "#r###\nE...X\n").Level;
            Playtrace hunter = As(game, side, "hunter"), zero = As(game, side, "regular");
            CheckEq(Measures.Against(game, side, hunter, zero, "steps_added"), 2.0, "the hunter adds 2 steps");
            CheckEq(Measures.Against(game, side, hunter, zero, "stat_given_up"), 0.0, "and gives up no HP");

            // A monster two steps off the way: the killer pays 9 HP for it.
            Level beast = LevelFile.Parse(game, "#m###\nE...X\n").Level;
            Playtrace killer = As(game, beast, "killer");
            zero = As(game, beast, "regular");
            CheckEq(Measures.Against(game, beast, killer, zero, "stat_given_up"), 9.0, "the killer gives up 9 HP");
            CheckEq(Measures.Against(game, beast, killer, zero, "stat_kept"), -9.0, "HP kept is the same number with the other sign");
            CheckEq(Measures.Of(game, beast, killer, "threats_left"), 0.0, "the killer leaves no monster alive");
            CheckEq(Measures.Of(game, beast, zero, "threats_left"), 1.0, "the regular player leaves one");

            // The coward walks around a monster when the way around costs 4
            // steps, and the regular player goes through: caution costs 4
            // steps and buys 9 HP.
            Level around = LevelFile.Parse(game, "E.m.X\n.###.\n.....\n").Level;
            Playtrace coward = As(game, around, "coward");
            var through = regular.Clone();
            through.Risk = 0;   // expects 5, worth less than 4 steps, so it takes the monster
            zero = Agents.Play(game, around, 1, through);
            CheckEq(zero.TakenOf(game, "monster"), 1, "the player to compare with goes through the monster");
            CheckEq(Measures.Against(game, around, coward, zero, "steps_added"), 4.0, "the coward adds 4 steps");
            CheckEq(Measures.Against(game, around, coward, zero, "stat_kept"), 9.0, "and keeps 9 HP");

            // A lost game leaves 0 HP, so the player gave up all the HP the
            // regular player has left.
            var lost = new Playtrace { Result = PlayResult.Lost, Stats = new List<int>(zero.Stats), Taken = new int[game.Objects.Count] };
            CheckEq(Measures.Against(game, around, lost, zero, "stat_given_up"), Measures.Of(game, around, zero, "stat_left"),
                    "dying gives up everything");

            // The same damage for both: with the damage rolled from the seed,
            // two players who fight the same monster lose the same HP.
            GameDefinition rolled = MiniDungeons.Create();
            Level one = LevelFile.Parse(rolled, "EmX\n").Level;
            var seen = new HashSet<double>();
            for (ulong seed = 1; seed <= 20; ++seed)
            {
                Playtrace a = As(rolled, one, "killer", seed), b = As(rolled, one, "regular", seed);
                CheckEq(Measures.Against(rolled, one, a, b, "stat_given_up"), 0.0, "seed " + seed + ": the same monster costs both the same");
                seen.Add(Measures.Of(rolled, one, a, "stat_left"));
            }
            Check(seen.Count > 3, "and the damage differs from seed to seed");

            // Each name belongs to one way of reading.
            Check(Measures.Known(game, "threats_left"), "monsters left alive is read from one game");
            Check(!Measures.Known(game, "steps_added") && Measures.IsCompared("steps_added"), "steps added needs the regular player");
            Check(double.IsNaN(Measures.Of(game, side, hunter, "steps_added")), "one game alone has no steps added");
            Check(double.IsNaN(Measures.Against(game, side, hunter, zero, "steps")), "a plain measure is not compared");
        }

        static void TestTreasuresLeft()
        {
            Console.WriteLine("treasures one player takes and another leaves are counted treasure by treasure");
            GameDefinition game = FixedDamage(9);
            // Three treasures. Each player takes two, and they share one.
            Level row = LevelFile.Parse(game, "rErrX\n").Level;
            int treasure = game.ObjectIndex("treasure");
            var takes = new Playtrace { Path = { 1, 2, 3, 4 } };
            var leaves = new Playtrace { Path = { 1, 0, 1, 2 } };
            CheckEq(Measures.Between(game, row, leaves, takes, "left:treasure"), 1.0, "it leaves the one at tile 3");
            CheckEq(Measures.Between(game, row, takes, leaves, "left:treasure"), 1.0, "the other way round, the one at tile 0");
            CheckEq(Measures.Between(game, row, takes, takes, "left:treasure"), 0.0, "a player leaves nothing it takes itself");
            CheckEq(Measures.TakenCells(row, leaves, treasure).Count, 2, "stepping on a tile twice takes one thing");
            Check(double.IsNaN(Measures.Between(game, row, takes, leaves, "left:dragon")), "an unknown object has no measure");

            // The tiles agree with the count the game keeps.
            GameDefinition real = MiniDungeons.Create();
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(real, PaperLevel(i)).Level;
                foreach (double[] at in new[] { new[] { 0.0, 100.0 }, new[] { 100.0, 100.0 } })
                {
                    Playtrace t = Agents.Play(real, level, (ulong)i, PointPlay.Player(real, at));
                    foreach (string id in new[] { "treasure", "monster" })
                        CheckEq(Measures.TakenCells(level, t, real.ObjectIndex(id)).Count, t.TakenOf(real, id), "map" + i + " " + t.Persona + ": " + id);
                }
            }

            // A treasure behind a monster of 14, and one on the way to the
            // exit. The treasure-loving killer takes both. For the
            // treasure-loving coward the fight costs more than the treasure
            // gives, so it takes only the free one.
            GameDefinition deadly = FixedDamage(14);
            Level guarded = LevelFile.Parse(deadly, "rmE.rX\n").Level;
            PointResult cautious = PointPlay.Play(deadly, guarded, 1, new[] { 0.0, 100.0 });
            PointValue left = cautious.Values.Find(v => v.Measure.Id == "treasures_left");
            CheckEq(cautious.Game.TakenOf(deadly, "treasure"), 1, "the treasure-loving coward takes the free treasure");
            CheckEq(Agents.Play(deadly, guarded, 1, PointPlay.Player(deadly, new[] { 100.0, 100.0 })).TakenOf(deadly, "treasure"), 2,
                    "the treasure-loving killer takes both");
            CheckEq(left.Value, 1.0, "so the coward leaves one that only a fighter gets");
        }

        static void TestMapFacts()
        {
            Console.WriteLine("map facts are read without agents and agree with the checks");
            GameDefinition game = MiniDungeons.Create();
            Level level = LevelFile.Parse(game, "Er.mX\n.###.\n.....\n").Level;
            CheckEq(MapFacts.Of(game, level, "shortest_way").Value, 4, "the shortest way is 4 steps");
            CheckEq(MapFacts.Of(game, level, "on_shortest_way:treasure").Value, 1, "one treasure lies on it");
            CheckEq(MapFacts.Of(game, level, "threats_on_way").Value, 0, "the way around needs no fight");
            CheckEq(MapFacts.Of(game, LevelFile.Parse(game, "EmmX\n").Level, "threats_on_way").Value, 2, "two monsters on the only way");
            Level closed = LevelFile.Parse(game, "E#X\n").Level;
            foreach (string f in new[] { "shortest_way", "on_shortest_way:treasure", "threats_on_way" })
                CheckEq(MapFacts.Of(game, closed, f).Value, -1, f + ": -1 when the exit cannot be reached");
            Check(MapFacts.Of(game, level, "on_shortest_way:dragon") == null, "an unknown object has no fact");

            Check distance = game.Goal.Checks.Find(c => c.Kind == CheckKind.Distance), threats = game.Goal.Checks.Find(c => c.Kind == CheckKind.ThreatsOnWay);
            for (int i = 0; i <= 10; ++i)
            {
                Level paper = LevelFile.Load(game, PaperLevel(i)).Level;
                MapFact way = MapFacts.Of(game, paper, "shortest_way");
                CheckEq(way.Value, Checks.Measure(game, paper, distance).Value, "map" + i + ": the distance check's length");
                CheckList(way.Cells, Checks.Measure(game, paper, distance).Cells, "map" + i + ": the distance check's way");
                CheckEq(MapFacts.Of(game, paper, "threats_on_way").Value, Checks.Measure(game, paper, threats).Value, "map" + i + ": the monsters you must fight");
            }
        }

        static void TestSquare()
        {
            Console.WriteLine("a point on the square is a player, and its sides pick its measures");
            GameDefinition game = MiniDungeons.Create();
            PlayerSquare q = game.Square;
            string[] facts = { "shortest_way", "on_shortest_way:treasure" };
            var expected = new List<(double Fight, double Treasure, string[] Measures, bool Facts)>
            {
                (100, 50, new[] { "hp_at_exit", "monsters_left" }, false),                               // killer
                (100, 0, new[] { "hp_at_exit", "monsters_left" }, true),                                 // killer and runner
                (100, 100, new[] { "monsters_left", "hp_given_up" }, false),                             // killer and hunter
                (0, 50, new[] { "steps_added", "hp_kept" }, false),                                      // coward
                (0, 0, new[] { "steps_added", "hp_kept" }, true),                                        // coward and runner
                (0, 100, new[] { "steps_added", "hp_kept", "hp_given_up", "treasures_left" }, false),    // coward and hunter
                (50, 100, new[] { "hp_given_up" }, false),                                               // hunter
                (50, 0, new string[0], true),                                                            // runner
                (50, 50, new string[0], false),                                                          // the regular player
            };
            foreach (var (f, t, measures, usesFacts) in expected)
            {
                CheckList(q.MeasuresAt(new[] { f, t }).Select(m => m.Id).ToList(), measures, "(" + f + ", " + t + "): its measures");
                CheckList(q.FactsAt(new[] { f, t }).Select(x => x.Fact).ToList(), usesFacts ? facts : new string[0], "(" + f + ", " + t + "): its map facts");
            }
            // Every point inside a quarter is measured like its corner.
            CheckList(q.MeasuresAt(new[] { 51.0, 49.0 }).Select(m => m.Id).ToList(), expected[1].Measures, "just inside the killer and runner quarter");
            CheckList(q.MeasuresAt(new[] { 10.0, 60.0 }).Select(m => m.Id).ToList(), expected[5].Measures, "inside the coward and hunter quarter");

            // The chosen point is the combined player, played beside the
            // regular player with the same damage.
            Level level = LevelFile.Load(game, PaperLevel(3)).Level;
            foreach (var (f, t, measures, usesFacts) in expected)
            {
                PointResult r = PointPlay.Play(game, level, 7, new[] { f, t });
                string at = "(" + f + ", " + t + ")";
                Check(SameWeights(r.Player, Spectrum.Combine(game, BothScales, new[] { f, t })), at + ": the combined player");
                Check(r.NeutralGame.Path.SequenceEqual(Agents.Play(game, level, 7, game.FindPersona("regular")).Path), at + ": beside the regular player");
                CheckList(r.Values.Select(v => v.Measure.Id).ToList(), measures, at + ": the values of its measures");
                Check(r.Values.All(v => !double.IsNaN(v.Value) && !double.IsNaN(v.Neutral)), at + ": every value is a number");
                CheckEq(r.Facts.Count, 3, at + ": the three map facts are there as information");
                CheckList(r.FactsInPlace, usesFacts ? facts : new string[0], at + ": the facts used in place of an agent's result");
                Check(r.Values.All(v => !r.Facts.Any(x => x.Name == v.Measure.Measure)), at + ": no fact among the agent's results");
            }
            // The regular player pays nothing for a wish it does not have.
            PointValue Of(double f, double t, string id) => PointPlay.Play(game, level, 7, new[] { f, t }).Values.Find(v => v.Measure.Id == id);
            CheckEq(Of(0, 50, "steps_added").Neutral, 0.0, "the regular player adds no steps");
            CheckEq(Of(50, 100, "hp_given_up").Neutral, 0.0, "and gives up no HP");

            Check(MiniDungeons.Create().Clone().Square.Measures.Count == q.Measures.Count, "a copy keeps the square");
            GameDefinition copy = game.Clone();
            copy.Square.Measures[0].Sides[0] = ScaleSide.Below;
            CheckEq(q.Measures[0].Sides[0], ScaleSide.Above, "copies are independent");

            GameDefinition broken = MiniDungeons.Create();
            broken.Square.Neutral = "ghost";
            broken.Square.Measures[0].Measure = "luck";
            broken.Square.Measures[1].Sides.RemoveAt(0);
            broken.Square.Measures[5].Other.Clear();
            broken.Square.Facts[0].Fact = "beauty";
            CheckEq(Def.Validate(broken).Count, 5, "the validator finds the five problems of the square");
        }
    }
}
