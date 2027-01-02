// Tests for the guided change loop (ChangeLoop) and the damages a level can
// fix (Level.Amounts), decided on 2 January.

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
        static void TestFixedAmounts()
        {
            Console.WriteLine("a level can fix its damages, and a monster keeps its damage when it moves");
            GameDefinition game = MiniDungeons.Create();
            LevelLoad load = LevelFile.Load(game, Path.Combine(LevelDir, "minidungeons", "map1.txt"));
            Check(load.Ok, load.Error);
            Level level = load.Level;
            int monster = game.ObjectIndex("monster");
            const ulong seed = 42, other = 4242;

            // Without fixed amounts every damage is rolled from the number.
            List<FixedAmount> rolled = Rules.Rolled(game, level, seed);
            CheckEq(rolled.Count, level.Count(monster), "one roll for each monster");
            Dictionary<long, int> rolls = Rules.RollAmounts(game, level, seed);
            CheckList(rolls.Values.OrderBy(v => v).ToList(), rolled.Select(a => a.Value).OrderBy(v => v).ToList(), "a generated level plays its rolls");
            Check(rolled.TrueForAll(a => a.Value >= 5 && a.Value <= 14), "every roll is 5 to 14");

            // Fixed, the level plays the same whatever the number.
            Level fixedLevel = level.Clone();
            Rules.FixAmounts(game, fixedLevel, seed);
            CheckEq(fixedLevel.Amounts.Count, rolled.Count, "every damage is fixed");
            CheckList(Rules.RollAmounts(game, fixedLevel, other).Values.ToList(), rolls.Values.ToList(), "with another number it keeps the damages");
            Persona killer = PointPlay.Player(game, new[] { 100.0, 50.0 });
            Playtrace a = Agents.Play(game, fixedLevel, seed, killer), b = Agents.Play(game, fixedLevel, other, killer);
            CheckList(a.Path, b.Path, "the same game with another number");
            CheckList(a.Stats, b.Stats, "and the same HP");
            Check(level.Amounts.Count == 0, "the level it was copied from fixes nothing");
            Level copy = fixedLevel.Clone();
            copy.Amounts[0].Value = 5;
            Check(fixedLevel.Amounts[0].Value == rolled[0].Value, "a copy's damages are its own");

            // A monster that moves keeps its damage.
            int from = fixedLevel.Find(monster);
            int to = Enumerable.Range(0, fixedLevel.Thing.Length).First(c => fixedLevel.Thing[c] < 0 && Checks.Walkable(game, fixedLevel, c));
            int damage = fixedLevel.AmountAt(from, 1, fixedLevel.Amounts.Find(x => x.Cell == from).Slot).Value;
            fixedLevel.MoveThing(from, to);
            CheckEq(fixedLevel.Thing[to], monster, "the monster stands on its new tile");
            CheckEq(fixedLevel.Thing[from], -1, "and its old tile is empty");
            CheckEq(fixedLevel.Amounts.Find(x => x.Cell == to).Value, damage, "with its damage");
            Check(!fixedLevel.Amounts.Exists(x => x.Cell == from), "nothing is fixed on the old tile");
        }

        static void TestChangeLoop()
        {
            Console.WriteLine("the guided change loop changes the closest level when no tried level fits");
            if (!BridgeOrSkip()) return;
            GameDefinition game = WithTable();
            using (var source = new GeneratorSource())
            {
                Check(source.Load(Path.Combine(ScriptDir, game.Generator.Script)), "load: " + source.Error);

                // Without a player on the square it is the generation loop.
                GenerationReport plain = ChangeLoop.Generate(game, source, 1000);
                GenerationReport before = GenerationLoop.GenerateUntilPass(game, source, 1000);
                Check(plain.Loop == null, "no loop without a point");
                CheckEq(plain.Seed, before.Seed, "the same level number");
                CheckEq(plain.Level.ToText(game), before.Level.ToText(game), "the same level");

                // A level that fits as it was generated.
                SquareGoal.Pick(game, new[] { 100.0, 50.0 });
                GenerationReport generated = null;
                for (ulong s = 1000; s < 1300 && generated == null; s += 97)
                {
                    GenerationReport r = ChangeLoop.Generate(game, source, s);
                    if (r.Passed && r.Tries == 1) generated = r;
                }
                Check(generated != null, "some first try fits the killer");
                if (generated != null)
                {
                    CheckEq(generated.Loop.Label, FitLabel.Generated, "it is labelled generated");
                    CheckEq(generated.Loop.Changes.Count, 0, "with no changes");
                    Check(generated.Level.Amounts.Count == 0, "and no damage fixed");
                    CheckEq(generated.Loop.OtherRolls, ChangeLoop.OtherRolls, "the final check plays other damage rolls");
                }

                // With one try and a narrow range, the loop has to change the level.
                game.Generator.TryLimit.Value = 1;
                foreach (var (at, id) in new[] { (new[] { 50.0, 100 }, "treasure_steps"), (new[] { 100.0, 50 }, "fight_hp_given_up") })
                {
                    SquareGoal.Pick(game, at);
                    DecidingPrice d = SquareGoal.Used(game.Square, at).Find(x => x.Id == id);
                    Check(d != null, id + " decides at " + SquareGoal.At(at));
                    if (d == null) continue;
                    int middle = (d.DefaultMin + d.DefaultMax) / 2;
                    SetRange(game, id, middle, middle + 1);
                    int changed = 0, fitted = 0;
                    bool repeated = false;
                    for (ulong s = 7000; s < 7000 + 97 * 4; s += 97)
                    {
                        GenerationReport r = ChangeLoop.Generate(game, source, s);
                        string what = SquareGoal.At(at) + " from " + s + ": ";
                        ChangeReport loop = r.Loop;
                        Check(loop != null, what + "the loop ran");
                        if (loop == null || loop.Label == FitLabel.Generated) continue;
                        ++changed;
                        Check(loop.Candidates > 0 && loop.Candidates <= ChangeLoop.PositionBudget + ChangeLoop.DamageBudget, what + "within the budget");
                        double last = loop.StartScore;
                        foreach (LevelChange c in loop.Changes)
                        {
                            Check(c.ScoreAfter <= last + 1e-9, what + "no kept change raises the score");
                            last = c.ScoreAfter;
                            Check(c.Reason.Length > 0 && c.Price.Length > 0, what + "each change says why");
                        }
                        Check(Math.Abs(last - loop.EndScore) < 1e-9, what + "the last change gives the end score");
                        CheckEq(r.Passed, loop.Label != FitLabel.NoFit, what + "a level fits exactly when it has a label other than no fit");
                        CheckEq(r.Passed, loop.EndScore == 0, what + "and its score is 0");
                        CheckEq(Checks.AllPassed(Checks.RunChecks(game, r.Level, r.Seed)), r.Passed, what + "checked again, it says the same");
                        Check(ChangeLoop.RulesHold(game, r.Level, r.Seed), what + "every rule without agents holds");
                        Check(r.Level.Amounts.TrueForAll(x => x.Value >= 5 && x.Value <= 14), what + "every damage stays 5 to 14");
                        foreach (LevelChange c in loop.Changes.Where(x => x.Kind == ChangeKind.Damage))
                            CheckEq(Math.Abs(c.DamageTo - c.DamageFrom), 1, what + "damage changes by 1");
                        if (id == "treasure_steps")
                            CheckEq(loop.DamageChanges, 0, what + "steps are never fixed with damage");
                        if (loop.Label == FitLabel.Damage) Check(loop.DamageChanges > 0, what + "labelled damage only with a damage change");
                        if (loop.Label == FitLabel.Positions) CheckEq(loop.DamageChanges, 0, what + "labelled positions only without one");
                        if (r.Passed) ++fitted;
                        if (repeated) continue;
                        repeated = true;
                        GenerationReport again = ChangeLoop.Generate(game, source, s);
                        CheckEq(again.Level.ToText(game), r.Level.ToText(game), what + "the same search gives the same level");
                        CheckEq(again.Loop.Changes.Count, loop.Changes.Count, what + "with the same changes");
                    }
                    Check(changed > 0, SquareGoal.At(at) + ": the loop changed some level");
                    Console.WriteLine("  " + SquareGoal.At(at) + " " + id + " " + middle + " to " + (middle + 1) + ": " + fitted + " of " + changed + " changed levels fit");
                }
            }
        }
    }
}
