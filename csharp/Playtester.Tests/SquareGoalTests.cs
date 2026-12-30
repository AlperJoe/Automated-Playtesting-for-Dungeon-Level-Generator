// Tests for the designer's square goal (SquareGoal): which price decides at a
// point, its default range, the values it offers, when a level passes, and
// the side card, which only informs. See decisions 3, 9, 10 and 11 of 29 and
// 30 December.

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
        // A made-up table with one row for each point given, so that a test
        // can say what each player paid. Every player reaches the exit, and
        // the map facts are 0 everywhere.
        static PointTable MadeUp(GameDefinition game, int levels, params (int Fight, int Treasure, string Price, Func<int, int> Value)[] prices)
        {
            var t = new PointTable { Game = game.Id, First = 1, Spacing = 1 };
            for (int i = 0; i < levels; ++i) t.Seeds.Add((ulong)i + 1);
            foreach (PointFact f in game.Square.Facts) t.Facts[f.Fact] = new int[levels];
            foreach (var (fight, treasure, price, value) in prices)
            {
                PointRow row = t.Points.Find(p => p.Handles[0] == fight && p.Handles[1] == treasure);
                if (row == null)
                {
                    row = new PointRow { Handles = { fight, treasure }, Reached = Enumerable.Repeat(true, levels).ToArray() };
                    t.Points.Add(row);
                }
                if (price.Length > 0) row.Prices[price] = Enumerable.Range(0, levels).Select(value).ToArray();
            }
            return t;
        }

        static void SetRange(GameDefinition game, string id, int min, int max)
        {
            List<Param> range = game.Square.Measures.Find(m => m.Id == id)?.Range ?? game.Square.Facts.Find(f => f.Fact == id).Range;
            range.Find(p => p.Id == "min").Value = min;
            range.Find(p => p.Id == "max").Value = max;
        }

        static string RangeOf(GameDefinition game, string id)
        {
            List<Param> range = game.Square.Measures.Find(m => m.Id == id)?.Range ?? game.Square.Facts.Find(f => f.Fact == id).Range;
            return range.Find(p => p.Id == "min").Value + " to " + range.Find(p => p.Id == "max").Value;
        }

        static void TestDecidingPrice()
        {
            Console.WriteLine("on each side of a point the price that shows up in the most levels decides");
            GameDefinition game = MiniDungeons.Create();
            PlayerSquare q = game.Square;
            string Decides(double f, double t) => string.Join(",", SquareGoal.Deciding(q, new[] { f, t }).Select(d => d.Id));

            // Caution adds steps in 10 of 40 levels and leaves a treasure in
            // 20. It keeps HP in all of them, but that is a gain.
            q.Table = MadeUp(game, 40, (0, 50, "caution_steps", i => i < 10 ? 4 : 0), (0, 50, "treasures_left", i => i < 20 ? 1 : 0),
                             (0, 50, "hp_kept", i => 9));
            CheckEq(Decides(0, 50), "treasures_left", "caution: the treasures it leaves show up most");
            CheckEq(SquareGoal.Deciding(q, new[] { 0.0, 50.0 })[0].ShowsUp, 20, "in 20 levels");

            // A price below 0 does not show up, and a level where the player
            // did not reach the exit does not count.
            q.Table = MadeUp(game, 40, (0, 50, "caution_steps", i => i < 12 ? 4 : 0), (0, 50, "treasures_left", i => i < 20 ? 1 : 0));
            for (int i = 12; i < 20; ++i) q.Table.At(new[] { 0.0, 50.0 }).Reached[i] = false;
            q.Table.At(new[] { 0.0, 50.0 }).Reached[0] = false;
            q.Table.At(new[] { 0.0, 50.0 }).Prices["treasures_left"][1] = 0;
            CheckEq(Decides(0, 50), "caution_steps", "only levels where the player reached the exit count");
            CheckEq(SquareGoal.Deciding(q, new[] { 0.0, 50.0 })[0].ShowsUp, 11, "11 of them");
            q.Table = MadeUp(game, 40, (50, 100, "treasure_steps", i => i < 25 ? -6 : 2), (50, 100, "hp_given_up", i => i < 20 ? 1 : 0));
            CheckEq(Decides(50, 100), "hp_given_up", "a price below 0 does not show up");
            q.Table = MadeUp(game, 40, (50, 100, "treasure_steps", i => i < 20 ? 6 : 0), (50, 100, "hp_given_up", i => i < 20 ? 1 : 0));
            CheckEq(Decides(50, 100), "treasure_steps", "with as many levels each, the first one decides");

            // Fighting is always priced by the HP at the exit, and each wish
            // has a price of its own.
            q.Table = MadeUp(game, 40, (100, 100, "hp_at_exit", i => 5 + i % 10), (100, 100, "monsters_left", i => 1),
                             (100, 100, "treasure_steps", i => 20), (100, 100, "hp_given_up", i => 0), (100, 50, "hp_at_exit", i => 9),
                             (100, 50, "monsters_left", i => 2), (100, 0, "hp_at_exit", i => 9), (50, 0, "", null), (50, 50, "", null));
            CheckEq(Decides(100, 50), "hp_at_exit", "fighting: HP at the exit, not the monsters left");
            CheckEq(Decides(100, 100), "hp_at_exit,treasure_steps", "two wishes have two prices");
            CheckEq(Decides(100, 0), "hp_at_exit,on_shortest_way:treasure", "the runner's side: the treasures on the shortest way");
            CheckEq(Decides(50, 0), "on_shortest_way:treasure", "the runner alone: only the map fact");
            CheckEq(Decides(50, 50), "", "the regular player has no wish and no price");
            CheckEq(Decides(0, 50), "", "a point the table does not have has none");
            CheckEq(Decides(100, 52), "", "nor a point between its steps");
        }

        static void TestDefaultRange()
        {
            Console.WriteLine("the default range is the middle half of the levels where the price shows up");
            // numpy.percentile(v, 25, method="lower") and (v, 75, method="higher")
            void Half(int[] v, int min, int max)
            {
                SquareGoal.MiddleHalf(v.OrderBy(x => x).ToList(), out int a, out int b);
                CheckEq(a + " to " + b, min + " to " + max, "the middle half of " + string.Join(",", v));
            }
            Half(new[] { 7 }, 7, 7);
            Half(new[] { 1, 2 }, 1, 2);
            Half(new[] { 1, 2, 3 }, 1, 3);
            Half(new[] { 1, 2, 3, 4 }, 1, 4);
            Half(new[] { 1, 2, 3, 4, 5 }, 2, 4);
            Half(new[] { 10, 9, 8, 7, 6, 5, 4, 3, 2, 1 }, 3, 8);
            Half(new[] { 2, 2, 2, 40, 41, 42, 43 }, 2, 42);

            // Levels without the price, and lost games, are left out first.
            GameDefinition game = MiniDungeons.Create();
            game.Square.Table = MadeUp(game, 60, (0, 50, "caution_steps", i => i < 40 ? 0 : i - 39), (0, 50, "treasures_left", i => 0));
            DecidingPrice d = SquareGoal.Deciding(game.Square, new[] { 0.0, 50.0 })[0];
            CheckEq(d.DefaultMin + " to " + d.DefaultMax, "5 to 16", "the middle half of 1 to 20");
            for (int i = 50; i < 60; ++i) game.Square.Table.Points[0].Reached[i] = false;
            d = SquareGoal.Deciding(game.Square, new[] { 0.0, 50.0 })[0];
            CheckEq(d.DefaultMin + " to " + d.DefaultMax, "3 to 8", "the middle half of 1 to 10");

            // The points of the scratch measurement of 30 December that stand
            // at a reference player on both scales, so no bend moves them.
            GameDefinition real = WithTable();
            string Default(double f, double t, string id)
            {
                d = SquareGoal.Deciding(real.Square, new[] { f, t }).Find(x => x.Id == id);
                return d == null ? "does not decide" : d.DefaultMin + " to " + d.DefaultMax + (d.Offered ? "" : ", not offered");
            }
            CheckEq(Default(100, 50, "hp_at_exit"), "5 to 12", "the killer");
            CheckEq(Default(0, 50, "caution_steps"), "6 to 20", "the coward");
            CheckEq(Default(50, 100, "treasure_steps"), "34 to 58", "the hunter");
            CheckEq(Default(100, 100, "hp_at_exit"), "6 to 12", "the treasure-loving killer: fighting");
            CheckEq(Default(100, 100, "treasure_steps"), "22 to 50", "and treasure");
            CheckEq(Default(50, 0, "on_shortest_way:treasure"), "0 to 1", "the runner: at most 1 treasure on the shortest way");
        }

        static void TestOfferedValues()
        {
            Console.WriteLine("a range is offered when at least 8 development levels pass with it");
            GameDefinition game = MiniDungeons.Create();
            PlayerSquare q = game.Square;
            double[] coward = { 0, 50 };
            // The price is 1 to 40, once each. The default is 10 to 31.
            q.Table = MadeUp(game, 40, (0, 50, "caution_steps", i => i + 1), (0, 50, "treasures_left", i => 0), (100, 50, "hp_at_exit", i => 9));
            Check(SquareGoal.Pick(game, coward), "the point can be picked");
            CheckEq(RangeOf(game, "caution_steps"), "10 to 31", "with its default range");
            CheckEq(SquareGoal.Passing(game), 22, "22 levels pass");
            OfferedRange o = SquareGoal.Offers(game, "caution_steps");
            CheckEq(o.AtLeastFrom + " to " + o.AtLeastTo, "1 to 24", "at least 24 leaves 24 to 31, 8 levels");
            CheckEq(o.AtMostFrom + " to " + o.AtMostTo, "17 to 40", "at most 17 leaves 10 to 17, 8 levels");
            Check(o.AtLeast(24) && !o.AtLeast(25) && o.AtMost(17) && !o.AtMost(16), "and one more is not offered");
            SetRange(game, "caution_steps", 1, 40);
            CheckEq(SquareGoal.Passing(game), 40, "the count follows the designer's range");
            o = SquareGoal.Offers(game, "caution_steps");
            CheckEq(o.AtLeastTo, 24, "what is offered does not: the other end stays at its default");
            Check(SquareGoal.Offers(game, "hp_at_exit") == null, "a price that does not decide offers nothing");

            // 7 levels are too few: the price is not offered, so the goal does
            // not use it. With 8 it is.
            foreach (int levels in new[] { 7, 8 })
            {
                q.Table = MadeUp(game, 40, (0, 50, "caution_steps", i => i < levels ? 5 : 0), (0, 50, "treasures_left", i => 0));
                CheckEq(SquareGoal.Deciding(q, coward)[0].Offered, levels == 8, levels + " levels");
                CheckEq(SquareGoal.Used(q, coward).Count, levels == 8 ? 1 : 0, "a price that is not offered is not used");
            }
            q.Table = MadeUp(game, 40, (0, 50, "caution_steps", i => 0), (0, 50, "treasures_left", i => 0));
            Check(!SquareGoal.Deciding(q, coward)[0].Offered, "a price that never shows up is not offered");

            // Two prices whose levels do not meet: the rarer one goes.
            q.Table = MadeUp(game, 40, (0, 100, "caution_steps", i => i < 15 ? 5 : 0), (0, 100, "treasures_left", i => 0),
                             (0, 100, "treasure_steps", i => i < 15 ? 0 : 7), (0, 100, "hp_given_up", i => 0));
            CheckEq(string.Join(",", SquareGoal.Used(q, new[] { 0.0, 100.0 }).Select(d => d.Id)), "treasure_steps",
                    "of two that never pass together, the one that shows up more stays");

            // On the real table, counted again here level by level.
            GameDefinition real = WithTable();
            PointTable t = real.Square.Table;
            foreach (double[] at in new[] { new[] { 100.0, 50 }, new[] { 0.0, 50 }, new[] { 50.0, 100 }, new[] { 100.0, 100 }, new[] { 0.0, 100 },
                                            new[] { 50.0, 0 }, new[] { 100.0, 0 }, new[] { 30.0, 60 }, new[] { 75.0, 25 } })
            {
                Check(SquareGoal.Pick(real, at), SquareGoal.At(at) + " can be picked");
                PointRow row = t.At(at);
                List<DecidingPrice> used = SquareGoal.Used(real.Square, at);
                int[] Values(DecidingPrice d) => d.Fact != null ? t.Facts[d.Id] : row.Prices[d.Id];
                int Pass(string moved, int min, int max) => Enumerable.Range(0, t.Levels).Count(i => row.Reached[i] && used.TrueForAll(d =>
                    Values(d)[i] >= (d.Id == moved ? min : d.DefaultMin) && Values(d)[i] <= (d.Id == moved ? max : d.DefaultMax)));
                CheckEq(SquareGoal.Passing(real), Pass("", 0, 0), SquareGoal.At(at) + ": the levels that pass");
                foreach (DecidingPrice d in used)
                {
                    OfferedRange r = SquareGoal.Offers(real, d.Id);
                    string what = SquareGoal.At(at) + " " + d.Id + ": ";
                    for (int x = r.AtLeastFrom; x <= d.DefaultMax; ++x)
                        CheckEq(r.AtLeast(x), Pass(d.Id, x, d.DefaultMax) >= 8, what + "at least " + x);
                    for (int y = d.DefaultMin; y <= r.AtMostTo; ++y)
                        CheckEq(r.AtMost(y), Pass(d.Id, d.DefaultMin, y) >= 8, what + "at most " + y);
                }
            }
        }

        static void TestSquareGoalValues()
        {
            Console.WriteLine("picking a point sets its default ranges, and they are designer values");
            GameDefinition game = WithTable();
            Check check = SquareGoal.CheckOf(game);
            Check(check != null && check.NeedsAgents, "the goal plays agents");
            Check(SquareGoal.Picked(game) == null, "it is off until a point is picked");
            foreach (string old in new[] { "fights", "treasure_detour", "treasure_for_all", "close_call" })
                Check(!game.Goal.Checks.Exists(c => c.Id == old), "the old goal " + old + " is gone");

            Check(SquareGoal.Pick(game, new[] { 98.0, 101.0 }), "a point between the steps can be picked");
            CheckList(SquareGoal.Picked(game), new[] { 100.0, 100.0 }, "and moves to the nearest one");
            CheckEq(RangeOf(game, "hp_at_exit"), "6 to 12", "the default range of fighting");
            CheckEq(RangeOf(game, "treasure_steps"), "22 to 50", "and of treasure");
            SetRange(game, "on_shortest_way:treasure", 2, 3);
            SquareGoal.Pick(game, new[] { 50.0, 0.0 });
            CheckEq(RangeOf(game, "on_shortest_way:treasure"), "0 to 1", "a new point starts from the default of the map fact too");
            CheckEq(RangeOf(game, "hp_at_exit"), "0 to 0", "a price that does not decide has no range");

            // Every value comes back on a fresh copy of the game.
            SquareGoal.Pick(game, new[] { 100.0, 50.0 });
            SetRange(game, "hp_at_exit", 1, 5);
            check.Settings.Find(p => p.Id == "guard").Value = 1;
            SetRange(game, "caution_steps", 2, 30);
            GameDefinition fresh = WithTable();
            List<ValueEntry> kept = DesignerValues.Capture(game);
            CheckEq(DesignerValues.Apply(fresh, kept), kept.Count, "every value is used");
            CheckList(SquareGoal.Picked(fresh), new[] { 100.0, 50.0 }, "the point comes back");
            CheckEq(RangeOf(fresh, "hp_at_exit"), "1 to 5", "with the designer's range");
            CheckEq(RangeOf(fresh, "caution_steps"), "2 to 30", "and the guard's");
            CheckEq(Def.Setting(SquareGoal.CheckOf(fresh), "guard", 0), 1, "and the guard is on");
            foreach (string path in new[] { "check/square/enabled", "check/square/fight", "check/square/treasure", "check/square/guard",
                                            "square/hp_at_exit/min", "square/hp_at_exit/max", "square/on_shortest_way:treasure/max" })
                Check(kept.Exists(e => e.Path == path), "the value " + path);
            SquareGoal.Clear(fresh);
            Check(SquareGoal.Picked(fresh) == null, "cleared, the goal is off again");
            Check(ReferenceEquals(game.Clone().Square.Table, game.Square.Table), "every copy of the game reads the same table");

            // Every price in the table can be written as a range.
            foreach (PointRow row in game.Square.Table.Points)
                foreach (var v in row.Prices)
                {
                    List<Param> range = game.Square.Measures.Find(m => m.Id == v.Key).Range;
                    if (range.Count > 0)
                        Check(v.Value.Min() >= range[0].Min && v.Value.Max() <= range[1].Max, v.Key + " at " + string.Join(",", row.Handles) + " fits its limits");
                }

            Check(!SquareGoal.Pick(MiniDungeons.Create(), new[] { 100.0, 50.0 }), "without the table no point can be picked");

            GameDefinition broken = MiniDungeons.Create();
            SquareGoal.CheckOf(broken).NeedsAgents = false;
            SquareGoal.CheckOf(broken).Settings.RemoveAll(p => p.Id == "treasure");
            broken.Square.Measures[0].Range.Clear();
            broken.Square.Facts[1].Range.RemoveAt(0);
            CheckEq(Def.Validate(broken).Count, 4, "the validator finds the four problems of the goal");
        }

        static void TestSquareGoalOnLevels()
        {
            Console.WriteLine("the square goal keeps a level when its player reaches the exit and pays within the ranges");
            if (!BridgeOrSkip()) return;
            GameDefinition game = WithTable();
            PointTable t = game.Square.Table;
            Check check = SquareGoal.CheckOf(game);
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                Level LevelAt(int i) => source.Generate(game, t.Seeds[i]);
                CheckResult On(int i, bool fast = false) => Checks.Measure(game, LevelAt(i), check, t.Seeds[i], fast);

                CheckResult off = Checks.RunChecks(game, LevelAt(0), t.Seeds[0]).Find(r => r.Id == "square");
                Check(!off.Ran && off.Reason == "Off.", "off by default");

                // The goal on a level says what the table says.
                foreach (double[] at in new[] { new[] { 100.0, 50 }, new[] { 0.0, 50 }, new[] { 50.0, 100 }, new[] { 100.0, 0 }, new[] { 0.0, 100 }, new[] { 25.0, 75 } })
                {
                    SquareGoal.Pick(game, at);
                    PointRow row = t.At(at);
                    List<DecidingPrice> used = SquareGoal.Used(game.Square, at);
                    for (int i = 0; i < 12; ++i)
                    {
                        string what = SquareGoal.At(at) + ", level " + i + ": ";
                        CheckResult r = On(i);
                        CheckEq(r.Square.Count, 1, what + "one player decides");
                        SquarePlayer p = r.Square[0];
                        CheckList(p.Handles, at, what + "at the picked point");
                        CheckList(p.Prices.Select(x => x.Id).ToList(), used.Select(d => d.Id).ToList(), what + "its deciding prices");
                        foreach (PriceReading x in p.Prices)
                        {
                            CheckEq(x.Value, (x.IsFact ? t.Facts[x.Id] : row.Prices[x.Id])[i], what + x.Id + " as in the table");
                            CheckEq(x.Min + " to " + x.Max, RangeOf(game, x.Id), what + x.Id + " with its range");
                        }
                        bool pass = row.Reached[i] && p.Prices.TrueForAll(x => x.Value >= x.Min && x.Value <= x.Max);
                        CheckEq(r.Passed, pass, what + "passes when the player reached the exit and every price is in its range");
                        CheckEq(On(i, true).Passed, pass, what + "the quick check says the same");
                    }
                }

                // Why a level fails: a price out of its range.
                SquareGoal.Pick(game, new[] { 100.0, 50.0 });
                int hp = t.At(new[] { 100.0, 50.0 }).Prices["hp_at_exit"][0];
                SetRange(game, "hp_at_exit", hp, hp);
                CheckResult exact = On(0);
                Check(exact.Passed && exact.Value == hp, "a range of only its own price passes: " + exact.Reason);
                CheckList(exact.Cells, exact.Square[0].Game.Path, "pointing at the rule shows its way");
                SetRange(game, "hp_at_exit", hp + 1, hp + 9);
                CheckResult poor = On(0);
                Check(!poor.Passed, "a range without it fails");
                CheckList(poor.Square[0].Failures, new[] { SquareFailure.PriceOutOfRange }, "because a price is out of its range");
                Check(poor.Reason.Contains("(100, 50)") && poor.Reason.Contains("HP at the exit: " + hp + ", out of range (asked " + (hp + 1) + " to " + (hp + 9) + ")"),
                      "and it says so: " + poor.Reason);

                // The player died.
                int dead = Array.IndexOf(t.At(new[] { 100.0, 50.0 }).Reached, false);
                Check(dead >= 0, "the killer dies on some level");
                SetRange(game, "hp_at_exit", 0, 40);
                CheckResult died = On(dead);
                Check(!died.Passed && died.Square[0].Died, "a dead player does not pass, whatever the range");
                CheckList(died.Square[0].Failures, new[] { SquareFailure.Died }, "because it died");
                Check(died.Reason.Contains("died"), "and it says so: " + died.Reason);

                // The map fact is out of its range. No agent has to play then.
                SquareGoal.Pick(game, new[] { 100.0, 0.0 });
                SetRange(game, "hp_at_exit", 0, 40);
                int rich = Array.FindIndex(t.Facts["on_shortest_way:treasure"], v => v >= 2);
                CheckList(On(rich).Square[0].Failures, new[] { SquareFailure.FactOutOfRange }, "two treasures on the shortest way are too many");
                CheckResult quick = On(rich, true);
                Check(!quick.Passed && quick.Square[0].Game == null, "the quick check does not play then");
                Check(quick.Reason.Contains("Treasures on the shortest way") && quick.Reason.Contains("asked at most 1"), "and it says why: " + quick.Reason);
                SetRange(game, "on_shortest_way:treasure", 0, 7);
                Check(On(rich).Passed, "with any number allowed it passes");

                // The guard: the opposite player must pass too.
                SquareGoal.Pick(game, new[] { 100.0, 50.0 });
                CheckEq(RangeOf(game, "caution_steps"), "6 to 20", "the guard's range starts from its own default");
                SetRange(game, "hp_at_exit", 0, 40);
                check.Settings.Find(p => p.Id == "guard").Value = 1;
                PointRow coward = t.At(new[] { 0.0, 50.0 });
                CheckEq(SquareGoal.Passing(game), Enumerable.Range(0, t.Levels).Count(i => t.At(new[] { 100.0, 50.0 }).Reached[i] && coward.Reached[i] &&
                                                        coward.Prices["caution_steps"][i] >= 6 && coward.Prices["caution_steps"][i] <= 20), "the count includes the guard");
                Check(SquareGoal.Offers(game, "caution_steps") != null, "its range has offered values");
                for (int i = 0; i < 12; ++i)
                {
                    CheckResult r = On(i);
                    int steps = coward.Prices["caution_steps"][i];
                    CheckEq(r.Square.Count, 2, "level " + i + ": the guard plays too");
                    Check(r.Square[1].Guard && r.Square[1].Handles.SequenceEqual(new[] { 0.0, 50.0 }), "level " + i + ": at the opposite point");
                    CheckEq(r.Square[1].Prices[0].Value, steps, "level " + i + ": its price as in the table");
                    CheckEq(r.Passed, r.Square[0].Passed && steps >= 6 && steps <= 20, "level " + i + ": both have to pass");
                }

                // At (50, 50) there is nothing to test, and a goal that cannot
                // be read never lets a level through.
                SquareGoal.Pick(game, new[] { 50.0, 50.0 });
                CheckResult nothing = On(0);
                Check(!nothing.Ran && nothing.Reason.Contains("nothing to test"), "the regular player has nothing to test");
                GameDefinition bare = MiniDungeons.Create();
                SquareGoal.CheckOf(bare).Settings.Find(p => p.Id == "enabled").Value = 1;
                Check(!Checks.AllPassed(Checks.RunChecks(bare, LevelAt(0), t.Seeds[0])), "without the table no level passes");

                // The generation loop: the goal waits for the other rules, and
                // the level it keeps passes.
                SquareGoal.Pick(game, new[] { 0.0, 50.0 });
                Param shortest = game.CheckSetting("distance", "min");
                int before = shortest.Value;
                shortest.Value = 60;
                CheckResult waits = Checks.RunChecks(game, LevelAt(0), t.Seeds[0], true).Find(r => r.Id == "square");
                Check(!waits.Ran && waits.Reason == "Waits for the other rules.", "the players wait for the rules that need no agent");
                shortest.Value = before;
                GenerationReport a = GenerationLoop.GenerateUntilPass(game, source, 1000), b = GenerationLoop.GenerateUntilPass(game, source, 1000);
                Check(a.Passed, "a level is found");
                CheckEq(a.Seed, b.Seed, "the same number gives the same level");
                PriceReading caution = a.Results.Find(r => r.Id == "square").Square[0].Prices[0];
                Check(caution.Value >= 6 && caution.Value <= 20, "caution adds 6 to 20 steps on it");
                SetRange(game, "caution_steps", 199, 200);
                game.Generator.TryLimit.Value = 5;
                GenerationReport none = GenerationLoop.GenerateUntilPass(game, source, 1000);
                Check(!none.Passed && none.Failures.Exists(f => f.Id == "square"), "a range no level has: the report names the goal");
                CheckEq(none.Results.Find(r => r.Id == "square").Square.Count, 1, "and shows what the player did on the first level");
            }
        }

        static void TestSideCard()
        {
            Console.WriteLine("the side card says what other players do, and never changes whether a level passes");
            if (!BridgeOrSkip()) return;
            GameDefinition game = WithTable();
            PlayerSquare q = game.Square;
            PointTable t = q.Table;
            Check check = SquareGoal.CheckOf(game);
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                int passed = 0, failed = 0;
                foreach (double[] at in new[] { new[] { 100.0, 50 }, new[] { 0.0, 100 }, new[] { 20.0, 30 }, new[] { 50.0, 0 }, new[] { 55.0, 60 } })
                    for (int i = 0; i < 4; ++i)
                    {
                        SquareGoal.Pick(game, at);
                        Level level = source.Generate(game, t.Seeds[i]);
                        string what = SquareGoal.At(at) + ", level " + i + ": ";
                        GenerationReport report = GenerationLoop.CheckLevel(game, level, t.Seeds[i]);
                        string Said() => report.Passed + " " + string.Join(" ", report.Results.Select(r => r.Ran + "," + r.Passed + "," + r.Reason)) +
                                         " " + string.Join(" ", DesignerValues.Capture(game).Select(e => e.Path + "=" + e.Value));
                        string before = Said();
                        CheckEq(report.SideCard, null, what + "no card until it is asked for");
                        GenerationLoop.AddSideCard(game, report);
                        CheckEq(Said(), before, what + "the card changes no result and no value");
                        CheckEq(GenerationLoop.CheckLevel(game, level, t.Seeds[i]).Passed, report.Passed, what + "checking again after it gives the same");
                        if (report.Passed) ++passed; else ++failed;

                        // Its numbers are the table's.
                        SideCard card = report.SideCard;
                        PointRow row = t.At(at), opposite = t.At(PlayerSquare.Opposite(at));
                        List<string> used = SquareGoal.Used(q, at).Select(d => d.Id).ToList();
                        var others = q.MeasuresAt(at).Select(m => m.Id).Concat(q.FactsAt(at).Select(f => f.Fact)).Except(used).ToList();
                        CheckList(card.Others.Select(o => o.Id).ToList(), others, what + "the prices that do not decide");
                        foreach (PriceReading o in card.Others)
                            CheckEq(o.Value, (o.IsFact ? t.Facts[o.Id] : row.Prices[o.Id])[i], what + o.Id);
                        CheckList(card.OppositeHandles, PlayerSquare.Opposite(at), what + "the opposite point");
                        CheckEq(card.OppositeReached, opposite.Reached[i], what + "the opposite player reached the exit");
                        CheckList(card.Opposite.Where(o => !o.IsFact).Select(o => o.Id).ToList(), opposite.Prices.Keys.ToList(), what + "every price of the opposite point");
                        foreach (PriceReading o in card.Opposite)
                        {
                            CheckEq(o.Value, (o.IsFact ? t.Facts[o.Id] : opposite.Prices[o.Id])[i], what + "opposite " + o.Id);
                            Check(!o.Decides, what + "without a guard it decides nothing");
                        }

                        int near = 0, same = 0, within = 0;
                        var deaths = new HashSet<string>();
                        if (!row.Reached[i]) deaths.Add(SquareGoal.At(at));
                        if (!opposite.Reached[i]) deaths.Add(SquareGoal.At(card.OppositeHandles));
                        for (int f = -5; f <= 5; f += 5)
                            for (int h = -5; h <= 5; h += 5)
                            {
                                double[] n = { at[0] + f, at[1] + h };
                                PointRow there = t.At(n);
                                if ((f == 0 && h == 0) || there == null) continue;
                                ++near;
                                if (!there.Reached[i]) deaths.Add(SquareGoal.At(n));
                                if (!SquareGoal.Used(q, n).Select(d => d.Id).SequenceEqual(used)) continue;
                                ++same;
                                if (there.Reached[i] && used.TrueForAll(id =>
                                {
                                    string[] range = RangeOf(game, id).Split(" to ");
                                    int v = (t.Facts.ContainsKey(id) ? t.Facts[id] : there.Prices[id])[i];
                                    return v >= int.Parse(range[0]) && v <= int.Parse(range[1]);
                                })) ++within;
                            }
                        CheckEq(card.Neighbours, near, what + "the points within 5");
                        CheckEq(card.SamePrices, same, what + "of those, the ones with the same prices");
                        CheckEq(card.InRange, within, what + "of those, the ones in the ranges");
                        Check(deaths.SetEquals(card.Deaths.Select(d => SquareGoal.At(d))), what + "the deaths");
                    }
                Check(passed > 0 && failed > 0, "the card was made for levels that pass and levels that do not");
                SquareGoal.Pick(game, new[] { 100.0, 50.0 });
                CheckEq(SquareGoal.Card(game, source.Generate(game, t.Seeds[0]), t.Seeds[0]).Neighbours, 5, "on the edge a point has 5 neighbours");

                // A death beside the point is on the card, and the level
                // passes all the same. The first such level in the table:
                double[] risky = null;
                int where = -1;
                foreach (PointRow p in t.Points)
                    for (int i = 0; i < t.Levels && risky == null; ++i)
                    {
                        if (!p.Reached[i] || p.Handles[0] <= 50 || p.Handles[1] != 50) continue;
                        if (!t.Points.Exists(n => !n.Reached[i] && Math.Abs(n.Handles[0] - p.Handles[0]) <= 5 && Math.Abs(n.Handles[1] - p.Handles[1]) <= 5)) continue;
                        risky = p.Handles.Select(h => (double)h).ToArray();
                        where = i;
                    }
                Check(risky != null, "there is a level where a player dies beside one that does not");
                if (risky != null)
                {
                    SquareGoal.Pick(game, risky);
                    SetRange(game, "hp_at_exit", 0, 40);
                    GenerationReport kept = GenerationLoop.CheckLevel(game, source.Generate(game, t.Seeds[where]), t.Seeds[where]);
                    GenerationLoop.AddSideCard(game, kept);
                    Check(kept.Passed && kept.SideCard.Deaths.Count > 0, "a level passes although a player beside the point dies");
                }

                // With the guard on, its deciding price has its range here too.
                SquareGoal.Pick(game, new[] { 100.0, 50.0 });
                check.Settings.Find(p => p.Id == "guard").Value = 1;
                PriceReading guard = SquareGoal.Card(game, source.Generate(game, t.Seeds[0]), t.Seeds[0]).Opposite.Find(o => o.Id == "caution_steps");
                Check(guard.Decides && guard.Min == 6 && guard.Max == 20, "the guard's price shows its range");

                SquareGoal.Clear(game);
                Check(SquareGoal.Card(game, source.Generate(game, t.Seeds[0]), t.Seeds[0]) == null, "no card when the goal is off");
            }
        }
    }
}
