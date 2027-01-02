// Part 4, the main loop: generate a level, check it, and generate again until
// a level passes or the try limit is reached.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Playtester.Core
{
    public class CheckFailures
    {
        public string Id = "";
        public string Label = "";
        public string Hint = "";   // what to change, written in the definition
        public int Count;          // in how many tries this check failed
    }

    public class GenerationReport
    {
        public Level Level = new Level();
        public List<CheckResult> Results = new List<CheckResult>();     // the checks of Level
        public ulong Seed;                                              // the seed that made Level
        public int Tries;
        public int TryLimit;
        public bool Passed;
        public List<CheckFailures> Failures = new List<CheckFailures>(); // checks that failed at least once, most first
        public SideCard SideCard;                                       // what other players do on Level (AddSideCard); null when not asked for
        public ChangeReport Loop;                                       // what the guided change loop did (ChangeLoop); null when it did not run
    }

    public static class GenerationLoop
    {
        // Tries seed, seed+1, seed+2 ... and returns the first level that
        // passes all checks. If none passes within the definition's try limit,
        // it returns the level of the first seed, so the designer sees the map
        // they asked for, with its problems. The same seed always gives the
        // same report. `seen`, when given, is told every level that was tried,
        // with its number and its checks (the guided change loop picks its
        // start level from them).
        public static GenerationReport GenerateUntilPass(GameDefinition game, ILevelSource source, ulong seed,
                                                         Action<Level, ulong, List<CheckResult>> seen = null)
        {
            var report = new GenerationReport { TryLimit = Math.Max(1, game.Generator.TryLimit.Value) };
            for (int t = 0; t < report.TryLimit; ++t)
            {
                ulong s = unchecked(seed + (ulong)t);
                Level level = source.Generate(game, s);
                List<CheckResult> results = Checks.RunChecks(game, level, s, true);
                report.Tries = t + 1;
                seen?.Invoke(level, s, results);
                CountFailures(game, results, report.Failures);
                bool passed = Checks.AllPassed(results);
                if (t == 0 || passed)
                {
                    report.Level = level;
                    report.Results = results;
                    report.Seed = s;
                }
                if (passed)
                {
                    report.Passed = true;
                    break;
                }
            }
            // The loop skips the agents on a level that already failed. The
            // designer sees every agent's game on the level that is shown, so
            // when none passed, the first level is checked again in full.
            if (!report.Passed) report.Results = Checks.RunChecks(game, report.Level, report.Seed);
            report.Failures = SortFailures(report.Failures);
            return report;
        }

        // What other players do on the report's level, for the designer to
        // read beside the square goal (SquareGoal.Card). It plays up to about
        // 30 games, so it is made once for the level the tool shows and never
        // during the search. It never changes whether the level passed.
        // Nothing happens when the goal is off.
        public static void AddSideCard(GameDefinition game, GenerationReport report)
        {
            report.SideCard = report.Level.Empty ? null : SquareGoal.Card(game, report.Level, report.Seed);
        }

        // The same report for a ready-made level: one try, no loop. `seed`
        // rolls its random amounts, like the game started with that seed.
        public static GenerationReport CheckLevel(GameDefinition game, Level level, ulong seed = 0)
        {
            var report = new GenerationReport
            {
                Level = level.Clone(),
                Seed = seed,
                Tries = 1,
                TryLimit = 1,
            };
            report.Results = Checks.RunChecks(game, level, seed);
            report.Passed = Checks.AllPassed(report.Results);
            CountFailures(game, report.Results, report.Failures);
            return report;
        }

        static void CountFailures(GameDefinition game, List<CheckResult> results, List<CheckFailures> failures)
        {
            foreach (var r in results)
            {
                if (!r.Ran || r.Passed) continue;
                CheckFailures f = failures.Find(x => x.Id == r.Id);
                if (f == null)
                {
                    f = new CheckFailures { Id = r.Id, Label = r.Label };
                    foreach (var c in game.Goal.Checks)
                        if (c.Id == r.Id) f.Hint = c.Hint;
                    failures.Add(f);
                }
                ++f.Count;
            }
        }

        // Most failures first. OrderByDescending keeps the order of equal
        // counts, like std::stable_sort in C++.
        static List<CheckFailures> SortFailures(List<CheckFailures> failures)
        {
            return failures.OrderByDescending(f => f.Count).ToList();
        }
    }
}
