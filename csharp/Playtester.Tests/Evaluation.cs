// Evaluates the designer's agent rules (Playtester.Tests --evaluate [searches] [file]).
//
// For each setting below, the generation loop searches from new level
// numbers (200000 + i*97, not the 300 levels the rules and scales were
// measured on), and every level it delivers is measured four ways:
//   E1  without agents: the monsters the hero must fight, the monsters near
//       and far from the shortest way, the treasures on it, and how far the
//       other treasures lie from it. These show whether the levels change,
//       and the proof does not rest on the agents that tested them.
//   E2  by other players: the players at 25, 50 and 75 on each scale play
//       the level, so a rule's effect can be seen beyond its two testers.
//   E3  on other rolls: each rule that is on is checked again with 10 other
//       damage rolls, to see how often its promise holds when chance differs.
//   E4  across axes: the measures of the other scale's testers, to see that
//       a rule leaves the other axis alone.
// It writes one JSON line per level to the file (or the screen).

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
        const int Rolls = 10;

        // A setting: which rules are on, with their ranges.
        class Setting
        {
            public string Name;
            public int[] Fight, Treasure;   // { min, max } or null when the rule is off
        }

        static readonly Setting[] Settings =
        {
            new Setting { Name = "generator" },
            new Setting { Name = "fight 0-3", Fight = new[] { 0, 3 } },
            new Setting { Name = "fight 3-5", Fight = new[] { 3, 5 } },
            new Setting { Name = "fight 6-8", Fight = new[] { 6, 8 } },
            new Setting { Name = "treasure 25-40", Treasure = new[] { 25, 40 } },
            new Setting { Name = "treasure 30-60", Treasure = new[] { 30, 60 } },
            new Setting { Name = "treasure 60-80", Treasure = new[] { 60, 80 } },
            new Setting { Name = "both", Fight = new[] { 3, 5 }, Treasure = new[] { 30, 60 } },
        };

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
                foreach (Setting s in Settings)
                {
                    GameDefinition game = MiniDungeons.Create();
                    Set(game, "fights", s.Fight);
                    Set(game, "treasure_detour", s.Treasure);
                    int found = 0, tries = 0;
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var reports = new List<GenerationReport>();
                    for (int i = 0; i < searches; ++i)
                    {
                        GenerationReport r = GenerationLoop.GenerateUntilPass(game, source, First + (ulong)i * Step);
                        tries += r.Tries;
                        if (!r.Passed) continue;
                        ++found;
                        reports.Add(r);
                    }
                    double ms = clock.Elapsed.TotalMilliseconds / searches;
                    foreach (GenerationReport r in reports) output.AppendLine(Line(game, s, r));
                    Console.WriteLine(s.Name + ": found " + found + " of " + searches + ", " +
                                      F(tries / (double)searches) + " tries and " + F(ms) + " ms per search");
                }
            }
            if (string.IsNullOrEmpty(file)) Console.Write(output);
            else File.WriteAllText(file, output.ToString());
        }

        static void Set(GameDefinition game, string rule, int[] range)
        {
            game.CheckSetting(rule, "enabled").Value = range != null ? 1 : 0;
            if (range == null) return;
            game.CheckSetting(rule, "min").Value = range[0];
            game.CheckSetting(rule, "max").Value = range[1];
        }

        // One delivered level as a JSON line.
        static string Line(GameDefinition game, Setting s, GenerationReport r)
        {
            Level level = r.Level;
            ulong seed = r.Seed;
            var v = new List<string>
            {
                Q("setting") + ":" + Q(s.Name),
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

            // The four testers, and E2: the players at 25, 50 and 75 on each scale.
            foreach (Spectrum sp in game.Spectra)
                foreach (int h in new[] { 0, 25, 50, 75, 100 })
                {
                    Playtrace t = Agents.Play(game, level, seed, sp.AtHandle(game, h));
                    string key = sp.Id + "@" + h;
                    v.Add(Q(key) + ":{" + string.Join(",", new[] { "extra_threats", "stat_left", "extra_steps", "taken:treasure" }
                        .Select(m => Q(m) + ":" + F(Measures.Of(game, level, t, m)))) +
                          "," + Q("won") + ":" + (t.Result == PlayResult.Won ? 1 : 0) + "}");
                }

            // E3: each rule that is on, checked again with other rolls.
            foreach (string id in new[] { "fights", "treasure_detour" })
            {
                Check rule = game.Goal.Checks.Find(c => c.Id == id);
                if (Def.Setting(rule, "enabled", 0) == 0) continue;
                int held = 0;
                for (int k = 1; k <= Rolls; ++k)
                    if (Checks.Measure(game, level, rule, unchecked(seed + (ulong)k * 7919UL)).Passed) ++held;
                v.Add(Q("rolls_" + id) + ":" + held);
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
