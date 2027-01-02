// Playtester.Tests --loop [searches] [first number] [tries]
//   measures the guided change loop (ChangeLoop). At seven points of the
//   square it runs [searches] searches from the numbers first + i * 97 (5000
//   by default, the numbers the limits are found with), twice: with the
//   point's default ranges, and with the first deciding price narrowed to the
//   two values in the middle of its default. It counts the four labels, the
//   changes kept, the damage changed, the time, and on how many of 10 other
//   damage rolls on the same map the player still fits. Each search uses the
//   game's try limit (50), or [tries]. With 1 try the loop starts from the
//   first level whenever that level does not fit, so it measures the loop
//   itself.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class LoopReport
    {
        const ulong Spacing = 97;

        static readonly double[][] Points =
        {
            new[] { 100.0, 50 }, new[] { 50.0, 100 }, new[] { 0.0, 50 }, new[] { 100.0, 100 },
            new[] { 0.0, 100 }, new[] { 100.0, 0 }, new[] { 80.0, 80 },
        };

        class Row
        {
            public string Point = "", Setting = "";
            public List<ChangeReport> Loops = new List<ChangeReport>();
            public List<int> Tries = new List<int>();
        }

        public static void Run(string scriptDir, string levelDir, int searches, ulong first, int tries)
        {
            GameDefinition template = MiniDungeons.Create();
            if (tries > 0) template.Generator.TryLimit.Value = tries;
            string problem = PointTable.LoadFor(template, levelDir);
            if (problem.Length > 0)
            {
                Console.WriteLine(problem);
                return;
            }
            var jobs = new List<(double[] At, bool Narrow)>();
            foreach (double[] at in Points)
            {
                jobs.Add((at, false));
                jobs.Add((at, true));
            }
            var rows = new Row[jobs.Count];
            Parallel.For(0, jobs.Count, j =>
            {
                var (at, narrow) = jobs[j];
                GameDefinition game = template.Clone();
                SquareGoal.Pick(game, at);
                var row = new Row { Point = SquareGoal.At(at) };
                if (narrow)
                {
                    DecidingPrice d = SquareGoal.Used(game.Square, at)[0];
                    int middle = (d.DefaultMin + d.DefaultMax) / 2;
                    Param lo = d.Range.Find(p => p.Id == "min"), hi = d.Range.Find(p => p.Id == "max");
                    lo.Value = middle;
                    hi.Value = middle + 1;
                    row.Setting = d.Id + " " + middle + " to " + (middle + 1);
                }
                else
                {
                    row.Setting = "defaults: " + string.Join(", ", SquareGoal.Used(game.Square, at).Select(d => d.Id + " " + d.DefaultMin + " to " + d.DefaultMax));
                }
                using (var gen = new GeneratorSource())
                {
                    if (!gen.Load(Path.Combine(scriptDir, game.Generator.Script))) return;
                    for (int i = 0; i < searches; ++i)
                    {
                        GenerationReport r = ChangeLoop.Generate(game, gen, first + (ulong)i * Spacing);
                        row.Loops.Add(r.Loop);
                        row.Tries.Add(r.Tries);
                    }
                }
                rows[j] = row;
            });

            Console.WriteLine("The guided change loop: " + searches + " searches from the numbers " + first + " + i * " + Spacing +
                              ", at most " + template.Generator.TryLimit.Value + " tries each.");
            Console.WriteLine();
            Console.WriteLine("| point | setting | generated | positions | damage | no fit | changes kept (when changed) | damage changed, HP (when damage) | fits on other rolls, of 10 (generated / positions / damage) | seconds a search (most) |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (Row row in rows.Where(r => r != null))
            {
                List<ChangeReport> loops = row.Loops;
                int Count(FitLabel l) => loops.Count(x => x.Label == l);
                string Mean(IEnumerable<double> v) => v.Any() ? v.Average().ToString("0.0") : "-";
                var changed = loops.Where(x => x.Label == FitLabel.Positions || x.Label == FitLabel.Damage).ToList();
                var damaged = loops.Where(x => x.Label == FitLabel.Damage).ToList();
                string Other(FitLabel l) => Mean(loops.Where(x => x.Label == l).Select(x => (double)x.OtherRollsFit));
                Console.WriteLine("| " + row.Point + " | " + row.Setting + " | " + Count(FitLabel.Generated) + " | " + Count(FitLabel.Positions) + " | " +
                                  Count(FitLabel.Damage) + " | " + Count(FitLabel.NoFit) + " | " + Mean(changed.Select(x => (double)x.Changes.Count)) + " | " +
                                  Mean(damaged.Select(x => (double)x.DamageTotal)) + " | " + Other(FitLabel.Generated) + " / " + Other(FitLabel.Positions) + " / " +
                                  Other(FitLabel.Damage) + " | " + Mean(loops.Select(x => x.Seconds)) + " (" + loops.Max(x => x.Seconds).ToString("0.0") + ") |");
            }
        }
    }
}
