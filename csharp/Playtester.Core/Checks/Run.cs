// Part 4 for the Roguelite mode: a run of levels played one after another.
// The stats carry from level to level: the HP left at one exit is the HP at
// the next entrance, and potions and monsters keep changing it. So a run is
// harder than its levels one by one.
//
// Each level is made with the generation loop, so it passes its own checks
// from full stats. Then the solver plays the levels in order with the carried
// stats. When the hero cannot survive the whole run, the next run seed is
// tried, up to the definition's try limit.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public class RunLevel
    {
        public ulong Seed;                     // the seed the level's generation loop started from
        public GenerationReport Report;        // the level and its own checks
        public List<int> StartStats = new List<int>();   // the stats at this level's entrance
        public SolverResult Solve;             // the solver with the carried stats; null after the run failed
    }

    public class RunReport
    {
        public ulong RunSeed;                  // the run seed that made these levels
        public List<RunLevel> Levels = new List<RunLevel>();
        public bool Survivable;                // the hero can survive every level, one after another
        public int FailedAt = -1;              // the first level the hero cannot survive (0-based), or -1
        public int Stat = -1;                  // the stat that carries the risk (HP), or -1
        public List<int> Chain = new List<int>();   // that stat at each exit reached, in order
        public int Tries;
        public int TryLimit;
        public RandomMode Mode;                // how the solver counted random amounts
    }

    public static class Runs
    {
        public const int Length = 10;

        // The seed of one level of a run. Different runs never share levels,
        // and the numbers stay short enough to read.
        public static ulong LevelSeed(ulong runSeed, int index)
        {
            var rng = new Rng(unchecked(runSeed * 0x9E3779B97F4A7C15UL + (ulong)index + 1UL));
            return rng.Next() % 1000000000UL;
        }

        // Makes a run from `runSeed`, or from the next run seeds when the hero
        // cannot survive it. When no run within the try limit can be survived,
        // the run of the first seed is returned, with where it fails.
        // Each try makes a whole run of levels (each one with its own tries),
        // so a run gets at most this many tries and the window stays quick.
        public const int RunTryLimit = 10;

        public static RunReport Make(GameDefinition game, ILevelSource source, ulong runSeed, int length = Length)
        {
            RandomMode mode = Checks.SurvivalMode(game);
            int limit = Math.Max(1, Math.Min(game.Generator.TryLimit.Value, RunTryLimit));
            RunReport first = null;
            for (int t = 0; t < limit; ++t)
            {
                RunReport run = Build(game, source, unchecked(runSeed + (ulong)t), length, mode);
                run.Tries = t + 1;
                run.TryLimit = limit;
                if (first == null) first = run;
                if (run.Survivable) return run;
            }
            first.Tries = limit;
            return first;
        }

        // One run from one run seed: the levels, then the solver over all of them.
        public static RunReport Build(GameDefinition game, ILevelSource source, ulong runSeed, int length, RandomMode mode)
        {
            var run = new RunReport { RunSeed = runSeed, Mode = mode, Stat = Solver.MainStat(game, out _) };
            for (int i = 0; i < length; ++i)
            {
                ulong seed = LevelSeed(runSeed, i);
                run.Levels.Add(new RunLevel { Seed = seed, Report = GenerationLoop.GenerateUntilPass(game, source, seed) });
            }
            Chain(game, run, mode);
            return run;
        }

        // Plays the levels in order with the solver, carrying the stats.
        public static void Chain(GameDefinition game, RunReport run, RandomMode mode)
        {
            run.Chain.Clear();
            run.FailedAt = -1;
            List<int> stats = null;
            for (int i = 0; i < run.Levels.Count; ++i)
            {
                RunLevel level = run.Levels[i];
                SolverResult s = Solver.Solve(game, level.Report.Level, stats, mode, level.Report.Seed);
                level.StartStats = stats != null ? new List<int>(stats) : Rules.Start(game, level.Report.Level, 0).Stats;
                level.Solve = s;
                if (!s.Ran || !s.Survivable)
                {
                    run.FailedAt = i;
                    for (int j = i + 1; j < run.Levels.Count; ++j) run.Levels[j].Solve = null;
                    break;
                }
                stats = s.EndStats;
                if (run.Stat >= 0) run.Chain.Add(s.EndStats[run.Stat]);
            }
            run.Survivable = run.FailedAt < 0;
        }
    }
}
