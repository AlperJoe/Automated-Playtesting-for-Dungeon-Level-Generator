// Measures the limits of the designer's rules (Playtester.Tests --calibrate).
//
// A rule's slider should only offer values that still find a level. For each
// rule with an "at least" and an "at most" end, this moves one end at a time
// while the other end stays at its default (as a designer does who moves one
// handle), from many level numbers, with every other rule at its default:
//   - "at least X": the highest X that still finds a level from at least
//     FindRate of the numbers (within the game's try limit);
//   - "at most Y": the lowest Y that still does.
// The "at least" handle then runs from the lowest reading of the raw levels
// (no limit) to that X, and the "at most" handle from that Y to the highest
// raw reading (no limit). Moving both handles close together can still find
// nothing. For a choice (Monster cases), it gives how often each option finds
// a level.
// Values inside the middle 80% of the raw levels always find one, so each
// scan starts at the edge of that middle part. Names of checks after
// --calibrate measure only those checks (two runs can then share the work).
// The numbers it prints are copied into the game definition by hand.

using System;
using System.Collections.Generic;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class Calibrate
    {
        const double FindRate = 0.70;
        const int Starts = 100;          // level numbers per value
        const ulong FirstStart = 5000, StartStep = 97;

        // The middle 80% of the raw levels' readings, by check id.
        static readonly Dictionary<string, (int lo, int hi)> middle = new Dictionary<string, (int, int)>();
        // The lowest and highest raw readings, by check id.
        static readonly Dictionary<string, (int lo, int hi)> rawRange = new Dictionary<string, (int, int)>();

        public static void Run(string scriptDir, ICollection<string> only)
        {
            GameDefinition game = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                if (!source.Load(System.IO.Path.Combine(scriptDir, game.Generator.Script)))
                {
                    Console.WriteLine("cannot load the script: " + source.Error);
                    return;
                }
                Console.WriteLine("Calibrating " + game.Name + ": " + Starts + " level numbers per value, try limit " +
                                  game.Generator.TryLimit.Value + ", a value is kept when it finds a level " +
                                  (int)(FindRate * 100) + "% of the time.\n");
                RawLevels(game, source);
                foreach (Check c in game.Goal.Checks)
                {
                    if (c.NeedsAgents || (only.Count > 0 && !only.Contains(c.Id))) continue;
                    if (Has(c, "min") && Has(c, "max")) Range(source, c.Id);
                    foreach (Param p in c.Settings)
                        if (p.Type == ParamType.Choice && p.Editable) Choice(source, c.Id, p.Id);
                }
            }
        }

        static bool Has(Check c, string id) => c.Settings.Any(p => p.Id == id);

        // What the raw levels measure: each rule's reading on the first level
        // of each number, before the loop throws any away.
        static void RawLevels(GameDefinition game, GeneratorSource source)
        {
            var seen = new Dictionary<string, List<int>>();
            for (int i = 0; i < Starts * 3; ++i)
            {
                ulong seed = FirstStart + (ulong)i * StartStep;
                Level level = source.Generate(game, seed);
                foreach (Check c in game.Goal.Checks)
                {
                    if (c.Kind != CheckKind.Distance && c.Kind != CheckKind.ThreatsOnWay) continue;
                    CheckResult r = Checks.Measure(game, level, c, seed);
                    if (!r.Ran || r.Value < 0) continue;
                    if (!seen.ContainsKey(c.Id)) seen[c.Id] = new List<int>();
                    seen[c.Id].Add(r.Value);
                }
            }
            foreach (var kv in seen)
            {
                List<int> v = kv.Value.OrderBy(x => x).ToList();
                middle[kv.Key] = (v[v.Count / 10], v[v.Count * 9 / 10]);
                rawRange[kv.Key] = (v.First(), v.Last());
                Console.WriteLine("raw levels, " + game.Goal.Checks.First(c => c.Id == kv.Key).Label + ": " + v.First() + " to " + v.Last() +
                                  ", middle 80% " + v[v.Count / 10] + " to " + v[v.Count * 9 / 10] +
                                  ", median " + v[v.Count / 2]);
            }
            Console.WriteLine();
        }

        // How often a game with this change finds a level.
        static double Rate(GeneratorSource source, Action<GameDefinition> change)
        {
            GameDefinition g = MiniDungeons.Create();
            change(g);
            int found = 0;
            for (int i = 0; i < Starts; ++i)
                if (GenerationLoop.GenerateUntilPass(g, source, FirstStart + (ulong)i * StartStep).Passed) ++found;
            return (double)found / Starts;
        }

        static void Range(GeneratorSource source, string checkId)
        {
            GameDefinition probe = MiniDungeons.Create();
            Param minP = probe.CheckSetting(checkId, "min"), maxP = probe.CheckSetting(checkId, "max");
            string label = probe.Goal.Checks.First(c => c.Id == checkId).Label;
            void On(GameDefinition g)
            {
                Param e = g.CheckSetting(checkId, "enabled");
                if (e != null) e.Value = 1;
            }

            (int lo, int hi) mid = middle.TryGetValue(checkId, out var m) ? m : (minP.Value, maxP.Value);

            // "At least X", the upper end at its default: up from the middle's
            // top until it fails twice.
            Console.WriteLine(label + ", at least X (at most " + maxP.Value + "):");
            int high = mid.hi, misses = 0;
            for (int x = mid.hi; x <= maxP.Value && misses < 2; ++x)
            {
                double r = Rate(source, g => { On(g); g.CheckSetting(checkId, "min").Value = x; });
                Console.WriteLine("  " + x + ": " + Percent(r));
                if (r >= FindRate) { high = x; misses = 0; }
                else ++misses;
            }

            // "At most Y", the lower end at its default: down from the
            // middle's bottom until it fails twice.
            Console.WriteLine(label + ", at most Y (at least " + minP.Value + "):");
            int low = mid.lo;
            misses = 0;
            for (int y = mid.lo; y >= minP.Value && misses < 2; --y)
            {
                double r = Rate(source, g => { On(g); g.CheckSetting(checkId, "max").Value = y; });
                Console.WriteLine("  " + y + ": " + Percent(r));
                if (r >= FindRate) { low = y; misses = 0; }
                else ++misses;
            }
            (int lo, int hi) raw = rawRange.TryGetValue(checkId, out var w) ? w : (minP.Min, maxP.Max);
            Console.WriteLine("=> " + label + ": at least from " + raw.lo + " to " + high +
                              ", at most from " + low + " to " + raw.hi + "\n");
        }

        static void Choice(GeneratorSource source, string checkId, string paramId)
        {
            GameDefinition probe = MiniDungeons.Create();
            Param p = probe.CheckSetting(checkId, paramId);
            for (int o = 1; o < p.Options.Count; ++o)
            {
                int option = o;
                double r = Rate(source, g => g.CheckSetting(checkId, paramId).Value = option);
                Console.WriteLine(p.Label + " = " + p.Options[o] + ": " + Percent(r) + (r >= FindRate ? "" : "   (below the limit)"));
            }
            Console.WriteLine();
        }

        static string Percent(double r) => Math.Round(r * 100) + "%";
    }
}
