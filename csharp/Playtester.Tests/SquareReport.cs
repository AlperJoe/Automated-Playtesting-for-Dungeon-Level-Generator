// Measures the points of the square on generated MiniDungeons levels
// (Playtester.Tests --square [levels] [first number] [file]).
//
// It makes the development levels the way the other reports do (level
// numbers first, first + 97, ...) and lets the player at every point of the
// square, in steps of 10 on both scales, play each level once with the damage
// rolled like the real game. For every measure it prints the average, the
// quartiles and in how many levels the point's player differs from the
// regular player, who plays the same levels with the same damage. The map
// facts come first, on their own, because no agent plays for them.
//
// The screen shows each point with the measures its sides pick. The file gets
// every measure at every point as comma-separated values, with a column that
// says whether the point picks it, so that ranges can be looked at later.
//
// How to read the numbers:
//   - Every level counts, a lost game too: it leaves 0 HP and ends early.
//   - The quartiles are the values a quarter, half and three quarters of the
//     way along the sorted levels.
//   - "Differs" compares with the regular player measured in the same way. For
//     treasures only a fighter gets, that is what the regular player leaves.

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
    static class SquareReport
    {
        const int Step = 10;

        // One measure at one point, over all the levels.
        class Row
        {
            public double Average, Quarter, Middle, ThreeQuarters;
            public int Differs;
        }

        public static void Run(string scriptDir, int count, ulong first, string file)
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
            int n = levels.Count;
            if (n == 0)
            {
                Console.WriteLine("No levels were found.");
                return;
            }

            var points = new List<double[]>();
            for (int f = 0; f <= 100; f += Step)
                for (int t = 0; t <= 100; t += Step) points.Add(new double[] { f, t });
            List<PointMeasure> measures = game.Square.Measures;

            // values[point][measure][level]
            var values = points.Select(_ => measures.Select(m => new PointValue[n]).ToArray()).ToArray();
            var died = points.Select(_ => new bool[n]).ToArray();
            var facts = new List<MapFact>[n];
            Parallel.For(0, n, i =>
            {
                GameDefinition g = game.Clone();   // each thread reads its own copy
                var (level, seed) = levels[i];
                facts[i] = PointPlay.Facts(g, level);
                Playtrace neutral = Agents.Play(g, level, seed, g.FindPersona(g.Square.Neutral));
                Playtrace[] others = measures.Select(m => m.Other.Count > 0 ? Agents.Play(g, level, seed, PointPlay.Player(g, m.Other)) : null).ToArray();
                for (int p = 0; p < points.Count; ++p)
                {
                    Playtrace t = Agents.Play(g, level, seed, PointPlay.Player(g, points[p]));
                    died[p][i] = t.Result == PlayResult.Lost;
                    for (int m = 0; m < measures.Count; ++m)
                        values[p][m][i] = PointPlay.Read(g, level, measures[m], t, neutral, others[m]);
                }
            });

            Console.WriteLine(n + " generated levels, numbers " + first + " + i * 97. The player at each point plays each level once, " +
                              "beside the regular player with the same damage.");
            Console.WriteLine();
            Console.WriteLine("Map facts (read from the map, no agent plays):");
            Console.WriteLine();
            Console.WriteLine("| fact | average | quarter | middle | three quarters |");
            Console.WriteLine("|---|---|---|---|---|");
            for (int k = 0; k < game.Square.Facts.Count; ++k)
            {
                Row r = Summary(facts.Select(f => (double)f[k].Value).ToArray(), null);
                Console.WriteLine("| " + game.Square.Facts[k].Label + " | " + F(r.Average) + " | " + F(r.Quarter) + " | " + F(r.Middle) + " | " + F(r.ThreeQuarters) + " |");
            }

            Console.WriteLine();
            Console.WriteLine("Agent results (the measures each point picks):");
            Console.WriteLine();
            Console.WriteLine("| fight | treasure | deaths | measure | average | quarter | middle | three quarters | differs from the regular player |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
            var csv = new StringBuilder("fight,treasure,deaths,measure,picked,average,quarter,middle,three_quarters,differs,levels\n");
            for (int p = 0; p < points.Count; ++p)
            {
                List<PointMeasure> picked = game.Square.MeasuresAt(points[p]);
                List<PointFact> inPlace = game.Square.FactsAt(points[p]);
                string at = "| " + F(points[p][0]) + " | " + F(points[p][1]) + " | " + died[p].Count(d => d) + " | ";
                for (int m = 0; m < measures.Count; ++m)
                {
                    Row r = Summary(values[p][m].Select(v => v.Value).ToArray(), values[p][m]);
                    bool on = picked.Contains(measures[m]);
                    if (on)
                        Console.WriteLine(at + measures[m].Label + " | " + F(r.Average) + " | " + F(r.Quarter) + " | " + F(r.Middle) + " | " +
                                          F(r.ThreeQuarters) + " | " + r.Differs + " of " + n + " |");
                    csv.Append(string.Join(",", F(points[p][0]), F(points[p][1]), died[p].Count(d => d), measures[m].Id, on ? 1 : 0, F(r.Average),
                                           F(r.Quarter), F(r.Middle), F(r.ThreeQuarters), r.Differs, n)).Append('\n');
                }
                if (inPlace.Count > 0)
                    Console.WriteLine(at + "map facts: " + string.Join(", ", inPlace.Select(f => f.Label.ToLowerInvariant())) + " | | | | | |");
                else if (picked.Count == 0)
                    Console.WriteLine(at + "none, the regular player | | | | | |");
            }
            if (string.IsNullOrEmpty(file)) return;
            File.WriteAllText(file, csv.ToString());
            Console.WriteLine();
            Console.WriteLine("Every measure at every point is in " + file + ".");
        }

        static Row Summary(double[] v, PointValue[] against)
        {
            double[] s = v.OrderBy(x => x).ToArray();
            return new Row
            {
                Average = v.Average(),
                Quarter = s[s.Length / 4], Middle = s[s.Length / 2], ThreeQuarters = s[s.Length * 3 / 4],
                Differs = against == null ? 0 : against.Count(x => x.Differs),
            };
        }

        static string F(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
