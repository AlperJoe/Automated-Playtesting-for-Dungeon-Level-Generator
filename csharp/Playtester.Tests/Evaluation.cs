// Measures the generator's levels on new level numbers
// (Playtester.Tests --evaluate [searches] [file]).
//
// The generation loop searches from the numbers 200000 + i*97, not the 300
// levels the scales and the square were measured on, and every level it
// delivers is measured two ways:
//   E1  without agents: the monsters the hero must fight, the monsters near
//       and far from the shortest way, the treasures on it, and how far the
//       other treasures lie from it.
//   E2  by the players at 0, 25, 50, 75 and 100 on each scale.
// It writes one JSON line per level to the file (or the screen).
//
// It used to compare the generator alone with settings of the four goals of
// the thesis draft, which the square goal replaced (30 December). What is
// left is the baseline. The settings of the square goal come with the new
// evaluation.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class Evaluation
    {
        const ulong First = 200000, Step = 97;

        public static void Run(string scriptDir, int searches, string file)
        {
            var output = new StringBuilder();
            GameDefinition probe = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                if (!source.Load(Path.Combine(scriptDir, probe.Generator.Script)))
                {
                    Console.WriteLine("cannot load the script: " + source.Error);
                    return;
                }
                int found = 0, tries = 0;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var reports = new List<GenerationReport>();
                for (int i = 0; i < searches; ++i)
                {
                    GenerationReport r = GenerationLoop.GenerateUntilPass(probe, source, First + (ulong)i * Step);
                    tries += r.Tries;
                    if (!r.Passed) continue;
                    ++found;
                    reports.Add(r);
                }
                double ms = clock.Elapsed.TotalMilliseconds / searches;
                foreach (GenerationReport r in reports) output.AppendLine(Line(probe, r));
                Console.WriteLine("generator: found " + found + " of " + searches + ", " + F(tries / (double)searches) + " tries and " +
                                  F(ms) + " ms per search");
            }
            if (string.IsNullOrEmpty(file)) Console.Write(output);
            else File.WriteAllText(file, output.ToString());
        }

        // One delivered level as a JSON line.
        static string Line(GameDefinition game, GenerationReport r)
        {
            Level level = r.Level;
            ulong seed = r.Seed;
            var v = new List<string>
            {
                Q("setting") + ":" + Q("generator"),
                Q("seed") + ":" + seed,
                Q("tries") + ":" + r.Tries,
            };

            // E1: the level without agents.
            int start = Checks.StartCell(game, level);
            int forced = Checks.ThreatsOnWay(game, level, start, Checks.WinCells(game, level));
            Check distance = game.Goal.Checks.Find(c => c.Kind == CheckKind.Distance);
            List<int> way = Checks.Measure(game, level, distance, seed).Cells;
            int[] fromWay = FromWay(game, level, way);
            int monster = game.ObjectIndex("monster"), treasure = game.ObjectIndex("treasure");
            int near = 0, far = 0, onWay = 0;
            var treasureDistances = new List<int>();
            for (int c = 0; c < level.Thing.Length; ++c)
            {
                if (level.Thing[c] == monster && fromWay[c] > 0)
                {
                    if (fromWay[c] <= 2) ++near;
                    else ++far;
                }
                if (level.Thing[c] == treasure)
                {
                    if (fromWay[c] == 0) ++onWay;
                    if (fromWay[c] >= 0) treasureDistances.Add(fromWay[c]);
                }
            }
            v.Add(Q("forced") + ":" + forced);
            v.Add(Q("near_monsters") + ":" + near);
            v.Add(Q("far_monsters") + ":" + far);
            v.Add(Q("treasures_on_way") + ":" + onWay);
            v.Add(Q("treasure_distance") + ":" + F(treasureDistances.Count > 0 ? treasureDistances.Average() : 0));
            v.Add(Q("shortest") + ":" + Math.Max(0, way.Count - 1));

            // E2: the players at 0, 25, 50, 75 and 100 on each scale.
            foreach (Spectrum sp in game.Spectra)
                foreach (int h in new[] { 0, 25, 50, 75, 100 })
                {
                    Playtrace t = Agents.Play(game, level, seed, sp.AtHandle(game, h));
                    string key = sp.Id + "@" + h;
                    v.Add(Q(key) + ":{" + string.Join(",", new[] { "extra_threats", "stat_left", "extra_steps", "taken:treasure" }
                        .Select(m => Q(m) + ":" + F(Measures.Of(game, level, t, m)))) +
                          "," + Q("won") + ":" + (t.Result == PlayResult.Won ? 1 : 0) + "}");
                }

            return "{" + string.Join(",", v) + "}";
        }

        // Steps from the nearest tile of `way` to every tile, or -1.
        static int[] FromWay(GameDefinition game, Level level, List<int> way)
        {
            int n = level.Ground.Length;
            var dist = new int[n];
            for (int i = 0; i < n; ++i) dist[i] = -1;
            var open = new Queue<int>();
            foreach (int c in way)
            {
                if (dist[c] >= 0) continue;
                dist[c] = 0;
                open.Enqueue(c);
            }
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (open.Count > 0)
            {
                int c = open.Dequeue();
                int x = c % level.Width, y = c / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + dx[d], ny = y + dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int nb = level.Cell(nx, ny);
                    if (dist[nb] >= 0 || !Checks.Walkable(game, level, nb)) continue;
                    dist[nb] = dist[c] + 1;
                    open.Enqueue(nb);
                }
            }
            return dist;
        }

        static string Q(string s) => "\"" + s + "\"";
        static string F(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
