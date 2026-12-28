// Measures the combined players on generated MiniDungeons levels
// (Playtester.Tests --corners [levels] [first number]).
//
// It makes the development levels the way the other reports do (level
// numbers first, first + 97, ...), lets the coward, the killer, the hunter
// and the two corners on the hunter's side of the treasure scale play each
// level once, with the damage rolled like the real game, and prints what each
// one does. The two corners are the treasure-loving coward (fight 0,
// treasure 100) and the treasure-loving killer (fight 100, treasure 100).
// It answers two questions: does a combined player do both things at once,
// and does the treasure-loving coward take less treasure on some levels? It
// also prints how spread the treasure counts and the HP at the exit are, so
// that the measures of the new rules can be chosen from them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class CornerReport
    {
        class Games
        {
            public string Name = "";
            public List<Playtrace> Traces = new List<Playtrace>();
            public List<int> Treasures = new List<int>(), Extra = new List<int>(), Hp = new List<int>();
        }

        public static void Run(string scriptDir, int count, ulong first)
        {
            GameDefinition game = MiniDungeons.Create();
            using (var gen = new GeneratorSource())
            {
                if (!gen.Load(Path.Combine(scriptDir, game.Generator.Script)))
                {
                    Console.WriteLine("The script did not load: " + gen.Error);
                    return;
                }
                var levels = PersonaReport.Levels(game, gen, first, count);
                Console.WriteLine(levels.Count + " generated levels, numbers " + first + " + i * 97. " +
                                  "Each player plays each level once, with the damage rolled like the game.");

                string[] scales = { "fight", "treasure" };
                var players = new List<(string Name, Persona P)>
                {
                    ("coward", game.FindPersona("coward")),
                    ("killer", game.FindPersona("killer")),
                    ("hunter", game.FindPersona("hunter")),
                    ("treasure-loving coward", Spectrum.Combine(game, scales, new[] { 0.0, 100.0 })),
                    ("treasure-loving killer", Spectrum.Combine(game, scales, new[] { 100.0, 100.0 })),
                };

                var all = new List<Games>();
                foreach (var (name, p) in players)
                {
                    var g = new Games { Name = name };
                    foreach (var (level, seed) in levels)
                    {
                        Playtrace t = Agents.Play(game, level, seed, p);
                        g.Traces.Add(t);
                        g.Treasures.Add((int)Math.Round(Measures.Of(game, level, t, "taken:treasure")));
                        g.Extra.Add((int)Math.Round(Measures.Of(game, level, t, "extra_threats")));
                        g.Hp.Add((int)Math.Round(Measures.Of(game, level, t, "stat_left")));
                    }
                    all.Add(g);
                }
                int n = levels.Count;

                Console.WriteLine();
                Console.WriteLine("| player | treasures | extra fights | HP at the exit (won games) | deaths | potions | steps |");
                Console.WriteLine("|---|---|---|---|---|---|---|");
                foreach (Games g in all)
                {
                    var won = Enumerable.Range(0, n).Where(i => g.Traces[i].Result == PlayResult.Won).ToList();
                    Console.WriteLine("| " + g.Name + " | " + F(g.Treasures.Average()) + " | " + F(g.Extra.Average()) + " | " +
                                      F(won.Count > 0 ? won.Average(i => (double)g.Hp[i]) : 0) + " | " +
                                      g.Traces.Count(t => t.Result == PlayResult.Lost) + " | " +
                                      F(g.Traces.Average(t => (double)t.TakenOf(game, "potion"))) + " | " +
                                      F(g.Traces.Average(t => (double)t.Steps)) + " |");
                }

                Console.WriteLine();
                Console.WriteLine("Treasures taken: levels with 0 to 7 (of " + n + ")");
                Console.WriteLine("| player | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 |");
                Console.WriteLine("|---|---|---|---|---|---|---|---|---|");
                foreach (Games g in all)
                    Console.WriteLine("| " + g.Name + " | " +
                                      string.Join(" | ", Enumerable.Range(0, 8).Select(k => g.Treasures.Count(x => x == k))) + " |");

                Games tlc = all[3], tlk = all[4];
                int fewer = Enumerable.Range(0, n).Count(i => tlc.Treasures[i] < tlk.Treasures[i]);
                int more = Enumerable.Range(0, n).Count(i => tlc.Treasures[i] > tlk.Treasures[i]);
                Console.WriteLine();
                Console.WriteLine("The treasure-loving coward takes fewer treasures than the treasure-loving killer in " +
                                  fewer + " of " + n + " levels, and more in " + more + ".");
                var gaps = Enumerable.Range(0, n).Where(i => tlc.Treasures[i] < tlk.Treasures[i])
                                     .Select(i => tlk.Treasures[i] - tlc.Treasures[i]).ToList();
                if (gaps.Count > 0)
                    Console.WriteLine("Where it takes fewer, the gap is " + string.Join(", ",
                        Enumerable.Range(1, 7).Where(k => gaps.Contains(k)).Select(k => k + " in " + gaps.Count(x => x == k))) + ".");

                // The third rule: both corners reach the exit and take at least N treasures.
                Console.WriteLine();
                Console.WriteLine("Both corners reach the exit and take at least N treasures (levels of " + n + ")");
                Console.WriteLine("| N | both | treasure-loving coward alone | treasure-loving killer alone |");
                Console.WriteLine("|---|---|---|---|");
                for (int k = 1; k <= 7; ++k)
                {
                    bool C(Games g, int i) => g.Traces[i].Result == PlayResult.Won && g.Treasures[i] >= k;
                    Console.WriteLine("| " + k + " | " + Enumerable.Range(0, n).Count(i => C(tlc, i) && C(tlk, i)) + " | " +
                                      Enumerable.Range(0, n).Count(i => C(tlc, i)) + " | " +
                                      Enumerable.Range(0, n).Count(i => C(tlk, i)) + " |");
                }

                // A close call: a player reaches the exit with little HP left.
                Console.WriteLine();
                Console.WriteLine("HP at the exit: won levels in each band (of " + n + "); deaths count as 0 and are left out");
                Console.WriteLine("| player | 1-5 | 6-10 | 11-20 | 21-30 | 31-40 | 41+ | deaths |");
                Console.WriteLine("|---|---|---|---|---|---|---|---|");
                foreach (Games g in all)
                {
                    int Band(int lo, int hi) => Enumerable.Range(0, n).Count(i => g.Traces[i].Result == PlayResult.Won && g.Hp[i] >= lo && g.Hp[i] <= hi);
                    Console.WriteLine("| " + g.Name + " | " + Band(1, 5) + " | " + Band(6, 10) + " | " + Band(11, 20) + " | " +
                                      Band(21, 30) + " | " + Band(31, 40) + " | " + Band(41, 999) + " | " +
                                      g.Traces.Count(t => t.Result == PlayResult.Lost) + " |");
                }
            }
        }

        static string F(double x) => x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
