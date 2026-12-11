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

        // One game as the persona; `depth` 0 keeps the persona's own depth.
        // `reckless` moves it to the reckless end of the care axis: dying and
        // HP left are worth nothing.
        static Playtrace PlayAs(GameDefinition game, Level level, string persona, int depth = 0,
                                double risk = 0.5, ulong seed = 1, bool reckless = false)
        {
            Persona p = game.FindPersona(persona).Clone();
            if (depth > 0) p.Depth = depth;
            if (reckless)
            {
                p.Death = 0;
                p.HpLeft = 0;
            }
            p.Risk = risk;
            return Agents.Play(game, level, seed, p);
        }

        // The fight spectrum: references at 0, 50 and 100, and blends between.
        static void TestSpectrum()
        {
            Console.WriteLine("a spectrum blends its reference personas, and the validator checks it");
            GameDefinition game = MiniDungeons.Create();
            Spectrum fight = game.FindSpectrum("fight");
            Check(fight != null, "MiniDungeons has a fight spectrum");
            CheckList(fight.Points.Select(p => p.Persona).ToList(), new[] { "coward", "regular", "killer" },
                      "its references are the coward, the regular player and the killer");
            Persona coward = game.FindPersona("coward"), regular = game.FindPersona("regular"), killer = game.FindPersona("killer");
            foreach (var (at, r) in new[] { (0.0, coward), (50.0, regular), (100.0, killer) })
            {
                Persona p = fight.At(game, at);
                CheckEq(p.WeightOf("monster"), r.WeightOf("monster"), "at " + at + ": the reference's fight weight");
                CheckEq(p.HpLeft, r.HpLeft, "at " + at + ": the reference's HP left weight");
                CheckEq(p.NearThreat, r.NearThreat, "at " + at + ": the reference's keep-away weight");
                CheckEq(p.Risk, r.Risk, "at " + at + ": the reference's risk");
            }
            Persona quarter = fight.At(game, 25);
            CheckEq(quarter.WeightOf("monster"), -0.05, "at 25: halfway between the coward and the regular player");
            CheckEq(quarter.HpLeft, (0.05 + 0.003) / 2, "at 25: HP left halfway");
            CheckEq(quarter.NearThreat, -0.15, "at 25: keep-away halfway");
            Persona threeQuarters = fight.At(game, 75);
            CheckEq(threeQuarters.WeightOf("monster"), 0.375, "at 75: halfway between the regular player and the killer");
            CheckEq(threeQuarters.Risk, (1 + 8.0 / 9) / 2, "at 75: risk halfway");
            CheckEq(fight.At(game, -20).WeightOf("monster"), -0.1, "a point below 0 is the coward");
            CheckEq(fight.At(game, 140).WeightOf("monster"), 0.75, "a point above 100 is the killer");
            Check(game.Clone().FindSpectrum("fight").Points.Count == 3, "a copy keeps the spectrum");

            // The treasure spectrum: the runner, the regular player and the hunter.
            Spectrum treasure = game.FindSpectrum("treasure");
            Check(treasure != null, "MiniDungeons has a treasure spectrum");
            CheckList(treasure.Points.Select(p => p.Persona).ToList(), new[] { "runner", "regular", "hunter" },
                      "its references are the runner, the regular player and the hunter");
            CheckEq(treasure.At(game, 0).Step, -0.03, "at 0: the runner's hurry");
            CheckEq(treasure.At(game, 25).Step, -0.02, "at 25: hurry halfway");
            CheckEq(treasure.At(game, 25).Risk, (6.0 / 9 + 1) / 2, "at 25: risk halfway");
            CheckEq(treasure.At(game, 75).WeightOf("treasure"), 0.375, "at 75: half the hunter's treasure weight");
            CheckEq(treasure.At(game, 100).WeightOf("treasure"), 0.75, "at 100: the hunter");
            foreach (Spectrum s in game.Spectra)
                Check(s.LowColor != 0 && s.HighColor != 0 && s.LowColor != s.HighColor, s.Id + ": its two ends have their own colours");
            Check(game.Clone().FindSpectrum("treasure").HighColor == treasure.HighColor, "a copy keeps the colours");
            Check(treasure.LowColor == game.FindSpectrum("fight").LowColor, "the runner's end has the coward's colour");
            CheckEq(game.FindSpectrum("fight").Points[1].Nickname, "Brad", "the regular player is Brad on the fight scale");
            CheckEq(treasure.Points[1].Nickname, "Chad", "and Chad on the treasure scale");
            CheckEq(game.Clone().FindSpectrum("treasure").Points[1].Nickname, "Chad", "a copy keeps the names");
            CheckEq(game.FindSpectrum("fight").Points[0].Nickname, "", "the coward keeps its own nickname");

            // The bend: the handle's references stay where they are, the bend
            // never goes down, and a straight scale is its own handle.
            foreach (Spectrum s in game.Spectra)
            {
                CheckEq(s.Bend.Count, 21, s.Id + ": a point for each step of 5 of the handle");
                foreach (SpectrumPoint r in s.Points)
                    CheckEq(s.PointAt(r.At), r.At, s.Id + ": the reference at " + r.At + " stays");
                for (int i = 1; i < s.Bend.Count; ++i)
                    Check(s.Bend[i] >= s.Bend[i - 1], s.Id + ": the bend never goes down at " + (i * 5));
                Check(s.PointAt(75) < 75, s.Id + ": the change comes early above 50, so 75 on the handle is a lower point");
                Persona top = s.AtHandle(game, 100);
                CheckEq(top.Name, s.Name + " 100", s.Id + ": the player is named by the handle");
            }
            Spectrum straight = fight.Clone();
            straight.Bend.Clear();
            CheckEq(straight.PointAt(37.5), 37.5, "a straight scale: the handle is the point");
            CheckEq(fight.AtHandle(game, 100).WeightOf("monster"), 0.75, "the handle at 100 is the killer");
            CheckEq(fight.AtHandle(game, 0).WeightOf("monster"), -0.1, "the handle at 0 is the coward");
            Check(Math.Abs(fight.PointAt(52.5) - (fight.Bend[10] + fight.Bend[11]) / 2) < 1e-9, "between two steps the bend is a straight line");
            CheckEq(Def.Validate(game).Count, 0, "the definition is valid");

            GameDefinition broken = MiniDungeons.Create();
            broken.Spectra[0].Points[1].Persona = "ghost";                   // no such persona
            broken.Spectra[0].Points[2].At = 40;                             // out of order, and no 100
            // The reference moved to 40 is also no longer where the bend keeps it.
            CheckEq(Def.Validate(broken).Count, 4, "the validator finds the four spectrum problems");
        }

        static void TestPersonas()
        {
            Console.WriteLine("the personas are ends of axes on one careful base, and the validator checks them");
            GameDefinition game = MiniDungeons.Create();
            CheckList(game.Personas.Select(p => p.Id).ToList(), new[] { "runner", "coward", "regular", "killer", "hunter" },
                      "the five personas");
            foreach (Persona p in game.Personas)
            {
                Check(p.Step < 0, p.Id + " loses points for each step");
                CheckEq(p.Win, 0.5, p.Id + " gets 0.5 for the exit");
                CheckEq(p.Death, -10.0, p.Id + " loses more for dying than a level can give");
                CheckEq(p.Depth, 2, p.Id + " plans two targets ahead");
                if (p.Id != "killer" && p.Id != "runner") CheckEq(p.Risk, 1.0, p.Id + " assumes the worst damage");
                if (p.Id != "coward") CheckEq(p.HpLeft, 0.003, p.Id + " gets 0.003 for each HP left at the exit");
                if (p.Id != "coward") CheckEq(p.NearThreat, 0.0, p.Id + " does not mind walking beside monsters");
            }
            CheckEq(game.FindPersona("runner").Step, -0.03, "the runner loses three times as much for a step");
            CheckEq(Rules.AtShare(game.FindParam("monster", "damage"), -1, game.FindPersona("runner").Risk), 11,
                    "the runner assumes 11 damage");
            CheckEq(game.FindPersona("coward").WeightOf("monster"), -0.1, "the coward pays 0.1 a fight");
            CheckEq(game.FindPersona("coward").HpLeft, 0.05, "the coward gets 0.05 for each HP left: it heals when hurt");
            CheckEq(game.FindPersona("coward").NearThreat, -0.3, "the coward keeps away from monsters");
            CheckEq(game.FindPersona("regular").Takes.Count, 0, "the regular player has no wish about monsters");
            CheckEq(game.FindPersona("killer").WeightOf("monster"), 0.75, "the killer gets 0.75 a monster");
            CheckEq(Rules.AtShare(game.FindParam("monster", "damage"), -1, game.FindPersona("killer").Risk), 13,
                    "the killer assumes 13 damage");
            CheckEq(game.FindPersona("hunter").WeightOf("treasure"), 0.75, "the hunter gets 0.75 a treasure");
            CheckEq(game.FindPersona("hunter").WeightOf("potion"), 0.0, "potions have no weight");
            CheckList(game.ActivePersonas().Select(p => p.Id).ToList(), new[] { "killer", "hunter" },
                      "only the top of each spectrum is on; the coward, the regular player and the runner are reached by the scales");
            Check(!game.FindPersona("runner").Active, "the runner is off: the treasure scale reaches it at 0");
            Check(!game.Clone().FindPersona("coward").Active, "a copy keeps the switch");

            // A copy of the definition copies the personas.
            GameDefinition copy = game.Clone();
            copy.FindPersona("hunter").Takes[0].Weight = 5;
            CheckEq(game.FindPersona("hunter").WeightOf("treasure"), 0.75, "copies are independent");

            // The validator finds broken personas.
            GameDefinition broken = MiniDungeons.Create();
            broken.Personas.Add(broken.FindPersona("runner").Clone());      // the same id twice
            broken.FindPersona("runner").Step = 0;                         // would never end the game
            broken.FindPersona("coward").Risk = -1;                       // better than the best case
            broken.FindPersona("killer").Takes[0].Object = "dragon";       // no such object
            broken.FindPersona("hunter").Depth = 0;
            // The hunter that plans 0 ahead also breaks the treasure spectrum,
            // whose references must plan equally far.
            CheckEq(Def.Validate(broken).Count, 6, "problems in the broken personas");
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
            // (The others pass it by; the coward would even walk around it.)
            Level beast = LevelFile.Parse(game, "#m###\nE...X\n").Level;
            foreach (string id in new[] { "runner", "coward", "killer", "hunter" })
            {
                Playtrace t = PlayAs(game, beast, id);
                bool fights = id == "killer";
                CheckEq(t.TakenOf(game, "monster"), fights ? 1 : 0, id + ": the monster");
                CheckEq(t.Stats[game.StatIndex("hp")], fights ? 31 : 40, id + ": hp at the end");
            }

            // Three monsters of 14 kill the hero on the short way; the safe way
            // is 30 steps. Dying costs every persona more than anything else,
            // so the runner, the coward and the hunter walk the 30 steps. The
            // killer kills the two monsters it survives, goes back and takes
            // the safe way. At the reckless end of the care axis (dying and HP
            // left are worth nothing) the runner takes the short way and dies,
            // because 30 steps cost it 0.6 and the exit gives only 0.5; the
            // reckless killer dies with all three monsters killed.
            GameDefinition deadly = FixedDamage(14);
            Level detour = LevelFile.Parse(deadly,
                "EmmmX#######\n" +
                ".###........\n" +
                ".##########.\n" +
                ".##########.\n" +
                ".##########.\n" +
                ".##########.\n" +
                "............\n").Level;
            foreach (string id in new[] { "runner", "coward", "hunter" })
            {
                Playtrace safe = PlayAs(deadly, detour, id);
                CheckEq(safe.Result, PlayResult.Won, id + " survives");
                CheckEq(safe.Steps, 30, id + " takes the long way");
                CheckEq(safe.TakenOf(deadly, "monster"), 0, id + " fights nothing");
            }
            Playtrace killer = PlayAs(deadly, detour, "killer");
            CheckEq(killer.Result, PlayResult.Won, "the killer survives");
            CheckEq(killer.TakenOf(deadly, "monster"), 2, "the killer kills the two it survives");
            CheckEq(killer.Steps, 34, "two monsters, back, and the long way");
            Playtrace reckless = PlayAs(deadly, detour, "runner", reckless: true);
            CheckEq(reckless.Result, PlayResult.Lost, "a reckless runner takes the short way and dies");
            CheckEq(reckless.Steps, 3, "it dies on the third monster");
            CheckEq(PlayAs(deadly, detour, "killer", reckless: true).TakenOf(deadly, "monster"), 3,
                    "a reckless killer kills all three and dies");

            // The coward walks around a monster when the way around is short.
            Level around = LevelFile.Parse(game, "E.m.X\n.###.\n.....\n").Level;
            Playtrace aside = PlayAs(game, around, "coward");
            CheckEq(aside.TakenOf(game, "monster"), 0, "the coward walks around the monster");
            CheckEq(aside.Steps, 8, "the way around is 8 steps");
            CheckEq(PlayAs(game, around, "runner").TakenOf(game, "monster"), 1, "the runner walks through it");

            // Two ways of the same length, one past a monster. Every persona's
            // goal scores them the same, so it takes the one that costs no HP.
            Level twin = LevelFile.Parse(game, "..m..\nE#.#X\n.....\n").Level;
            foreach (string id in new[] { "runner", "coward", "hunter" })
            {
                Playtrace t = PlayAs(game, twin, id);
                CheckEq(t.TakenOf(game, "monster"), 0, id + " takes the way without the monster");
                CheckEq(t.Steps, 6, id + ": the same length");
            }
            CheckEq(PlayAs(game, twin, "killer").TakenOf(game, "monster"), 1, "the killer takes the way with the monster");

            // The runner assumes 11 damage, worth 0.033 in HP left: less than
            // 2 of its steps (0.06). So it cuts through a monster when the way
            // around is 2 steps longer. The regular player assumes 14, worth
            // 0.042, more than its 2 steps (0.02), so it walks around.
            GameDefinition hard = FixedDamage(14);
            Level shortcut = LevelFile.Parse(hard, "EmX\n...\n").Level;
            Playtrace near = Agents.Play(hard, shortcut, 1, hard.FindPersona("runner"));
            CheckEq(near.TakenOf(hard, "monster"), 1, "the runner cuts through when the way around costs 2 steps");
            CheckEq(near.Steps, 2, "through the monster is 2 steps");
            Playtrace round = Agents.Play(hard, shortcut, 1, hard.FindPersona("regular"));
            CheckEq(round.TakenOf(hard, "monster"), 0, "the regular player walks around");
            CheckEq(round.Steps, 4, "the way around is 4 steps");
            Playtrace far = PlayAs(hard, LevelFile.Parse(hard, "EmX\n.#.\n...\n").Level, "runner");
            CheckEq(far.TakenOf(hard, "monster"), 1, "the runner fights when the way around costs 4 steps");
            CheckEq(far.Steps, 2, "through the monster is 2 steps");

            // A potion one tile off the way, with the hero at 25 HP. Its 10 HP
            // are worth 0.03, more than the 2 extra steps cost the base (0.02)
            // and less than they cost the runner (0.04). At full HP the potion
            // heals nothing, so nobody goes there.
            GameDefinition hurt = FixedDamage(9, 25);
            Level offWay = LevelFile.Parse(hurt, "#p###\nE...X\n").Level;
            foreach (string id in new[] { "runner", "coward", "killer", "hunter" })
            {
                Playtrace t = PlayAs(hurt, offWay, id);
                bool drinks = id != "runner";
                CheckEq(t.TakenOf(hurt, "potion"), drinks ? 1 : 0, id + ", hurt: the potion next to the way");
                CheckEq(t.Steps, drinks ? 6 : 4, id + ", hurt: steps");
                CheckEq(PlayAs(game, offWay, id).TakenOf(game, "potion"), 0, id + ", at full HP: no potion");
            }

            // The same, with a potion behind the monster: after the fight the
            // potion heals the hero back to 40, so both ways end with 40 HP.
            // The fight still cost HP, so the agent takes the way without it.
            Level healed = LevelFile.Parse(game, "..mp.\nE#.#X\n.....\n").Level;
            foreach (string id in new[] { "runner", "coward", "hunter" })
                CheckEq(PlayAs(game, healed, id).TakenOf(game, "monster"), 0,
                        id + " does not fight when a potion would heal the damage");

            // Depth: 8 HP, a monster of 9 in front of a treasure, a potion two
            // steps away and the exit one step away. With depth 1 the hunter
            // sees only "one target, then the exit": the monster kills it, and
            // the potion alone is worth less than the 4 steps to it and back,
            // so it leaves. With depth 2 it sees "potion, then treasure, then
            // exit".
            GameDefinition weak = FixedDamage(9, 8);
            Level potionFirst = LevelFile.Parse(weak, "XE.p\n#m##\n#r##\n").Level;
            Playtrace shallow = PlayAs(weak, potionFirst, "hunter", 1);
            CheckEq(shallow.Result, PlayResult.Won, "depth 1: alive");
            CheckEq(shallow.TakenOf(weak, "treasure"), 0, "depth 1: leaves the treasure");
            CheckEq(shallow.Steps, 1, "depth 1: straight to the exit");
            Playtrace deep = PlayAs(weak, potionFirst, "hunter", 2);
            CheckEq(deep.Result, PlayResult.Won, "depth 2: alive");
            CheckEq(deep.TakenOf(weak, "treasure"), 1, "depth 2: takes the treasure");
            CheckEq(deep.TakenOf(weak, "potion"), 1, "depth 2: drinks the potion first");
            CheckList(deep.Moves, new[] { Dir.Right, Dir.Right, Dir.Left, Dir.Left, Dir.Down, Dir.Down, Dir.Up, Dir.Up, Dir.Left },
                      "depth 2: potion, treasure, exit");

            // Cornered: every way passes four monsters. Counted with the worst
            // case (14) every way kills, so the runner hopes and walks on.
            GameDefinition random = MiniDungeons.Create();
            Level gauntlet = LevelFile.Parse(random, "EmmmmX\n").Level;
            Playtrace hope = PlayAs(random, gauntlet, "runner", 1, 1.0, 3);
            Check(!hope.Stuck, "a cornered agent still moves");
            Check(hope.Moves.All(d => d == Dir.Right), "it walks toward the exit");
            Check(hope.Result != PlayResult.Playing, "the game ends");

            // A potion at full HP would heal nothing. The agent walks around
            // it when there is a way around, and over it when it is on every
            // way. When the hero is hurt, the potion on the way is taken.
            Level potionOnWay = LevelFile.Parse(game, "E.p.X\n.###.\n.....\n").Level;
            foreach (string id in new[] { "runner", "coward", "killer", "hunter" })
            {
                Playtrace full = PlayAs(game, potionOnWay, id);
                CheckEq(full.TakenOf(game, "potion"), 0, id + ", at full HP: walks around the potion");
                CheckEq(full.Steps, 8, id + ", at full HP: the way around is 8 steps");
                CheckEq(PlayAs(game, LevelFile.Parse(game, "E.p.X\n").Level, id).TakenOf(game, "potion"), 1,
                        id + ", at full HP: over the potion when it is the only way");
                Playtrace hurtOnWay = PlayAs(hurt, LevelFile.Parse(hurt, "E.p.X\n.###.\n.....\n").Level, id);
                CheckEq(hurtOnWay.TakenOf(hurt, "potion"), 1, id + ", hurt: drinks the potion on the way");
                CheckEq(hurtOnWay.Steps, 4, id + ", hurt: the short way");
            }

            // Cornered with a way out: five monsters of 14 stand on the only
            // way, and four potions wait in pockets between them. Every plan
            // of two targets ends in death, because two potions are not
            // enough. The solver finds the way that drinks all four, and the
            // agent walks it, one thing at a time.
            Level pockets = LevelFile.Parse(deadly, "Em.m.m.m.mX\n##p#p#p#p##\n").Level;
            Playtrace wayOut = PlayAs(deadly, pockets, "runner");
            CheckEq(wayOut.Result, PlayResult.Won, "a cornered agent walks the solver's way out");
            CheckEq(wayOut.TakenOf(deadly, "potion"), 4, "it drinks the four potions");
            CheckEq(wayOut.Stats[deadly.StatIndex("hp")], 10, "it reaches the exit with 10 HP");
            CheckEq(wayOut.Steps, 18, "the way with the pockets is 18 steps");
            Check(wayOut.Cornered > 0, "it was cornered");
            CheckEq(PlayAs(deadly, potionFirst, "hunter").Cornered, 0, "an agent with a safe plan is not cornered");

            // Keeping away: the short way passes beside a monster, the long
            // way round does not. A persona that dislikes walking beside
            // monsters takes the long way; one that does not mind, the short.
            Level beside = LevelFile.Parse(game, "E...X\n.#m#.\n.###.\n.....\n").Level;
            Persona wary = game.FindPersona("coward").Clone();
            wary.Risk = 0.5;
            wary.NearThreat = -0.3;
            Playtrace keptAway = Agents.Play(game, beside, 1, wary);
            CheckEq(keptAway.Steps, 10, "a persona that keeps away walks the long way round");
            CheckEq(keptAway.TakenOf(game, "monster"), 0, "it does not fight the monster");
            CheckEq(PlayAs(game, beside, "regular").Steps, 4, "a persona that does not mind walks beside the monster");
            // Its score for the game counts each step beside a monster too.
            // Here the only way passes beside one once: 2 steps, then the exit
            // with 40 HP.
            Level squeeze = LevelFile.Parse(game, "E.X\n.m.\n").Level;
            Playtrace squeezed = Agents.Play(game, squeeze, 1, wary);
            CheckEq(squeezed.Steps, 2, "the coward walks the only way, beside the monster");
            Check(Math.Abs(squeezed.Score - (-0.01 * 2 - 0.3 + 0.5 + wary.HpLeft * 40)) < 1e-9,
                  "the score counts the step beside the monster");

            // The score is the weights times what happened.
            Playtrace scored = PlayAs(game, side, "hunter");
            Check(Math.Abs(scored.Score - (0.75 + 0.5 - 0.01 * 6 + 0.003 * 40)) < 1e-9, "the hunter's score for the game");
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
            CheckEq(compared, 55, "11 maps, 5 personas");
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

        // The Scout's way can be played as a game (the window's WATCH uses
        // this): walked with the damage the Scout counted, it ends at the exit
        // with the HP and the steps the Scout reports. Agents and play-throughs
        // can count damage the way the damage buttons do.
        static void TestPilots()
        {
            Console.WriteLine("the Scout's way plays as a game, and games can count damage like the damage buttons");
            GameDefinition game = MiniDungeons.Create();
            int hp = game.StatIndex("hp"), walked = 0;
            for (int i = 0; i <= 10; ++i)
            {
                LevelLoad load = LevelFile.Load(game, PaperLevel(i));
                if (!load.Ok) continue;
                foreach (RandomMode mode in Checks.SurvivalModes)
                {
                    SolverResult way = Solver.Solve(game, load.Level, null, mode, (ulong)i);
                    if (!way.Ran || !way.Survivable) continue;
                    Playtrace t = Agents.Replay(game, load.Level, (ulong)i, way.Path, mode);
                    string where = "map" + i + " " + mode;
                    CheckEq(t.Result, PlayResult.Won, where + ": the Scout's way reaches the exit");
                    CheckEq(t.Steps, way.Steps, where + ": with the Scout's steps");
                    CheckEq(t.Stats[hp], way.StatLeft, where + ": with the Scout's HP");
                    ++walked;
                }
            }
            Check(walked >= 30, "most paper levels have a way for each damage");

            // A pilot on the way starts it again when the game starts again.
            var level = LevelFile.Parse(game, "E.mX\n").Level;
            var pilot = new PathPilot(new[] { 0, 1, 2, 3 });
            var run = new PlayRun(game, new[] { level }, new ulong[] { 1 }, false, new PlaySettings(RandomMode.WorstCase));
            for (int k = 0; k < 2; ++k)
            {
                pilot.Reset();
                run.Restart();
                while (!run.Over)
                {
                    Dir? d = pilot.NextMove(run.Level, run.State);
                    if (d == null) break;
                    run.Move(d.Value);
                }
                CheckEq(run.State.Result, PlayResult.Won, "the pilot walks the way, game " + (k + 1));
                CheckEq(run.State.Stats[hp], 26, "a play-through can count the worst damage");
            }

            // The runner on a one-way map: the damage it meets follows the mode.
            Level one = LevelFile.Parse(game, "EmX\n").Level;
            CheckEq(Agents.Play(game, one, 1, game.FindPersona("runner"), damage: RandomMode.BestCase).Stats[hp], 35,
                    "an agent's game with the best damage");
            CheckEq(Agents.Play(game, one, 1, game.FindPersona("runner"), damage: RandomMode.WorstCase).Stats[hp], 26,
                    "an agent's game with the worst damage");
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
                var sums = PersonaReport.Measure(game, gen, 1000, 60, 0);
                PersonaReport.Row runner = sums["runner"], coward = sums["coward"];
                PersonaReport.Row killer = sums["killer"], hunter = sums["hunter"];
                foreach (PersonaReport.Row other in new[] { runner, coward, killer })
                    Check(hunter.Treasures > other.Treasures + 3, "the hunter takes the most treasure");
                foreach (PersonaReport.Row other in new[] { runner, coward, hunter })
                    Check(killer.Kills > other.Kills + 1.5, "the killer kills the most monsters");
                foreach (PersonaReport.Row other in new[] { killer, hunter })
                    Check(runner.Steps < other.Steps - 10, "the runner walks the fewest steps");
                Check(coward.Won >= killer.Won && coward.Won >= hunter.Won, "the coward survives at least as often");
                Check(coward.Kills < runner.Kills, "the coward fights fewer monsters than the runner");
                Check(killer.Potions > runner.Potions + 1, "the killer drinks more potions than the runner");
            }
        }
    }
}
