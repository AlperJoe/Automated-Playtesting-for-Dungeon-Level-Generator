// A dry run of the persona screen before it is built
// (Playtester.Tests --screen-sim [levels] [first number]).
//
// The planned screen asks the designer for goals per player: the Scout's
// rules on the map, one input under each of the five personas, the HP each
// one keeps at the exit, how many potions the coward drinks, and a third goal
// for two mixed players (a treasure lover who avoids fights and one who seeks
// them). This file plays every one of them on the development levels and
// prints what each input would see, which inputs repeat another, and how many
// levels pass when several are on at once.
//
// The two mixed players are made here only for this run: each scale moves a
// player away from the regular player, and a mixed player takes both moves
// (the regular player's weights, plus the fight reference's change, plus the
// treasure reference's change).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    static class ScreenSim
    {
        class Game1
        {
            public bool Won;
            public int Hp, Potions, Treasures, ExtraFights, ExtraSteps, Steps;
            public List<int> Path = new List<int>();
        }

        class LevelRow
        {
            public int Shortest, MustFight, ScoutHp, ScoutSteps;
            public bool WorstCaseAlive;
            public List<int> ScoutPath = new List<int>();
            public Dictionary<string, Game1> Games = new Dictionary<string, Game1>();
        }

        // The regular player's weights, plus each reference's change from it.
        public static Persona Mix(Persona regular, Persona fight, Persona treasure, string id, string name)
        {
            Persona p = regular.Clone();
            p.Id = id;
            p.Name = name;
            p.Nickname = "";
            p.Active = true;
            p.Step = regular.Step + (fight.Step - regular.Step) + (treasure.Step - regular.Step);
            p.HpLeft = regular.HpLeft + (fight.HpLeft - regular.HpLeft) + (treasure.HpLeft - regular.HpLeft);
            p.NearThreat = regular.NearThreat + (fight.NearThreat - regular.NearThreat) + (treasure.NearThreat - regular.NearThreat);
            p.Risk = regular.Risk + (fight.Risk - regular.Risk) + (treasure.Risk - regular.Risk);
            p.Death = regular.Death + (fight.Death - regular.Death) + (treasure.Death - regular.Death);
            p.Win = regular.Win + (fight.Win - regular.Win) + (treasure.Win - regular.Win);
            var objects = new HashSet<string>();
            foreach (var w in regular.Takes) objects.Add(w.Object);
            foreach (var w in fight.Takes) objects.Add(w.Object);
            foreach (var w in treasure.Takes) objects.Add(w.Object);
            p.Takes = new List<ObjectWeight>();
            foreach (string o in objects)
            {
                double r = regular.WeightOf(o);
                p.Takes.Add(new ObjectWeight(o, r + (fight.WeightOf(o) - r) + (treasure.WeightOf(o) - r)));
            }
            return p;
        }

        static Game1 PlayOne(GameDefinition game, Level level, ulong seed, Persona p, int hp)
        {
            Playtrace t = Agents.Play(game, level, seed, p);
            return new Game1
            {
                Won = t.Result == PlayResult.Won,
                Hp = t.Result == PlayResult.Won ? t.Stats[hp] : 0,
                Potions = t.TakenOf(game, "potion"),
                Treasures = t.TakenOf(game, "treasure"),
                ExtraFights = (int)Measures.Of(game, level, t, "extra_threats"),
                ExtraSteps = (int)Measures.Of(game, level, t, "extra_steps"),
                Steps = t.Steps,
                Path = new List<int>(t.Path),
            };
        }

        static string Spread(IEnumerable<int> values)
        {
            var v = values.OrderBy(x => x).ToList();
            if (v.Count == 0) return "-";
            int q(double f) => v[Math.Min(v.Count - 1, (int)(f * (v.Count - 1) + 0.5))];
            return "min " + v[0] + ", quarter " + q(0.25) + ", middle " + q(0.5) + ", three quarters " + q(0.75) +
                   ", max " + v[v.Count - 1];
        }

        static string Counts(IEnumerable<int> values, int top)
        {
            var v = values.ToList();
            var parts = new List<string>();
            for (int i = 0; i < top; ++i) parts.Add(i + ": " + v.Count(x => x == i));
            parts.Add(top + "+: " + v.Count(x => x >= top));
            return string.Join(", ", parts);
        }

        public static void Run(string scriptDir, int count, ulong first)
        {
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp");
            Persona coward = game.FindPersona("coward"), regular = game.FindPersona("regular"),
                    killer = game.FindPersona("killer"), runner = game.FindPersona("runner"),
                    hunter = game.FindPersona("hunter");
            Persona ch = Mix(regular, coward, hunter, "coward_hunter", "Treasure-loving coward");
            Persona kh = Mix(regular, killer, hunter, "killer_hunter", "Treasure-loving killer");
            var players = new List<Persona> { coward, regular, killer, runner, hunter, ch, kh };

            Console.WriteLine("Mixed players (step, HP left, keep-away, risk, monster, treasure):");
            foreach (Persona p in new[] { ch, kh })
                Console.WriteLine("  " + p.Name + ": " + p.Step + ", " + p.HpLeft + ", " + p.NearThreat + ", " +
                                  Math.Round(p.Risk, 3) + ", " + p.WeightOf("monster") + ", " + p.WeightOf("treasure"));

            Check distance = game.Goal.Checks.Find(c => c.Kind == CheckKind.Distance);
            Check threats = game.Goal.Checks.Find(c => c.Kind == CheckKind.ThreatsOnWay);

            var rows = new List<LevelRow>();
            using (var gen = new GeneratorSource())
            {
                if (!gen.Load(Path.Combine(scriptDir, game.Generator.Script)))
                {
                    Console.WriteLine("The script did not load: " + gen.Error);
                    return;
                }
                foreach (var (level, seed) in PersonaReport.Levels(game, gen, first, count))
                {
                    var row = new LevelRow
                    {
                        Shortest = Checks.Measure(game, level, distance, seed).Value,
                        MustFight = Checks.Measure(game, level, threats, seed).Value,
                    };
                    SolverResult scout = Solver.Solve(game, level, null, RandomMode.Seeded, seed);
                    row.ScoutHp = scout.Survivable ? scout.StatLeft : 0;
                    row.ScoutSteps = scout.Steps;
                    row.ScoutPath = new List<int>(scout.Path);
                    row.WorstCaseAlive = Solver.Solve(game, level, null, RandomMode.WorstCase, seed).Survivable;
                    foreach (Persona p in players) row.Games[p.Id] = PlayOne(game, level, seed, p, hp);
                    rows.Add(row);
                }
            }
            int n = rows.Count;
            Console.WriteLine();
            Console.WriteLine(n + " development levels, numbers " + first + " + i * 97, each played once with its own damage roll.");

            Console.WriteLine();
            Console.WriteLine("== Each player ==");
            foreach (Persona p in players)
            {
                var g = rows.Select(r => r.Games[p.Id]).ToList();
                Console.WriteLine(p.Name + ": won " + g.Count(x => x.Won) + ", died " + g.Count(x => !x.Won));
                Console.WriteLine("   HP at the exit (won games): " + Spread(g.Where(x => x.Won).Select(x => x.Hp)));
                Console.WriteLine("   treasures: " + Counts(g.Select(x => x.Treasures), 7) + "   average " +
                                  g.Average(x => x.Treasures).ToString("0.00"));
                Console.WriteLine("   potions drunk: " + Counts(g.Select(x => x.Potions), 3) + "   extra fights average " +
                                  g.Average(x => x.ExtraFights).ToString("0.00") + "   extra steps average " +
                                  g.Average(x => x.ExtraSteps).ToString("0.0"));
            }

            Console.WriteLine();
            Console.WriteLine("== The Scout ==");
            Console.WriteLine("shortest way: " + Spread(rows.Select(r => r.Shortest)));
            Console.WriteLine("monsters the hero must fight: " + Counts(rows.Select(r => r.MustFight), 5));
            Console.WriteLine("Scout HP at the exit: " + Spread(rows.Select(r => r.ScoutHp)));
            Console.WriteLine("alive when every monster hits 14: " + rows.Count(r => r.WorstCaseAlive) + " of " + n);

            Console.WriteLine();
            Console.WriteLine("== Does an input repeat another? ==");
            Console.WriteLine("runner's steps equal the shortest way: " + rows.Count(r => r.Games["runner"].Steps == r.Shortest) + " of " + n);
            Console.WriteLine("regular player walks the Scout's way: " + rows.Count(r => r.Games["regular"].Path.SequenceEqual(r.ScoutPath)) + " of " + n);
            Console.WriteLine("regular player ends with the Scout's HP: " + rows.Count(r => r.Games["regular"].Won && r.Games["regular"].Hp == r.ScoutHp) + " of " + n);
            int bothSafe = rows.Count(r => r.WorstCaseAlive == (r.Games["coward"].Won && r.Games["coward"].Hp >= 30));
            Console.WriteLine("'alive when every monster hits 14' agrees with 'coward keeps 30 HP': " + bothSafe + " of " + n);
            Console.WriteLine("'must fight at most 3' agrees with 'coward keeps 30 HP': " +
                              rows.Count(r => (r.MustFight <= 3) == (r.Games["coward"].Won && r.Games["coward"].Hp >= 30)) + " of " + n);
            Console.WriteLine("coward drinks no potion and keeps 30 HP: " +
                              rows.Count(r => r.Games["coward"].Potions == 0 && r.Games["coward"].Won && r.Games["coward"].Hp >= 30) +
                              "; drinks one or more and keeps 30 HP: " +
                              rows.Count(r => r.Games["coward"].Potions > 0 && r.Games["coward"].Won && r.Games["coward"].Hp >= 30));
            Console.WriteLine("treasure-loving coward takes fewer treasures than the hunter: " +
                              rows.Count(r => r.Games["coward_hunter"].Treasures < r.Games["hunter"].Treasures) + " of " + n +
                              "; more: " + rows.Count(r => r.Games["coward_hunter"].Treasures > r.Games["hunter"].Treasures));
            Console.WriteLine("treasure-loving coward fights fewer extra monsters than the hunter: " +
                              rows.Count(r => r.Games["coward_hunter"].ExtraFights < r.Games["hunter"].ExtraFights) + " of " + n);

            Console.WriteLine();
            Console.WriteLine("== Levels that pass (of " + n + ") ==");
            bool Fight(LevelRow r) => r.Games["killer"].Won && r.Games["killer"].ExtraFights >= 3 && r.Games["killer"].ExtraFights <= 5 &&
                                       r.Games["coward"].Won && r.Games["coward"].Hp >= 30;
            bool Treasure(LevelRow r) => r.Games["hunter"].Won && r.Games["hunter"].ExtraSteps >= 30 && r.Games["hunter"].ExtraSteps <= 60 &&
                                          r.Games["runner"].Won && r.Games["runner"].Treasures <= 1;
            Console.WriteLine("fight goal (3 to 5, coward 30): " + rows.Count(Fight));
            Console.WriteLine("treasure goal (30 to 60, runner 1): " + rows.Count(Treasure));
            Console.WriteLine("both: " + rows.Count(r => Fight(r) && Treasure(r)));
            for (int k = 3; k <= 7; ++k)
            {
                bool Third(LevelRow r) => r.Games["coward_hunter"].Won && r.Games["killer_hunter"].Won &&
                                          r.Games["coward_hunter"].Treasures >= k && r.Games["killer_hunter"].Treasures >= k;
                Console.WriteLine("third goal, both mixed players take at least " + k + ": " + rows.Count(Third) +
                                  "   with the fight goal: " + rows.Count(r => Third(r) && Fight(r)) +
                                  "   with both other goals: " + rows.Count(r => Third(r) && Fight(r) && Treasure(r)));
            }
            for (int k = 0; k <= 2; ++k)
                Console.WriteLine("coward drinks at most " + k + " potions: " + rows.Count(r => r.Games["coward"].Won && r.Games["coward"].Potions <= k) +
                                  "   with the fight goal: " + rows.Count(r => Fight(r) && r.Games["coward"].Potions <= k));
            Console.WriteLine("killer ends with 1 to 5 HP (a close call): " + rows.Count(r => r.Games["killer"].Won && r.Games["killer"].Hp >= 1 && r.Games["killer"].Hp <= 5));
        }
    }
}
