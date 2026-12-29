// Measures the points of the square on generated MiniDungeons levels
// (Playtester.Tests --square [levels] [first number] [file]).
//
// It makes the development levels the way the other reports do (level
// numbers first, first + 97, ...) and lets the player at every point of the
// square, in steps of 10 on both scales, play each level once with the damage
// rolled like the real game. For every measure it prints the average, the
// quartiles and in how many levels the point's player differs from its
// counterpart: the same point with the handle at 50 on the scale whose wish
// the measure prices, on the same levels with the same damage. The map facts
// come first, on their own, because no agent plays for them, with how many
// levels lie in a fact's default range.
//
// The screen shows each point with the measures its sides pick. The file gets
// every measure at every point as comma-separated values, with a column that
// says whether the point picks it, so that ranges can be looked at later.
//
// How to read the numbers:
//   - Every level counts, a lost game too: it leaves 0 HP and ends early.
//   - The quartiles are the values a quarter, half and three quarters of the
//     way along the sorted levels.
//   - "Differs" compares with the counterpart measured in the same way. For
//     a price the counterpart's number is 0. HP at the exit and the monsters
//     left alive are the point's own numbers, so there it is the
//     counterpart's own number.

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

            // counterparts[point][measure]: where its counterpart stands in
            // `points`. The steps pass through 50, so it is always there.
            int[][] counterparts = points.Select(at => measures.Select(m =>
            {
                List<double> c = game.Square.Counterpart(at, m.Scale);
                return points.FindIndex(p => p.SequenceEqual(c));
            }).ToArray()).ToArray();

            // values[point][measure][level]
            var values = points.Select(_ => measures.Select(m => new PointValue[n]).ToArray()).ToArray();
            var died = points.Select(_ => new bool[n]).ToArray();
            var facts = new List<MapFact>[n];
            Parallel.For(0, n, i =>
            {
                GameDefinition g = game.Clone();   // each thread reads its own copy
                var (level, seed) = levels[i];
                facts[i] = PointPlay.Facts(g, level);
                Playtrace[] games = points.Select(at => Agents.Play(g, level, seed, PointPlay.Player(g, at))).ToArray();
                for (int p = 0; p < points.Count; ++p)
                {
                    died[p][i] = games[p].Result == PlayResult.Lost;
                    for (int m = 0; m < measures.Count; ++m)
                        values[p][m][i] = PointPlay.Read(g, level, measures[m], games[p], games[counterparts[p][m]]);
                }
            });

            Console.WriteLine(n + " generated levels, numbers " + first + " + i * 97. The player at each point plays each level once, " +
                              "with the same damage for all of them.");
            Console.WriteLine();
            Console.WriteLine("Map facts (read from the map, no agent plays):");
            Console.WriteLine();
            Console.WriteLine("| fact | average | quarter | middle | three quarters | levels in the default range |");
            Console.WriteLine("|---|---|---|---|---|---|");
            for (int k = 0; k < game.Square.Facts.Count; ++k)
            {
                PointFact fact = game.Square.Facts[k];
                Row r = Summary(facts.Select(f => (double)f[k].Value).ToArray(), null);
                string range = fact.Range.Count == 0 ? "no range"
                    : facts.Count(f => fact.InRange(f[k].Value)) + " of " + n + " (" + string.Join(", ", fact.Range.Select(p => p.Label.ToLowerInvariant() + " " + p.Value)) + ")";
                Console.WriteLine("| " + fact.Label + " | " + F(r.Average) + " | " + F(r.Quarter) + " | " + F(r.Middle) + " | " + F(r.ThreeQuarters) + " | " + range + " |");
            }

            Console.WriteLine();
            Console.WriteLine("Agent results (the measures each point picks). The counterpart is the same point with the handle at 50 on the scale " +
                              "whose wish the measure prices; (50, 50) is the regular player. HP at the exit and Monsters left alive are the point's " +
                              "own numbers, and the other measures are differences from the counterpart.");
            Console.WriteLine();
            Console.WriteLine("| fight | treasure | deaths | measure | counterpart | average | quarter | middle | three quarters | differs from the counterpart |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|");
            var csv = new StringBuilder("fight,treasure,deaths,measure,picked,counterpart_fight,counterpart_treasure,average,quarter,middle,three_quarters,differs,levels\n");
            for (int p = 0; p < points.Count; ++p)
            {
                List<PointMeasure> picked = game.Square.MeasuresAt(points[p]);
                List<PointFact> inPlace = game.Square.FactsAt(points[p]);
                string at = "| " + F(points[p][0]) + " | " + F(points[p][1]) + " | " + died[p].Count(d => d) + " | ";
                for (int m = 0; m < measures.Count; ++m)
                {
                    Row r = Summary(values[p][m].Select(v => v.Value).ToArray(), values[p][m]);
                    bool on = picked.Contains(measures[m]);
                    double[] c = points[counterparts[p][m]];
                    if (on)
                        Console.WriteLine(at + measures[m].Label + " | (" + F(c[0]) + ", " + F(c[1]) + ") | " + F(r.Average) + " | " + F(r.Quarter) + " | " + F(r.Middle) + " | " +
                                          F(r.ThreeQuarters) + " | " + r.Differs + " of " + n + " |");
                    csv.Append(string.Join(",", F(points[p][0]), F(points[p][1]), died[p].Count(d => d), measures[m].Id, on ? 1 : 0, F(c[0]), F(c[1]), F(r.Average),
                                           F(r.Quarter), F(r.Middle), F(r.ThreeQuarters), r.Differs, n)).Append('\n');
                }
                if (inPlace.Count > 0)
                    Console.WriteLine(at + "map facts: " + string.Join(", ", inPlace.Select(f => f.Label.ToLowerInvariant())) + " | | | | | | |");
                else if (picked.Count == 0)
                    Console.WriteLine(at + "none, the regular player | | | | | | |");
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
