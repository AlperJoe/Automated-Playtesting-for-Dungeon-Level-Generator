// Tests for the rules that play a list of players (checks of kind Players):
// "Treasure for cowards and killers", where two combined players must both
// take treasure, and "A close call for the killer", where the killer must
// reach the exit with little HP.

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
        static void TestPlayersRules()
        {
            Console.WriteLine("the player-list rules play their players, and count treasure and HP");
            GameDefinition game = MiniDungeons.Create();
            Check forAll = game.Goal.Checks.Find(c => c.Id == "treasure_for_all");
            Check close = game.Goal.Checks.Find(c => c.Id == "close_call");
            Check(forAll != null && close != null, "both rules exist");
            if (forAll == null || close == null) return;
            foreach (Check rule in new[] { forAll, close })
            {
                CheckEq(rule.Kind, CheckKind.Players, rule.Id + ": kind");
                Check(rule.NeedsAgents, rule.Id + ": it plays agents");
                CheckEq(Def.Setting(rule, "enabled", -1), 0, rule.Id + ": off by default");
            }
            CheckEq(Def.Setting(forAll, "min", -1), 6, "at least 6 treasures by default");
            CheckEq(forAll.Players.Count, 2, "two players take treasure");
            CheckList(forAll.Players[0].Handles, new[] { 0.0, 100.0 }, "the treasure-loving coward stands at fight 0, treasure 100");
            CheckList(forAll.Players[1].Handles, new[] { 100.0, 100.0 }, "the treasure-loving killer stands at fight 100, treasure 100");
            CheckEq(Def.Setting(close, "min", -1), 1, "at least 1 HP by default");
            CheckEq(Def.Setting(close, "max", -1), 5, "at most 5 HP by default");
            CheckEq(close.Players[0].Persona, "killer", "the close call is the killer's");
            Check(game.Clone().Goal.Checks.Find(c => c.Id == "treasure_for_all").Players.Count == 2, "a copy keeps the players");
            Check(!ReferenceEquals(game.Clone().Goal.Checks.Find(c => c.Id == "treasure_for_all").Players[0], forAll.Players[0]),
                  "a copy has its own players");

            // The validator catches a player with an unknown measure or scale.
            GameDefinition broken = MiniDungeons.Create();
            broken.Goal.Checks.Find(c => c.Id == "treasure_for_all").Players[0].Measure = "no_such_measure";
            broken.Goal.Checks.Find(c => c.Id == "close_call").Players[0].Persona = "nobody";
            List<string> problems = Def.Validate(broken);
            Check(problems.Any(p => p.Contains("no_such_measure")), "an unknown measure is a problem");
            Check(problems.Any(p => p.Contains("nobody")), "an unknown persona is a problem");

            if (!BridgeOrSkip()) return;
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);
                GenerationReport made = GenerationLoop.GenerateUntilPass(game, source, 1000);
                Level level = made.Level;
                ulong seed = made.Seed;
                CheckResult off = made.Results.Find(r => r.Id == "treasure_for_all");
                Check(off != null && !off.Ran && off.Reason == "Off.", "an off rule does not play");

                // On, the rule plays both players, and its result is what the
                // two games measure.
                forAll.Settings.Find(p => p.Id == "enabled").Value = 1;
                CheckResult r = Checks.Measure(game, level, forAll, seed);
                CheckEq(r.Agents.Count, 2, "both players played");
                string[] scales = { "fight", "treasure" };
                Persona coward = Spectrum.Combine(game, scales, new[] { 0.0, 100.0 });
                Persona killer = Spectrum.Combine(game, scales, new[] { 100.0, 100.0 });
                Playtrace tc = Agents.Play(game, level, seed, coward), tk = Agents.Play(game, level, seed, killer);
                CheckEq(r.Agents[0].Value, (int)Measures.Of(game, level, tc, "taken:treasure"), "the coward's treasures are its game's");
                CheckEq(r.Agents[1].Value, (int)Measures.Of(game, level, tk, "taken:treasure"), "the killer's treasures are its game's");
                bool expected = tc.Result == PlayResult.Won && tk.Result == PlayResult.Won &&
                                r.Agents[0].Value >= 6 && r.Agents[1].Value >= 6;
                CheckEq(r.Passed, expected, "it passes when both reach the exit with at least 6");
                CheckEq(r.Value, r.Agents[0].Value, "its value is the first player's");
                Check(r.Reason.Contains("treasure-loving coward") && r.Reason.Contains("treasure-loving killer"), "the reason names both players");

                // Asking for more than either took makes it fail, and with
                // fast the second player does not play once the first failed.
                forAll.Settings.Find(p => p.Id == "min").Value = 8;
                CheckResult tooMany = Checks.Measure(game, level, forAll, seed);
                Check(!tooMany.Passed, "8 treasures cannot pass, a level has 7");
                CheckEq(Checks.Measure(game, level, forAll, seed, fast: true).Agents.Count, 1, "with fast, it stops after the first failure");

                // The close call reads the killer's HP at the exit.
                close.Settings.Find(p => p.Id == "enabled").Value = 1;
                close.Settings.Find(p => p.Id == "min").Value = 1;
                close.Settings.Find(p => p.Id == "max").Value = 40;
                CheckResult wide = Checks.Measure(game, level, close, seed);
                Playtrace kill = Agents.Play(game, level, seed, game.FindPersona("killer"));
                CheckEq(wide.Agents[0].Value, (int)Measures.Of(game, level, kill, "stat_left"), "the close call reads the killer's HP");
                CheckEq(wide.Passed, kill.Result == PlayResult.Won, "with 1 to 40 HP it only asks the killer to get through");
                int hp = wide.Agents[0].Value;
                if (kill.Result == PlayResult.Won)
                {
                    close.Settings.Find(p => p.Id == "min").Value = hp + 1;
                    close.Settings.Find(p => p.Id == "max").Value = 40;
                    Check(!Checks.Measure(game, level, close, seed).Passed, "asking for more HP than it kept fails");
                    close.Settings.Find(p => p.Id == "min").Value = hp;
                    close.Settings.Find(p => p.Id == "max").Value = hp;
                    Check(Checks.Measure(game, level, close, seed).Passed, "asking for exactly the HP it kept passes");
                }

                // In the generation loop, a level the loop keeps passes the rule.
                GameDefinition on = MiniDungeons.Create();
                on.CheckSetting("treasure_for_all", "enabled").Value = 1;
                GenerationReport kept = GenerationLoop.GenerateUntilPass(on, source, 1000);
                if (kept.Passed)
                    Check(kept.Results.Find(x => x.Id == "treasure_for_all").Passed, "a kept level keeps the rule");
                CheckEq(GenerationLoop.GenerateUntilPass(on, source, 1000).Seed, kept.Seed, "the same number gives the same level");
            }
        }
    }
}
