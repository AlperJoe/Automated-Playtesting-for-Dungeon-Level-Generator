// Measures the slider limits of the player-list rules
// (Playtester.Tests --limits [check ids]).
//
// It works like --calibrate (Calibrate.cs), which leaves out the rules that
// play agents: a value is offered when a search of the game's try limit (50)
// finds a level from at least 70 of 100 level numbers (5000 + i * 97), with
// the rule on and every other rule at its default. One end of a range moves
// at a time while the other end stays at its default.
//   - "Treasure for cowards and killers": at least N treasures, N from 1 to 7.
//   - "A close call for the killer": at least X HP with at most 5, and at
//     most Y HP with at least 1.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class LimitsReport
    {
        const int Starts = 100;
        const ulong FirstStart = 5000, StartStep = 97;

        public static void Run(string scriptDir, ICollection<string> only)
        {
            GameDefinition probe = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                if (!source.Load(Path.Combine(scriptDir, probe.Generator.Script)))
                {
                    Console.WriteLine("cannot load the script: " + source.Error);
                    return;
                }
                Console.WriteLine(Starts + " level numbers per value, try limit " + probe.Generator.TryLimit.Value +
                                  ", a value is kept when it finds a level 70% of the time.");
                if (only.Count == 0 || only.Contains("treasure_for_all"))
                {
                    Console.WriteLine("\nTreasure for cowards and killers, at least N treasures:");
                    for (int n = 1; n <= 7; ++n)
                        Print("  " + n, Rate(source, "treasure_for_all", ("min", n)));
                }
                if (only.Count == 0 || only.Contains("close_call"))
                {
                    Console.WriteLine("\nA close call for the killer, at least X HP (at most 5):");
                    for (int x = 1; x <= 5; ++x)
                        Print("  " + x, Rate(source, "close_call", ("min", x), ("max", 5)));
                    Console.WriteLine("A close call for the killer, at most Y HP (at least 1):");
                    for (int y = 5; y >= 1; --y)
                        Print("  " + y, Rate(source, "close_call", ("min", 1), ("max", y)));
                }
            }
        }

        static void Print(string what, (double rate, double tries, double ms) r)
        {
            Console.WriteLine(what + ": " + Math.Round(r.rate * 100) + "%, " + r.tries.ToString("0.0") + " tries and " +
                              Math.Round(r.ms) + " ms per search" + (r.rate >= 0.70 ? "" : "   (below the limit)"));
        }

        static (double, double, double) Rate(GeneratorSource source, string checkId, params (string id, int value)[] values)
        {
            GameDefinition g = MiniDungeons.Create();
            g.CheckSetting(checkId, "enabled").Value = 1;
            foreach (var (id, value) in values) g.CheckSetting(checkId, id).Value = value;
            int found = 0, tries = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < Starts; ++i)
            {
                GenerationReport r = GenerationLoop.GenerateUntilPass(g, source, FirstStart + (ulong)i * StartStep);
                tries += r.Tries;
                if (r.Passed) ++found;
            }
            return ((double)found / Starts, (double)tries / Starts, clock.Elapsed.TotalMilliseconds / Starts);
        }
    }
}
