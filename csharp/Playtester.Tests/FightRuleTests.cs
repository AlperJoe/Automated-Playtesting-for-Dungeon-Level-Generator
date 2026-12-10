// Tests for the designer's fight rule, "Fights for a fighter" (a check of
// kind SpectrumEnds): the killer and the coward play a level, and the rule
// counts the killer's extra fights and the coward's HP at the exit.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        static void TestFightRule()
        {
            Console.WriteLine("the fight rule plays the killer and the coward, and counts extra fights and HP");
            if (!BridgeOrSkip()) return;
            GameDefinition game = MiniDungeons.Create();
            Check rule = game.Goal.Checks.Find(c => c.Id == "fights");
            Check(rule != null, "the rule exists");
            if (rule == null) return;
            CheckEq(rule.Kind, CheckKind.SpectrumEnds, "kind");
            Check(rule.NeedsAgents, "it plays agents");
            CheckEq(Def.Setting(rule, "enabled", -1), 0, "off by default");
            CheckEq(Def.Setting(rule, "min", -1), 3, "at least 3 by default");
            CheckEq(Def.Setting(rule, "max", -1), 5, "at most 5 by default");
            CheckEq(Def.Setting(rule, "keep", -1), 30, "the coward keeps 30 by default");
            Check(game.CheckSetting("fights", "keep").Quiet, "the coward's HP is a quiet setting");
            CheckEq(game.CheckSetting("fights", "max").Min, 3, "at most 2 is not offered");

            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                GenerationReport made = GenerationLoop.GenerateUntilPass(game, source, 1000);
                Level level = made.Level;
                ulong seed = made.Seed;
                CheckResult off = made.Results.Find(r => r.Id == "fights");
                Check(off != null && !off.Ran && off.Reason == "Off.", "an off rule does not play");

                // Every range: both ends play, the killer first.
                game.CheckSetting("fights", "min").Value = 0;
                game.CheckSetting("fights", "max").Value = 8;
                game.CheckSetting("fights", "keep").Value = 0;
                CheckResult all = Checks.Measure(game, level, rule, seed);
                Check(all.Ran, "ran");
                CheckEq(all.Agents.Count, 2, "two agents");
                AgentResult killer = all.Agents[0], coward = all.Agents[1];
                CheckEq(killer.Persona, "killer", "the killer first");
                CheckEq(killer.Point, 100.0, "the killer at 100");
                CheckEq(coward.Persona, "coward", "then the coward");
                CheckEq(coward.Point, 0.0, "the coward at 0");

                // Extra fights are the fights beyond the fewest on any way.
                int fewest = Checks.ThreatsOnWay(game, level, Checks.StartCell(game, level), Checks.WinCells(game, level));
                Playtrace k = Agents.Play(game, level, seed, game.FindPersona("killer"));
                CheckEq(killer.Extra, Math.Max(0, k.TakenOf(game, "monster") - fewest), "extra fights");
                CheckList(killer.Game.Path, k.Path, "the same game as playing alone");
                CheckEq(all.Value, killer.Extra, "the rule's number is the killer's extra fights");
                CheckList(all.Cells, killer.Game.Path, "pointing at the rule shows the killer's way");
                if (killer.Won) CheckEq(killer.Fights.Count, k.TakenOf(game, "monster"), "one tile for each fight");
                Playtrace c = Agents.Play(game, level, seed, game.FindPersona("coward"));
                CheckEq(coward.StatLeft, c.Stats[game.StatIndex("hp")], "the coward's HP at the end");
                CheckEq(all.Passed, killer.Won && coward.Won, "passes when both reach the exit");

                // A range without the killer's number fails, with its reason.
                int n = killer.Extra;
                game.CheckSetting("fights", "min").Value = n + 1;
                game.CheckSetting("fights", "max").Value = n + 1;
                CheckResult miss = Checks.Measure(game, level, rule, seed);
                Check(!miss.Passed, "a range without the killer's number fails");
                Check(miss.Agents[0].Reason.Contains("(asked " + (n + 1) + " to " + (n + 1) + ")"), "says what was asked: " + miss.Agents[0].Reason);
                CheckEq(miss.Agents.Count, 2, "in full both still play");
                CheckResult quick = Checks.Measure(game, level, rule, seed, true);
                CheckEq(quick.Agents.Count, 1, "fast: the coward does not play once the killer failed");
                Check(!quick.Passed, "fast: failed");

                // The coward must keep enough HP.
                game.CheckSetting("fights", "min").Value = 0;
                game.CheckSetting("fights", "max").Value = 8;
                game.CheckSetting("fights", "keep").Value = 41;
                CheckResult greedy = Checks.Measure(game, level, rule, seed);
                Check(!greedy.Passed, "nobody keeps 41 of 40 HP");
                if (coward.Won) Check(greedy.Agents[1].Reason.Contains("(needs 41)"), "says what it needs: " + greedy.Agents[1].Reason);

                // In the loop the rule waits for the other rules.
                game.CheckSetting("fights", "enabled").Value = 1;
                game.CheckSetting("fights", "keep").Value = 0;
                game.CheckSetting("distance", "min").Value = 60;
                CheckResult waits = Checks.RunChecks(game, level, seed, true).Find(r => r.Id == "fights");
                Check(!waits.Ran && waits.Reason == "Waits for the other rules.", "fast: waits for the other rules");
                CheckResult plays = Checks.RunChecks(game, level, seed).Find(r => r.Id == "fights");
                Check(plays.Ran && plays.Agents.Count == 2, "in full it plays anyway");
                game.CheckSetting("distance", "min").Value = Def.Setting(MiniDungeons.Create().Goal.Checks.Find(x => x.Id == "distance"), "min", 0);
            }

            // The generation loop with the rule at its defaults finds a level
            // where the killer finds 3 to 5 extra fights and the coward keeps 30.
            GameDefinition fresh = MiniDungeons.Create();
            fresh.CheckSetting("fights", "enabled").Value = 1;
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, fresh.Generator.Script)), "load: " + source.Error);
                GenerationReport a = GenerationLoop.GenerateUntilPass(fresh, source, 1000);
                GenerationReport b = GenerationLoop.GenerateUntilPass(fresh, source, 1000);
                Check(a.Passed, "a level is found");
                CheckEq(a.Seed, b.Seed, "repeatable");
                CheckResult f = a.Results.Find(r => r.Id == "fights");
                Check(f.Ran && f.Passed, "the rule passed");
                CheckEq(f.Agents.Count, 2, "both agents are in the report");
                Check(f.Agents[0].Extra >= 3 && f.Agents[0].Extra <= 5, "3 to 5 extra fights");
                Check(f.Agents[1].StatLeft >= 30, "the coward kept 30");

                // A target no level meets: the report names the rule, and the
                // level that is shown still has both agents' games.
                fresh.CheckSetting("fights", "min").Value = 8;
                fresh.CheckSetting("fights", "max").Value = 8;
                fresh.CheckSetting("fights", "keep").Value = 40;
                fresh.Generator.TryLimit.Value = 5;
                GenerationReport none = GenerationLoop.GenerateUntilPass(fresh, source, 1000);
                Check(!none.Passed, "not found");
                Check(none.Failures.Any(x => x.Id == "fights"), "the rule is named");
                CheckResult shown = none.Results.Find(r => r.Id == "fights");
                Check(shown.Ran && shown.Agents.Count == 2, "the level shown has both games");
            }
        }
    }
}
