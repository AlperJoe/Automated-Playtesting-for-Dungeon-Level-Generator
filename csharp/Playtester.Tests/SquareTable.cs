// Playtester.Tests --table [levels] [first number] [file]
//   makes the point table (PointTable) and writes it to the file that the
//   game definition names, or to [file]. It makes the development levels the
//   way the other reports do (level numbers first, first + 97, ...) and lets
//   the player at every point of the square, in steps of 5 on both scales,
//   play each level once with the level's own number. The counterparts a
//   price is read against are points of the table too, so every player plays
//   a level once. It takes 6 to 10 minutes on 2 cores.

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
    }
}
