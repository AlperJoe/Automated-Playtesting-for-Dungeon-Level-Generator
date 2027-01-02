// Three commands for the designer's square goal (SquareGoal).
//
// Playtester.Tests --table [levels] [first number] [file]
//   makes the point table (PointTable) and writes it to the file that the
//   game definition names, or to [file]. It makes the development levels the
//   way the other reports do (level numbers first, first + 97, ...) and lets
//   the player at every point of the square, in steps of 5 on both scales,
//   play each level once with the level's own number. The counterparts a
//   price is read against are points of the table too, so every player plays
//   a level once. It takes about 2.5 minutes on 2 cores.
//
// Playtester.Tests --ranges [file]
//   prints what the tool reads from the table: for each point its deciding
//   prices, in how many levels each shows up, its default range, the values
//   each end of the range can move to, and how many levels pass with the
//   defaults. The file gets the same as comma-separated values.
//
// Playtester.Tests --find fight,treasure [fight,treasure ...]
//   checks the count with real searches, in the style of the limits of the
//   other rules (Calibrate.cs): 100 searches from the numbers 5000 + i * 97
//   with the game's try limit, at each point with its default ranges. A price
//   that is not offered is asked for here all the same, to see how rarely it
//   finds a level.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class SquareTable
    {
        const ulong Spacing = 97;

        // ── --table ─────────────────────────────────────────────────────────

        public static void Make(string scriptDir, string levelDir, int count, ulong first, string file)
        {
            GameDefinition game = MiniDungeons.Create();
            List<(Level Level, ulong Seed)> levels;
            using (var gen = new GeneratorSource())
            {
                if (!gen.Load(Path.Combine(scriptDir, game.Generator.Script)))
                {
                    Console.WriteLine("The script did not load: " + gen.Error);
                    return;
                }
                levels = PersonaReport.Levels(game, gen, first, count);
            }
            if (levels.Count == 0)
            {
                Console.WriteLine("No levels were found.");
                return;
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            PointTable t = Make(game, levels, first);
            if (string.IsNullOrEmpty(file)) file = Path.Combine(levelDir, game.Square.TableFile);
            File.WriteAllText(file, t.Write(
                "The point table of the square (Checks/PointTable.cs): what the player at every point paid on\n" +
                "the development levels. Made with Playtester.Tests --table " + count + " " + first + ". Do not edit it by hand."));
            Console.WriteLine(t.Points.Count + " points on " + t.Levels + " levels in " + Math.Round(clock.Elapsed.TotalMinutes, 1) + " minutes: " + file);
            Console.WriteLine("Games where the player did not reach the exit: " + t.Points.Sum(p => p.Reached.Count(r => !r)) + " of " + t.Points.Count * t.Levels + ".");
        }

        // The table of the game's square on these levels.
        public static PointTable Make(GameDefinition game, List<(Level Level, ulong Seed)> levels, ulong first)
        {
            int n = levels.Count;
            PlayerSquare q = game.Square;
            var t = new PointTable { Game = game.Id, First = first, Spacing = Spacing, Seeds = levels.Select(l => l.Seed).ToList() };
            foreach (PointFact f in q.Facts) t.Facts[f.Fact] = new int[n];
            var points = new List<double[]>();
            for (int f = 0; f <= 100; f += PointTable.Step)
                for (int h = 0; h <= 100; h += PointTable.Step) points.Add(new double[] { f, h });
            var where = Enumerable.Range(0, points.Count).ToDictionary(p => string.Join(" ", points[p]));
            var measures = points.Select(p => q.MeasuresAt(p)).ToArray();
            foreach (double[] p in points)
            {
                var row = new PointRow { Handles = p.Select(h => (int)h).ToList(), Reached = new bool[n] };
                foreach (PointMeasure m in q.MeasuresAt(p)) row.Prices[m.Id] = new int[n];
                t.Points.Add(row);
            }
            Parallel.For(0, n, i =>
            {
                GameDefinition g = game.Clone();   // each thread reads its own copy
                var (level, seed) = levels[i];
                foreach (MapFact f in PointPlay.Facts(g, level)) t.Facts[f.Name][i] = f.Value;
                Playtrace[] games = points.Select(p => Agents.Play(g, level, seed, PointPlay.Player(g, p))).ToArray();
                for (int p = 0; p < points.Count; ++p)
                {
                    t.Points[p].Reached[i] = games[p].Result == PlayResult.Won;
                    foreach (PointMeasure m in measures[p])
                    {
                        Playtrace other = games[where[string.Join(" ", q.Counterpart(points[p], m.Scale))]];
                        t.Points[p].Prices[m.Id][i] = (int)Math.Round(PointPlay.Read(g, level, m, games[p], other).Value);
                    }
                }
            });
            return t;
        }

        // ── --ranges ────────────────────────────────────────────────────────

        public static void Ranges(string levelDir, string file)
        {
            GameDefinition game = MiniDungeons.Create();
            string problem = PointTable.LoadFor(game, levelDir);
            if (problem.Length > 0)
            {
                Console.WriteLine(problem);
                return;
            }
            PlayerSquare q = game.Square;
            int n = q.Table.Levels;
            Console.WriteLine("What each point of the square asks for, from the point table (" + n + " levels). A range is offered when at least " +
                              SquareGoal.LevelsNeeded + " of the levels pass.");
            Console.WriteLine();
            Console.WriteLine("| fight | treasure | deciding price | shows up in | default range | \"at least\" can be | \"at most\" can be | levels that pass with the defaults |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|");
            var csv = new StringBuilder("fight,treasure,reached,price,shows_up,default_min,default_max,offered,at_least_from,at_least_to,at_most_from,at_most_to,passing\n");
            int noGoal = 0;
            foreach (PointRow row in q.Table.Points)
            {
                double[] at = row.Handles.Select(h => (double)h).ToArray();
                SquareGoal.Pick(game, at);
                List<DecidingPrice> all = SquareGoal.Deciding(q, at);
                int passing = SquareGoal.Passing(game), reached = row.Reached.Count(r => r);
                string where = "| " + row.Handles[0] + " | " + row.Handles[1] + " | ";
                if (all.Count == 0) Console.WriteLine(where + "nothing to test | | | | | |");
                if (!all.Exists(d => d.Offered)) ++noGoal;
                foreach (DecidingPrice d in all)
                {
                    OfferedRange o = d.Offered ? SquareGoal.Offers(game, d.Id) : null;
                    string range = d.ShowsUp == 0 ? "none" : d.DefaultMin + " to " + d.DefaultMax;
                    Console.WriteLine(where + d.Label + " | " + d.ShowsUp + " of " + reached + " | " + range + (d.Offered ? "" : ", not offered") + " | " +
                                      (o == null ? " | " : o.AtLeastFrom + " to " + o.AtLeastTo + " | " + o.AtMostFrom + " to " + o.AtMostTo) + " | " +
                                      passing + " |");
                    csv.Append(string.Join(",", row.Handles[0], row.Handles[1], reached, d.Id, d.ShowsUp, d.DefaultMin, d.DefaultMax, d.Offered ? 1 : 0,
                                           o?.AtLeastFrom, o?.AtLeastTo, o?.AtMostFrom, o?.AtMostTo, passing)).Append('\n');
                }
            }
            Console.WriteLine();
            Console.WriteLine(noGoal + " of " + q.Table.Points.Count + " points have no price that is offered.");
            if (!string.IsNullOrEmpty(file)) File.WriteAllText(file, csv.ToString());
        }

        // ── --find ──────────────────────────────────────────────────────────

        const int Searches = 100;
        const ulong FirstSearch = 5000;

        public static void Find(string scriptDir, string levelDir, List<string> points)
        {
            GameDefinition probe = MiniDungeons.Create();
            string problem = PointTable.LoadFor(probe, levelDir);
            using (var source = new GeneratorSource())
            {
                if (problem.Length == 0 && !source.Load(Path.Combine(scriptDir, probe.Generator.Script)))
                    problem = "The script did not load: " + source.Error;
                if (problem.Length > 0)
                {
                    Console.WriteLine(problem);
                    return;
                }
                Console.WriteLine(Searches + " searches at each point, from the numbers " + FirstSearch + " + i * " + Spacing + ", with up to " +
                                  probe.Generator.TryLimit.Value + " tries each.");
                Console.WriteLine();
                Console.WriteLine("| point | default ranges | development levels that pass | searches that find a level | tries per search |");
                Console.WriteLine("|---|---|---|---|---|");
                foreach (string text in points)
                {
                    GameDefinition game = probe.Clone();
                    double[] at = text.Split(',').Select(h => double.Parse(h, CultureInfo.InvariantCulture)).ToArray();
                    if (!SquareGoal.Pick(game, at))
                    {
                        Console.WriteLine("| " + text + " | not a point of the square | | | |");
                        continue;
                    }
                    at = SquareGoal.Picked(game).ToArray();
                    List<DecidingPrice> all = SquareGoal.Deciding(game.Square, at).FindAll(d => d.ShowsUp > 0);
                    bool offered = all.TrueForAll(d => d.Offered);
                    int found = 0, tries = 0;
                    for (int i = 0; i < Searches; ++i)
                    {
                        ulong number = FirstSearch + (ulong)i * Spacing;
                        GenerationReport r = offered ? GenerationLoop.GenerateUntilPass(game, source, number) : ByHand(probe, source, number, at, all);
                        tries += r.Tries;
                        if (r.Passed) ++found;
                    }
                    Console.WriteLine("| " + SquareGoal.At(at) + " | " +
                                      string.Join(", ", all.Select(d => d.Label + " " + d.DefaultMin + " to " + d.DefaultMax + (d.Offered ? "" : " (not offered)"))) +
                                      " | " + PassingByHand(game.Square.Table, at, all) + " of " + game.Square.Table.Levels + " | " + found + " of " + Searches +
                                      " | " + (tries / (double)Searches).ToString("0.0", CultureInfo.InvariantCulture) + " |");
                }
            }
        }

        // One search that asks for every deciding price of the point, also
        // one that is not offered. The game's own goal leaves such a price
        // out, so this checks the ranges here.
        static GenerationReport ByHand(GameDefinition goalOff, GeneratorSource source, ulong number, double[] at, List<DecidingPrice> all)
        {
            var report = new GenerationReport { TryLimit = goalOff.Generator.TryLimit.Value };
            for (int t = 0; t < report.TryLimit && !report.Passed; ++t)
            {
                ulong seed = number + (ulong)t;
                Level level = source.Generate(goalOff, seed);
                report.Tries = t + 1;
                if (!Checks.AllPassed(Checks.RunChecks(goalOff, level, seed, true))) continue;
                PointResult r = PointPlay.Play(goalOff, level, seed, at);
                report.Passed = r.Game.Result == PlayResult.Won && all.TrueForAll(d =>
                {
                    double v = d.Fact != null ? r.Facts.Find(f => f.Name == d.Id).Value : r.Values.Find(x => x.Measure.Id == d.Id).Value;
                    return v >= d.DefaultMin && v <= d.DefaultMax;
                });
            }
            return report;
        }

        static int PassingByHand(PointTable t, double[] at, List<DecidingPrice> all)
        {
            PointRow row = t.At(at);
            return Enumerable.Range(0, t.Levels).Count(i => row.Reached[i] && all.TrueForAll(d =>
            {
                int v = (d.Fact != null ? t.Facts[d.Id] : row.Prices[d.Id])[i];
                return v >= d.DefaultMin && v <= d.DefaultMax;
            }));
        }
    }
}
