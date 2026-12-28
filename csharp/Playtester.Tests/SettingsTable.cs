// Searches with many settings of the designer's agent rules and prints one
// table (Playtester.Tests --settings [first row] [last row]).
//
// Like the evaluation (Evaluation.cs), every setting searches from new level
// numbers, 200000 + i * 97, not the levels the rules were measured on, with
// 100 searches each and the game's try limit (50). For each setting the table
// gives how many searches found a level, the tries and the time per search.
// For the default setting of each agent rule it also checks every delivered
// level again with 10 other damage rolls (as in E3), and gives on how many of
// them the rule holds on average.
// The rows can be split between two runs with [first row] [last row].

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class SettingsTable
    {
        const ulong First = 200000, Step = 97;
        const int Searches = 100, Rolls = 10;

        class Row
        {
            public string Group, Name;
            public (string check, string setting, int value)[] Values;
            public string RollsOf;   // the rule to check on other rolls, or null
        }

        static Row R(string group, string name, string rollsOf, params (string, string, int)[] values) =>
            new Row { Group = group, Name = name, Values = values, RollsOf = rollsOf };

        static readonly Row[] Rows = BuildRows();

        static Row[] BuildRows()
        {
            var rows = new List<Row> { R("none", "generator alone", null) };
            foreach (var (lo, hi) in new[] { (0, 3), (1, 3), (2, 4), (3, 5), (4, 6), (5, 7), (6, 8) })
                rows.Add(R("fight", "extra fights " + lo + " to " + hi, lo == 3 ? "fights" : null,
                           ("fights", "enabled", 1), ("fights", "min", lo), ("fights", "max", hi)));
            foreach (int keep in new[] { 20, 25, 35 })
                rows.Add(R("fight", "extra fights 3 to 5, coward keeps " + keep, null,
                           ("fights", "enabled", 1), ("fights", "keep", keep)));
            foreach (var (lo, hi) in new[] { (25, 40), (30, 60), (40, 70), (50, 80), (60, 80), (80, 100) })
                rows.Add(R("treasure", "extra steps " + lo + " to " + hi, lo == 30 ? "treasure_detour" : null,
                           ("treasure_detour", "enabled", 1), ("treasure_detour", "min", lo), ("treasure_detour", "max", hi)));
            foreach (int keep in new[] { 0, 2, 3 })
                rows.Add(R("treasure", "extra steps 30 to 60, runner passes at most " + keep, null,
                           ("treasure_detour", "enabled", 1), ("treasure_detour", "keep", keep)));
            for (int n = 1; n <= 7; ++n)
                rows.Add(R("treasure for all", "at least " + n + " treasures", n == 6 ? "treasure_for_all" : null,
                           ("treasure_for_all", "enabled", 1), ("treasure_for_all", "min", n)));
            foreach (var (lo, hi) in new[] { (1, 5), (1, 1), (1, 3), (6, 10), (1, 10), (11, 20) })
                rows.Add(R("close call", "killer HP " + lo + " to " + hi, lo == 1 && hi == 5 ? "close_call" : null,
                           ("close_call", "enabled", 1), ("close_call", "min", lo), ("close_call", "max", hi)));
            rows.Add(R("both", "fight 3 to 5 and treasure 30 to 60", null,
                       ("fights", "enabled", 1), ("treasure_detour", "enabled", 1)));
            return rows.ToArray();
        }

        public static void Run(string scriptDir, int firstRow, int lastRow)
        {
            GameDefinition probe = MiniDungeons.Create();
            using (var source = new GeneratorSource())
            {
                if (!source.Load(Path.Combine(scriptDir, probe.Generator.Script)))
                {
                    Console.WriteLine("cannot load the script: " + source.Error);
                    return;
                }
                lastRow = Math.Min(lastRow, Rows.Length - 1);
                for (int i = firstRow; i <= lastRow; ++i)
                {
                    Row row = Rows[i];
                    GameDefinition game = MiniDungeons.Create();
                    foreach (var (check, setting, value) in row.Values) game.CheckSetting(check, setting).Value = value;
                    int found = 0, tries = 0;
                    var kept = new List<GenerationReport>();
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    for (int s = 0; s < Searches; ++s)
                    {
                        GenerationReport r = GenerationLoop.GenerateUntilPass(game, source, First + (ulong)s * Step);
                        tries += r.Tries;
                        if (r.Passed) { ++found; kept.Add(r); }
                    }
                    double ms = clock.Elapsed.TotalMilliseconds / Searches;
                    string rolls = "";
                    if (row.RollsOf != null && kept.Count > 0)
                    {
                        Check rule = game.Goal.Checks.Find(c => c.Id == row.RollsOf);
                        var held = kept.Select(r => Checks.HoldsOnRolls(game, r.Level, rule, r.Seed, Rolls)).ToList();
                        rolls = F(held.Average()) + " of " + Rolls + ", all " + Rolls + " in " + held.Count(h => h == Rolls);
                    }
                    Console.WriteLine("| " + i + " | " + row.Group + " | " + row.Name + " | " + found + " | " +
                                      F(tries / (double)Searches) + " | " + Math.Round(ms) + " | " + rolls + " |");
                }
            }
        }

        public static int Count => Rows.Length;

        static string F(double x) => x.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
