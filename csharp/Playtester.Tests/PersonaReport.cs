// Measures the personas on generated MiniDungeons levels
// (Playtester.Tests --personas [levels] [first number]).
//
// It makes the levels the way the tool does (the generation loop, from level
// numbers first, first + 97, first + 2 * 97, ...), lets every persona play
// each level once, with the damage rolled like the real game, and prints for
// each persona how often it won and died and what it took on average: as the
// personas are defined, with depth 1, with each damage the agents can assume,
// at the reckless end of the care axis, and for a mixed weight list. It also counts the
// levels where the runner and the coward walked the same path.
// The tests use Measure to check that each persona does most of what it
// values.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class PersonaReport
    {
        const ulong Step = 97;

        public class Row
        {
            public string Name = "";
            public int Games, Won, Died, Stuck, Cornered;   // Cornered: games with a cornered choice
            public double Treasures, Kills, Potions, Steps;   // averages over all games
            public double HpLeft;                            // average over the won games
            public double Ms;                                // time per game
        }

        public static List<(Level Level, ulong Seed)> Levels(GameDefinition game, ILevelSource source, ulong first, int count)
        {
            var levels = new List<(Level, ulong)>();
            for (int i = 0; i < count; ++i)
            {
                GenerationReport r = GenerationLoop.GenerateUntilPass(game, source, first + (ulong)i * Step);
                if (r.Passed) levels.Add((r.Level, r.Seed));
            }
            return levels;
        }

        public static Row Play(GameDefinition game, List<(Level Level, ulong Seed)> levels, Persona p)
        {
            var row = new Row { Name = p.Name };
            int hp = game.StatIndex("hp");
            var clock = Stopwatch.StartNew();
            foreach (var (level, seed) in levels)
            {
                Playtrace t = Agents.Play(game, level, seed, p);
                ++row.Games;
                if (t.Result == PlayResult.Won)
                {
                    ++row.Won;
                    row.HpLeft += t.Stats[hp];
                }
                else if (t.Result == PlayResult.Lost) ++row.Died;
                if (t.Stuck) ++row.Stuck;
                if (t.Cornered > 0) ++row.Cornered;
                row.Treasures += t.TakenOf(game, "treasure");
                row.Kills += t.TakenOf(game, "monster");
                row.Potions += t.TakenOf(game, "potion");
                row.Steps += t.Steps;
            }
            row.Ms = row.Games > 0 ? clock.Elapsed.TotalMilliseconds / row.Games : 0;
            if (row.Games > 0)
            {
                row.Treasures /= row.Games;
                row.Kills /= row.Games;
                row.Potions /= row.Games;
                row.Steps /= row.Games;
            }
            if (row.Won > 0) row.HpLeft /= row.Won;
            return row;
        }

        // Every persona of the game on `count` levels, with the given depth
        // (0 keeps each persona's own).
        public static Dictionary<string, Row> Measure(GameDefinition game, ILevelSource source, ulong first, int count,
                                                      int depth)
        {
            var levels = Levels(game, source, first, count);
            var rows = new Dictionary<string, Row>();
            foreach (Persona p0 in game.Personas)
            {
                Persona p = p0.Clone();
                if (depth > 0) p.Depth = depth;
                rows[p.Id] = Play(game, levels, p);
            }
            return rows;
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
                var levels = Levels(game, gen, first, count);
                Console.WriteLine(levels.Count + " generated levels, numbers " + first + " + i * " + Step +
                                  ". Each persona plays each level once, with the damage rolled like the game.");

                Console.WriteLine();
                Console.WriteLine("The personas as defined (depth 2, the worst damage assumed, dying costs 10, 0.003 a HP left):");
                Header("persona");
                foreach (Persona p in game.Personas) Print(p.Name, Play(game, levels, p));

                Console.WriteLine();
                Console.WriteLine("Depth 1 instead of 2:");
                Header("persona");
                foreach (Persona p0 in game.Personas)
                {
                    Persona p = p0.Clone();
                    p.Depth = 1;
                    Print(p.Name, Play(game, levels, p));
                }

                Console.WriteLine();
                Console.WriteLine("Each damage the agent can assume:");
                Header("persona / damage");
                foreach (Persona p0 in game.Personas)
                    foreach (double risk in new[] { 0.0, 0.5 })
                    {
                        Persona p = p0.Clone();
                        p.Risk = risk;
                        Print(p.Name + " / " + RiskName(risk), Play(game, levels, p));
                    }

                Console.WriteLine();
                Console.WriteLine("The reckless end of the care axis (dying and HP left are worth nothing):");
                Header("persona");
                foreach (Persona p0 in game.Personas)
                {
                    Persona p = p0.Clone();
                    p.Death = 0;
                    p.HpLeft = 0;
                    Print(p.Name + ", reckless", Play(game, levels, p));
                }

                Console.WriteLine();
                Console.WriteLine("A mixed weight list:");
                Header("weights");
                Persona both = game.FindPersona("killer").Clone();
                both.Takes = new List<ObjectWeight> { new ObjectWeight("monster", 0.5), new ObjectWeight("treasure", 0.5) };
                Print("monster 0.5, treasure 0.5", Play(game, levels, both));

                Console.WriteLine();
                Persona runner = game.FindPersona("runner"), coward = game.FindPersona("coward");
                int same = levels.Count(l => Agents.Play(game, l.Level, l.Seed, runner).Path
                                             .SequenceEqual(Agents.Play(game, l.Level, l.Seed, coward).Path));
                Console.WriteLine("The runner and the coward walk the same path in " + same + " of " + levels.Count + " levels.");
            }
        }

        static string RiskName(double risk) => risk <= 0 ? "Fortune" : risk >= 1 ? "Doom" : "Fair fight";

        static void Header(string first)
        {
            Console.WriteLine(first.PadRight(28) + "  won  died  treasures  kills  potions  steps  HP left  cornered  ms/game");
        }

        static void Print(string name, Row r)
        {
            Console.WriteLine(name.PadRight(28) + r.Won.ToString().PadLeft(5) + r.Died.ToString().PadLeft(6) +
                              r.Treasures.ToString("F2").PadLeft(11) + r.Kills.ToString("F2").PadLeft(7) +
                              r.Potions.ToString("F2").PadLeft(9) + r.Steps.ToString("F1").PadLeft(7) +
                              r.HpLeft.ToString("F1").PadLeft(9) + r.Cornered.ToString().PadLeft(10) +
                              r.Ms.ToString("F2").PadLeft(9));
        }
    }
}
