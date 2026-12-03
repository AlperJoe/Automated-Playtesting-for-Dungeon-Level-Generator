// Tests for the agents (Agents/Agent.cs) and the personas in the definitions.
//
// The small maps use a fixed damage, so the agent's guess and the real game
// agree and each test has one right answer. The map rows are read by
// LevelFile with the MiniDungeons symbols: E entrance, X exit, m monster,
// r treasure, p potion, # wall, . floor.

using System;
using System.Collections.Generic;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        // MiniDungeons with every monster dealing `damage`, and the hero
        // starting with `hp` (Max HP stays 40).
        static GameDefinition FixedDamage(int damage, int hp = 40)
        {
            GameDefinition game = MiniDungeons.Create();
            Param d = game.FindParam("monster", "damage");
            d.Random = false;
            d.Value = damage;
            game.FindParam("hero", "hp").Value = hp;
            return game;
        }

        static Playtrace PlayAs(GameDefinition game, Level level, string persona, int depth = 1,
                                RandomMode risk = RandomMode.Fixed, ulong seed = 1)
        {
            Persona p = game.FindPersona(persona).Clone();
            p.Depth = depth;
            p.Risk = risk;
            return Agents.Play(game, level, seed, p);
        }

        static void TestPersonas()
        {
            Console.WriteLine("the personas are weight lists that the validator checks");
            GameDefinition game = MiniDungeons.Create();
            CheckList(game.Personas.Select(p => p.Id).ToList(), new[] { "runner", "coward", "killer", "hunter" },
                      "the four personas");
            foreach (Persona p in game.Personas)
            {
                Check(p.Step < 0, p.Id + " loses points for each step");
                CheckEq(p.Win, 0.5, p.Id + " gets 0.5 for the exit");
                CheckEq(p.Risk, RandomMode.Fixed, p.Id + " assumes the middle damage");
                CheckEq(p.Depth, 1, p.Id + " plans one target ahead");
            }
            CheckEq(game.FindPersona("runner").Step, -0.02, "the runner loses twice as much for a step");
            CheckEq(game.FindPersona("coward").Death, -1.0, "the coward loses 1 for dying");
            CheckEq(game.FindPersona("killer").WeightOf("monster"), 1.0, "the killer gets 1 a monster");
            CheckEq(game.FindPersona("hunter").WeightOf("treasure"), 1.0, "the hunter gets 1 a treasure");
            CheckEq(game.FindPersona("hunter").WeightOf("potion"), 0.0, "potions have no weight");

            // A copy of the definition copies the personas.
            GameDefinition copy = game.Clone();
            copy.FindPersona("hunter").Takes[0].Weight = 5;
            CheckEq(game.FindPersona("hunter").WeightOf("treasure"), 1.0, "copies are independent");

            // The validator finds broken personas.
            GameDefinition broken = MiniDungeons.Create();
            broken.Personas.Add(broken.FindPersona("runner").Clone());      // the same id twice
            broken.FindPersona("runner").Step = 0;                         // would never end the game
            broken.FindPersona("coward").Risk = RandomMode.Seeded;         // would read the rolled damage
            broken.FindPersona("killer").Takes[0].Object = "dragon";       // no such object
            broken.FindPersona("hunter").Depth = 0;
            CheckEq(Def.Validate(broken).Count, 5, "problems in the broken personas");
        }

        static void TestAgentChoices()
        {
            Console.WriteLine("each persona chooses what its weights say");

            // A treasure two steps off the way: only the treasure hunter takes it.
            GameDefinition game = FixedDamage(9);
            Level side = LevelFile.Parse(game, "#r###\nE...X\n").Level;
            foreach (string id in new[] { "runner", "coward", "killer", "hunter" })
            {
                Playtrace t = PlayAs(game, side, id);
                CheckEq(t.Result, PlayResult.Won, id + " reaches the exit");
                bool hunter = id == "hunter";
                CheckEq(t.TakenOf(game, "treasure"), hunter ? 1 : 0, id + ": the treasure");
                CheckEq(t.Steps, hunter ? 6 : 4, id + ": steps");
            }

            // A monster two steps off the way: only the monster killer fights it.
            Level beast = LevelFile.Parse(game, "#m###\nE...X\n").Level;
            foreach (string id in new[] { "runner", "coward", "killer", "hunter" })
            {
                Playtrace t = PlayAs(game, beast, id);
                bool fights = id == "killer";
                CheckEq(t.TakenOf(game, "monster"), fights ? 1 : 0, id + ": the monster");
                CheckEq(t.Stats[game.StatIndex("hp")], fights ? 31 : 40, id + ": hp at the end");
            }

            // Three monsters of 14 kill the hero on the short way; the safe way
            // is 30 steps. The coward walks the 30 steps. For the runner, 30
            // steps cost 0.6 and the exit gives only 0.5, so its weights prefer
            // the short way, and it dies there; the killer dies there too, with
            // three monsters killed.
            GameDefinition deadly = FixedDamage(14);
            Level detour = LevelFile.Parse(deadly,
                "EmmmX#######\n" +
                ".###........\n" +
                ".##########.\n" +
                ".##########.\n" +
                ".##########.\n" +
                ".##########.\n" +
                "............\n").Level;
            Playtrace coward = PlayAs(deadly, detour, "coward");
            CheckEq(coward.Result, PlayResult.Won, "the coward survives");
            CheckEq(coward.Steps, 30, "the coward takes the long way");
            CheckEq(coward.TakenOf(deadly, "monster"), 0, "the coward fights nothing");
            Playtrace runner = PlayAs(deadly, detour, "runner");
            CheckEq(runner.Result, PlayResult.Lost, "the runner takes the short way and dies");
            CheckEq(runner.Steps, 3, "the runner dies on the third monster");
            Playtrace killer = PlayAs(deadly, detour, "killer");
            CheckEq(killer.TakenOf(deadly, "monster"), 3, "the killer kills all three");
            CheckEq(PlayAs(deadly, detour, "hunter").Result, PlayResult.Won, "the hunter takes the long way too");

            // Depth: 8 HP, a monster of 9 in front of a treasure, a potion one
            // step away and the exit one step away. With depth 1 the hunter sees
            // only "one target, then the exit": the monster kills it, the potion
            // alone brings nothing, so it leaves. With depth 2 it sees "potion,
            // then treasure, then exit".
            GameDefinition weak = FixedDamage(9, 8);
            Level potionFirst = LevelFile.Parse(weak, "XEp\n#m#\n#r#\n").Level;
            Playtrace shallow = PlayAs(weak, potionFirst, "hunter", 1);
            CheckEq(shallow.Result, PlayResult.Won, "depth 1: alive");
            CheckEq(shallow.TakenOf(weak, "treasure"), 0, "depth 1: leaves the treasure");
            CheckEq(shallow.Steps, 1, "depth 1: straight to the exit");
            Playtrace deep = PlayAs(weak, potionFirst, "hunter", 2);
            CheckEq(deep.Result, PlayResult.Won, "depth 2: alive");
            CheckEq(deep.TakenOf(weak, "treasure"), 1, "depth 2: takes the treasure");
            CheckEq(deep.TakenOf(weak, "potion"), 1, "depth 2: drinks the potion first");
            CheckList(deep.Moves, new[] { Dir.Right, Dir.Left, Dir.Down, Dir.Down, Dir.Up, Dir.Up, Dir.Left },
                      "depth 2: potion, treasure, exit");

            // Cornered: every way passes four monsters. Counted with the worst
            // case (14) every way kills, so the coward hopes and walks on.
            GameDefinition random = MiniDungeons.Create();
            Level gauntlet = LevelFile.Parse(random, "EmmmmX\n").Level;
            Playtrace hope = PlayAs(random, gauntlet, "coward", 1, RandomMode.WorstCase, 3);
            Check(!hope.Stuck, "a cornered agent still moves");
            Check(hope.Moves.All(d => d == Dir.Right), "it walks toward the exit");
            Check(hope.Result != PlayResult.Playing, "the game ends");

            // The score is the weights times what happened.
            Playtrace scored = PlayAs(game, side, "hunter");
            Check(Math.Abs(scored.Score - (1 + 0.5 - 0.01 * 6)) < 1e-9, "the hunter's score for the game");
            Check(scored.Decisions >= 2, "it chose again after the treasure");
        }

        // The agent never sees the damage rolled for the level: on the same
        // level, two seeds (two sets of rolls) give the same moves up to the
        // first fight. After the fight the HP differs, so the moves may too.
        static void TestAgentsDoNotSeeDamage()
        {
            Console.WriteLine("agents do not see the damage before a fight");
            GameDefinition game = MiniDungeons.Create();
            int monster = game.ObjectIndex("monster");
            int compared = 0;
            for (int i = 0; i <= 10; ++i)
            {
                LevelLoad load = LevelFile.Load(game, PaperLevel(i));
                if (!load.Ok) continue;
                Level level = load.Level;
                foreach (Persona p in game.Personas)
                {
                    Playtrace a = Agents.Play(game, level, 11, p);
                    Playtrace b = Agents.Play(game, level, 977, p);
                    int fightA = FirstFight(a, level, monster), fightB = FirstFight(b, level, monster);
                    CheckEq(fightA, fightB, "map" + i + " " + p.Id + ": the first fight comes at the same step");
                    int upTo = Math.Min(fightA < 0 ? a.Steps : fightA + 1, b.Steps);
                    Check(a.Moves.Take(upTo).SequenceEqual(b.Moves.Take(upTo)),
                          "map" + i + " " + p.Id + ": the same moves up to the first fight");
                    ++compared;
                }
            }
            CheckEq(compared, 44, "11 maps, 4 personas");
        }

        // The index of the move that first steps on a monster, or -1.
        static int FirstFight(Playtrace t, Level level, int monster)
        {
            for (int i = 1; i < t.Path.Count; ++i)
                if (level.Thing[t.Path[i]] == monster) return i - 1;
            return -1;
        }

        static void TestAgentsOnPaperLevels()
        {
            Console.WriteLine("agents finish every paper level, the same way for the same seed");
            GameDefinition game = MiniDungeons.Create();
            for (int i = 0; i <= 10; ++i)
            {
                LevelLoad load = LevelFile.Load(game, PaperLevel(i));
                if (!load.Ok) continue;
                foreach (Persona p in game.Personas)
                {
                    Playtrace a = Agents.Play(game, load.Level, (ulong)i, p);
                    Playtrace b = Agents.Play(game, load.Level, (ulong)i, p);
                    Check(!a.Stuck && a.Result != PlayResult.Playing, "map" + i + " " + p.Id + " ends");
                    Check(a.Steps < 1000, "map" + i + " " + p.Id + " ends before the turn limit");
                    Check(a.Path.SequenceEqual(b.Path) && a.Score == b.Score, "map" + i + " " + p.Id + " is repeatable");
                }
            }

            // The agent can drive a play-through (the window's game uses this).
            var level = LevelFile.Load(game, PaperLevel(0)).Level;
            var run = new PlayRun(game, new[] { level }, new ulong[] { 0 }, false);
            var agent = new Agent(game, game.FindPersona("hunter"));
            Playtrace alone = Agents.Play(game, level, 0, game.FindPersona("hunter"));
            int moves = 0;
            while (!run.Over && moves < 1000)
            {
                Dir? d = agent.NextMove(run.Level, run.State);
                if (d == null) break;
                run.Move(d.Value);
                ++moves;
            }
            CheckEq(moves, alone.Steps, "the same game through PlayRun");
            CheckEq(run.State.Result, alone.Result, "the same end through PlayRun");
        }

        // On generated levels each persona does most of what it values.
        static void TestPersonasPlayAsIntended()
        {
            Console.WriteLine("on generated levels each persona does most of what it values");
            if (!BridgeOrSkip()) return;
            GameDefinition game = MiniDungeons.Create();
            using (var gen = new GeneratorSource())
            {
                Check(gen.Load(System.IO.Path.Combine(ScriptDir, game.Generator.Script)), "script loads");
                var sums = PersonaReport.Measure(game, gen, 1000, 60, 1);
                PersonaReport.Row runner = sums["runner"], coward = sums["coward"];
                PersonaReport.Row killer = sums["killer"], hunter = sums["hunter"];
                foreach (PersonaReport.Row other in new[] { runner, coward, killer })
                    Check(hunter.Treasures > other.Treasures + 3, "the hunter takes the most treasure");
                foreach (PersonaReport.Row other in new[] { runner, coward, hunter })
                    Check(killer.Kills > other.Kills + 1.5, "the killer kills the most monsters");
                foreach (PersonaReport.Row other in new[] { killer, hunter })
                    Check(runner.Steps < other.Steps - 10, "the runner walks the fewest steps");
                Check(coward.Won >= killer.Won && coward.Won >= hunter.Won, "the coward survives at least as often");
            }
        }
    }
}
