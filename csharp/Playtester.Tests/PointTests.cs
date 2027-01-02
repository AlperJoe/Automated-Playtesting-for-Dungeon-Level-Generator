// Tests for the point on the square (PlayerSquare, PointPlay), the measures it
// is read by (Measures) and the map facts (MapFacts). See the decisions of
// 29 December: a persona's goal measures the price of its preference. A price
// is read against the same point with that wish taken away (its counterpart),
// on the same level with the same damage.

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
            Console.WriteLine("a price is read against another player on the same level with the same damage");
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
            Check(!Measures.Known(game, "steps_added") && Measures.IsCompared(game, "steps_added"), "steps added needs a counterpart");
            Check(!Measures.Known(game, "left:treasure") && Measures.IsCompared(game, "left:treasure"), "treasures left needs one too");
            Check(!Measures.IsCompared(game, "left:dragon"), "an unknown object has no measure");
            Check(double.IsNaN(Measures.Of(game, side, hunter, "steps_added")), "one game alone has no steps added");
            Check(double.IsNaN(Measures.Against(game, side, hunter, zero, "steps")), "a plain measure is not compared");
        }

        static void TestTreasuresLeft()
        {
            Console.WriteLine("treasures the counterpart takes and the player leaves are counted treasure by treasure");
            GameDefinition game = FixedDamage(9);
            // Three treasures. Each player takes two, and they share one.
            Level row = LevelFile.Parse(game, "rErrX\n").Level;
            int treasure = game.ObjectIndex("treasure");
            var takes = new Playtrace { Path = { 1, 2, 3, 4 } };
            var leaves = new Playtrace { Path = { 1, 0, 1, 2 } };
            CheckEq(Measures.Against(game, row, leaves, takes, "left:treasure"), 1.0, "it leaves the one at tile 3");
            CheckEq(Measures.Against(game, row, takes, leaves, "left:treasure"), 1.0, "the other way round, the one at tile 0");
            CheckEq(Measures.Against(game, row, takes, takes, "left:treasure"), 0.0, "a player leaves nothing it takes itself");
            CheckEq(Measures.TakenCells(row, leaves, treasure).Count, 2, "stepping on a tile twice takes one thing");
            Check(double.IsNaN(Measures.Against(game, row, takes, leaves, "left:dragon")), "an unknown object has no measure");

            // The tiles agree with the count the game keeps.
            GameDefinition real = MiniDungeons.Create();
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(real, PaperLevel(i)).Level;
                foreach (double[] at in new[] { new[] { 0.0, 100.0 }, new[] { 50.0, 100.0 } })
                {
                    Playtrace t = Agents.Play(real, level, (ulong)i, PointPlay.Player(real, at));
                    foreach (string id in new[] { "treasure", "monster" })
                        CheckEq(Measures.TakenCells(level, t, real.ObjectIndex(id)).Count, t.TakenOf(real, id), "map" + i + " " + t.Persona + ": " + id);
                }
            }

            // A treasure behind a monster of 14, and one on the way to the
            // exit. The hunter takes both. For the treasure-loving coward the
            // fight costs more than the treasure gives, so it takes only the
            // free one. Its counterpart is the hunter, the same point with
            // fight at 50.
            GameDefinition deadly = FixedDamage(14);
            Level guarded = LevelFile.Parse(deadly, "rmE.rX\n").Level;
            PointResult cautious = PointPlay.Play(deadly, guarded, 1, new[] { 0.0, 100.0 });
            CheckEq(cautious.Game.TakenOf(deadly, "treasure"), 1, "the treasure-loving coward takes the free treasure");
            CheckEq(cautious.Counterparts["fight"].TakenOf(deadly, "treasure"), 2, "the hunter takes both");
            CheckEq(cautious.Values.Find(v => v.Measure.Id == "treasures_left").Value, 1.0, "so caution leaves one");
        }

        // The most of the object on any shortest way, found by walking every
        // shortest way there is.
        static int MostByWalking(Level level, int[] toExit, int cell, int obj)
        {
            int here = level.Thing[cell] == obj ? 1 : 0;
            if (toExit[cell] == 0) return here;
            int best = -1, x = cell % level.Width, y = cell / level.Width;
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                if (level.Inside(nx, ny) && toExit[level.Cell(nx, ny)] == toExit[cell] - 1)
                    best = Math.Max(best, MostByWalking(level, toExit, level.Cell(nx, ny), obj));
            return best + here;
        }

        static void TestMapFacts()
        {
            Console.WriteLine("map facts are read without agents and agree with the checks");
            GameDefinition game = MiniDungeons.Create();
            int treasure = game.ObjectIndex("treasure");
            Level level = LevelFile.Parse(game, "Er.mX\n.###.\n.....\n").Level;
            CheckEq(MapFacts.Of(game, level, "shortest_way").Value, 4, "the shortest way is 4 steps");
            CheckEq(MapFacts.Of(game, level, "on_shortest_way:treasure").Value, 1, "one treasure lies on it");
            CheckEq(MapFacts.Of(game, level, "threats_on_way").Value, 0, "the way around needs no fight");
            CheckEq(MapFacts.Of(game, LevelFile.Parse(game, "EmmX\n").Level, "threats_on_way").Value, 2, "two monsters on the only way");
            Level closed = LevelFile.Parse(game, "E#X\n").Level;
            foreach (string f in new[] { "shortest_way", "on_shortest_way:treasure", "threats_on_way" })
                CheckEq(MapFacts.Of(game, closed, f).Value, -1, f + ": -1 when the exit cannot be reached");
            Check(MapFacts.Of(game, level, "on_shortest_way:dragon") == null, "an unknown object has no fact");

            // Two ways of 4 steps, and only one of them passes a treasure. The
            // fact finds it on either side, also when the distance check's way
            // is the other one.
            int drawnWithout = 0;
            foreach (string map in new[] { ".r.\nE#X\n...\n", "...\nE#X\n.r.\n" })
            {
                Level ring = LevelFile.Parse(game, map).Level;
                MapFact most = MapFacts.Of(game, ring, "on_shortest_way:treasure");
                CheckEq(most.Value, 1, "the most treasures any shortest way passes");
                CheckEq(most.Cells.Count, 5, "its way is a shortest way");
                CheckEq(most.Cells.Count(c => ring.Thing[c] == treasure), 1, "and passes that treasure");
                if (Checks.ShortestWay(game, ring).All(c => ring.Thing[c] != treasure)) ++drawnWithout;
            }
            CheckEq(drawnWithout, 1, "on one of the two sides the distance check's way misses the treasure");
            // A longer way with more treasures does not count.
            CheckEq(MapFacts.Of(game, LevelFile.Parse(game, "E.X\nrrr\n").Level, "on_shortest_way:treasure").Value, 0, "only shortest ways count");

            Check distance = game.Goal.Checks.Find(c => c.Kind == CheckKind.Distance), threats = game.Goal.Checks.Find(c => c.Kind == CheckKind.ThreatsOnWay);
            for (int i = 0; i <= 10; ++i)
            {
                Level paper = LevelFile.Load(game, PaperLevel(i)).Level;
                MapFact way = MapFacts.Of(game, paper, "shortest_way");
                CheckEq(way.Value, Checks.Measure(game, paper, distance).Value, "map" + i + ": the distance check's length");
                CheckList(way.Cells, Checks.Measure(game, paper, distance).Cells, "map" + i + ": the distance check's way");
                CheckEq(MapFacts.Of(game, paper, "threats_on_way").Value, Checks.Measure(game, paper, threats).Value, "map" + i + ": the monsters you must fight");

                MapFact on = MapFacts.Of(game, paper, "on_shortest_way:treasure");
                int[] toExit = Checks.Distances(game, paper, Checks.WinCells(game, paper)[0]);
                CheckEq(on.Value, MostByWalking(paper, toExit, Checks.StartCell(game, paper), treasure), "map" + i + ": the most over every shortest way");
                CheckEq(on.Cells.Count(c => paper.Thing[c] == treasure), on.Value, "map" + i + ": its way passes that many");
                CheckEq(on.Cells.Count, way.Cells.Count, "map" + i + ": and is as short");
                if (way.Cells.Count(c => paper.Thing[c] == treasure) == on.Value)
                    CheckList(on.Cells, way.Cells, "map" + i + ": the distance check's way when it passes as many");
            }
        }

        static void TestSquare()
        {
            Console.WriteLine("a point on the square is a player, and its sides pick its measures");
            GameDefinition game = MiniDungeons.Create();
            PlayerSquare q = game.Square;
            string[] facts = { "shortest_way", "on_shortest_way:treasure" };
            string[] fighter = { "fight_hp_given_up", "hp_at_exit", "monsters_left" }, cautious = { "caution_steps", "treasures_left", "hp_kept" };
            string[] lover = { "treasure_steps", "hp_given_up" }, none = { };
            var expected = new List<(double Fight, double Treasure, string[] Measures, bool Facts)>
            {
                (100, 50, fighter, false),                               // killer
                (100, 0, fighter, true),                                 // killer and runner
                (100, 100, fighter.Concat(lover).ToArray(), false),      // killer and hunter
                (0, 50, cautious, false),                                // coward
                (0, 0, cautious, true),                                  // coward and runner
                (0, 100, cautious.Concat(lover).ToArray(), false),       // coward and hunter
                (50, 100, lover, false),                                 // hunter
                (50, 0, none, true),                                     // runner
                (50, 50, none, false),                                   // the regular player
            };
            foreach (var (f, t, measures, usesFacts) in expected)
            {
                CheckList(q.MeasuresAt(new[] { f, t }).Select(m => m.Id).ToList(), measures, "(" + f + ", " + t + "): its measures");
                CheckList(q.FactsAt(new[] { f, t }).Select(x => x.Fact).ToList(), usesFacts ? facts : none, "(" + f + ", " + t + "): its map facts");
            }
            // Every point inside a quarter is measured like its corner.
            CheckList(q.MeasuresAt(new[] { 51.0, 49.0 }).Select(m => m.Id).ToList(), expected[1].Measures, "just inside the killer and runner quarter");
            CheckList(q.MeasuresAt(new[] { 10.0, 60.0 }).Select(m => m.Id).ToList(), expected[5].Measures, "inside the coward and hunter quarter");

            // The chosen point is the combined player.
            Level level = LevelFile.Load(game, PaperLevel(3)).Level;
            foreach (var (f, t, measures, usesFacts) in expected)
            {
                PointResult r = PointPlay.Play(game, level, 7, new[] { f, t });
                string at = "(" + f + ", " + t + ")";
                Check(SameWeights(r.Player, Spectrum.Combine(game, BothScales, new[] { f, t })), at + ": the combined player");
                CheckList(r.Values.Select(v => v.Measure.Id).ToList(), measures, at + ": the values of its measures");
                Check(r.Values.All(v => !double.IsNaN(v.Value) && !double.IsNaN(v.Counterpart)), at + ": every value is a number");
                CheckEq(r.Facts.Count, 3, at + ": the three map facts are there as information");
                CheckList(r.FactsInPlace, usesFacts ? facts : none, at + ": the facts used in place of an agent's result");
                Check(r.Values.All(v => !r.Facts.Any(x => x.Name == v.Measure.Measure)), at + ": no fact among the agent's results");
            }

            Check(MiniDungeons.Create().Clone().Square.Measures.Count == q.Measures.Count, "a copy keeps the square");
            GameDefinition copy = game.Clone();
            copy.Square.Measures[0].Sides[0] = ScaleSide.Below;
            copy.Square.Facts[1].Range[1].Value = 5;
            CheckEq(q.Measures[0].Sides[0], ScaleSide.Above, "copies are independent");
            CheckEq(q.Facts[1].Range[1].Value, 1, "with their ranges");

            GameDefinition broken = MiniDungeons.Create();
            broken.Square.Measures[0].Measure = "luck";
            broken.Square.Measures[1].Sides.RemoveAt(0);
            broken.Square.Measures[2].Scale = "speed";
            broken.Square.Measures[6].Scale = "fight";      // it is picked at fight 50, where there is no such wish
            broken.Square.Facts[0].Fact = "beauty";
            broken.Square.Facts[1].Sides.Clear();           // a range that no side uses
            CheckEq(Def.Validate(broken).Count, 6, "the validator finds the six problems of the square");
        }

        // Every price of a point, worked out here by hand from the games of the
        // point and of the point with that handle at 50.
        static void TestCounterparts()
        {
            Console.WriteLine("each wish is priced against the same point with that handle at 50");
            GameDefinition game = MiniDungeons.Create();
            PlayerSquare q = game.Square;
            CheckList(q.Counterpart(new[] { 0.0, 100.0 }, "fight"), new[] { 50.0, 100.0 }, "without its wish on fight");
            CheckList(q.Counterpart(new[] { 0.0, 100.0 }, "treasure"), new[] { 0.0, 50.0 }, "without its wish on treasure");
            Check(q.Counterpart(new[] { 0.0, 100.0 }, "speed") == null, "none on a scale the square does not have");

            bool twoZeros = false;
            for (int i = 0; i <= 10; ++i)
            {
                Level level = LevelFile.Load(game, PaperLevel(i)).Level;
                ulong seed = (ulong)(20 + i);
                Playtrace At(double f, double t) => Agents.Play(game, level, seed, PointPlay.Player(game, new[] { f, t }));
                double Hp(Playtrace t) => Measures.Of(game, level, t, "stat_left");
                double Alive(Playtrace t) => Measures.Of(game, level, t, "threats_left");
                List<int> regular = Agents.Play(game, level, seed, game.FindPersona("regular")).Path;

                foreach (double f in new[] { 0.0, 30, 50, 70, 100 })
                    foreach (double t in new[] { 0.0, 30, 50, 70, 100 })
                    {
                        PointResult r = PointPlay.Play(game, level, seed, new[] { f, t });
                        string at = "map" + i + " (" + f + ", " + t + "): ";
                        double Value(string id) => r.Values.Find(v => v.Measure.Id == id).Value;
                        Playtrace own = At(f, t), noFight = At(50, t), noTreasure = At(f, 50);
                        if (f > 50)
                        {
                            CheckEq(Value("hp_at_exit"), Hp(own), at + "HP at the exit is the point's own");
                            CheckEq(Value("monsters_left"), Alive(own), at + "and so are the monsters left alive");
                        }
                        if (f < 50)
                        {
                            CheckEq(Value("caution_steps"), (double)(own.Steps - noFight.Steps), at + "steps added by caution");
                            CheckEq(Value("hp_kept"), Hp(own) - Hp(noFight), at + "HP kept");
                            int[] left = noFight.Path.Except(own.Path).Where(c => level.Thing[c] == game.ObjectIndex("treasure")).ToArray();
                            CheckEq(Value("treasures_left"), (double)left.Length, at + "treasures left");
                        }
                        if (t > 50)
                        {
                            CheckEq(Value("treasure_steps"), (double)(own.Steps - noTreasure.Steps), at + "steps added for treasure");
                            CheckEq(Value("hp_given_up"), Hp(noTreasure) - Hp(own), at + "HP given up");
                        }
                        // One counterpart for each wish that has a measure.
                        CheckEq(r.Counterparts.Count, (f != 50 ? 1 : 0) + (t > 50 ? 1 : 0), at + "its counterparts");
                        if (f == 50 || t == 50)
                            Check(r.Counterparts.Values.All(c => c.Path.SequenceEqual(regular)), at + "on an axis it is the regular player");
                        else if (r.Counterparts.Count == 2)
                            twoZeros |= !r.Counterparts["fight"].Path.SequenceEqual(r.Counterparts["treasure"].Path);
                        Check(r.Values.All(v => v.Measure.Measure == "stat_left" || v.Measure.Measure == "threats_left" || v.Counterpart == 0),
                              at + "a counterpart pays nothing for the wish it does not have");
                    }
            }
            Check(twoZeros, "a point with two wishes can have two different counterparts");
        }

        static void TestFactRange()
        {
            Console.WriteLine("the treasures on the shortest way have a range on the runner's side");
            GameDefinition game = MiniDungeons.Create();
            PointFact fact = game.Square.Facts.Find(f => f.Fact == "on_shortest_way:treasure");
            Check(fact.InRange(0) && fact.InRange(1) && !fact.InRange(2), "at most 1 by default");
            Check(!fact.InRange(-1), "a level without a way lies in no range");
            Check(game.Square.Facts.Find(f => f.Fact == "shortest_way").InRange(99), "a fact without a range allows everything");

            Level one = LevelFile.Parse(game, "Er.X\n").Level, two = LevelFile.Parse(game, "ErrX\n").Level;
            foreach (double fight in new[] { 0.0, 50, 100 })
            {
                Check(PointPlay.Play(game, one, 1, new[] { fight, 0.0 }).FactsInRange, "(" + fight + ", 0): one treasure is in the range");
                Check(!PointPlay.Play(game, two, 1, new[] { fight, 0.0 }).FactsInRange, "(" + fight + ", 0): two are not");
                foreach (double treasure in new[] { 50.0, 100 })
                    Check(PointPlay.Play(game, two, 1, new[] { fight, treasure }).FactsInRange, "(" + fight + ", " + treasure + "): the range is not asked there");
            }

            // It is a designer value, so it is kept like the others.
            fact.Range.Find(p => p.Id == "max").Value = 2;
            Check(PointPlay.Play(game, two, 1, new[] { 50.0, 0.0 }).FactsInRange, "a range of at most 2 lets it in");
            GameDefinition fresh = MiniDungeons.Create();
            DesignerValues.Apply(fresh, DesignerValues.Capture(game));
            CheckEq(fresh.Square.Facts.Find(f => f.Fact == fact.Fact).Range.Find(p => p.Id == "max").Value, 2, "the designer's range comes back");
        }
    }
}
