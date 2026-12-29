// Tests for the combined player: a player on the fight scale and the
// treasure scale at once (Spectrum.Combine, Methodology 3.4).

using System;
using System.Collections.Generic;
using System.Linq;
using Playtester.Core;
using Playtester.Core.Games;

namespace Playtester.Tests
{
    public static partial class Program
    {
        static readonly string[] BothScales = { "fight", "treasure" };

        static bool SameWeights(Persona a, Persona b)
        {
            if (a.Step != b.Step || a.Death != b.Death || a.Win != b.Win || a.HpLeft != b.HpLeft ||
                a.NearThreat != b.NearThreat || a.Risk != b.Risk || a.Depth != b.Depth) return false;
            var ids = a.Takes.Select(w => w.Object).Union(b.Takes.Select(w => w.Object));
            return ids.All(id => a.WeightOf(id) == b.WeightOf(id));
        }

        static void TestCombinedPlayer()
        {
            Console.WriteLine("a combined player takes the moves of both scales, and a player on one scale stays the same");
            GameDefinition game = MiniDungeons.Create();
            Spectrum fight = game.FindSpectrum("fight"), treasure = game.FindSpectrum("treasure");

            // The middle of both scales is the regular player.
            Persona middle = Spectrum.Combine(game, BothScales, new[] { 50.0, 50.0 });
            Check(middle != null, "the player at (50, 50) exists");
            Check(SameWeights(middle, game.FindPersona("regular")), "(50, 50) is the regular player");

            // A player who moved on one scale only is that scale's player, to
            // the last digit, at every step of 5 of the handle.
            for (int h = 0; h <= 100; h += 5)
            {
                Check(SameWeights(Spectrum.Combine(game, BothScales, new[] { (double)h, 50.0 }), fight.AtHandle(game, h)),
                      "(" + h + ", 50) is the fight scale's player at " + h);
                Check(SameWeights(Spectrum.Combine(game, BothScales, new[] { 50.0, (double)h }), treasure.AtHandle(game, h)),
                      "(50, " + h + ") is the treasure scale's player at " + h);
            }

            // The two corners on the hunter's side: the treasure-loving coward
            // and the treasure-loving killer. No weight is moved by both scales.
            Persona coward = Spectrum.Combine(game, BothScales, new[] { 0.0, 100.0 });
            CheckEq(coward.WeightOf("monster"), -0.1, "treasure-loving coward: the coward's fight weight");
            CheckEq(coward.NearThreat, -0.3, "treasure-loving coward: the coward's keep-away");
            CheckEq(coward.HpLeft, 0.05, "treasure-loving coward: the coward's HP left");
            CheckEq(coward.WeightOf("treasure"), 0.75, "treasure-loving coward: the hunter's treasure weight");
            CheckEq(coward.Risk, 1.0, "treasure-loving coward: expects 14");
            CheckEq(coward.Step, -0.01, "treasure-loving coward: the regular step");
            CheckEq(coward.Id, "fight@0+treasure@100", "it is named by both handles");

            Persona killer = Spectrum.Combine(game, BothScales, new[] { 100.0, 100.0 });
            CheckEq(killer.WeightOf("monster"), 0.75, "treasure-loving killer: the killer's fight weight");
            CheckEq(killer.NearThreat, 0.0, "treasure-loving killer: no keep-away");
            CheckEq(killer.HpLeft, 0.003, "treasure-loving killer: the regular HP left");
            CheckEq(killer.WeightOf("treasure"), 0.75, "treasure-loving killer: the hunter's treasure weight");
            CheckEq(killer.Risk, 1.0, "treasure-loving killer: expects 14");

            // The hurried killer takes the killer's wish and the runner's
            // hurry, and no scale moves the damage expected: every point of
            // the square expects 14.
            Persona hurriedKiller = Spectrum.Combine(game, BothScales, new[] { 100.0, 0.0 });
            CheckEq(hurriedKiller.WeightOf("monster"), 0.75, "hurried killer: the killer's fight weight");
            CheckEq(hurriedKiller.Step, -0.03, "hurried killer: the runner's hurry");
            for (int f = 0; f <= 100; f += 10)
                for (int t = 0; t <= 100; t += 10)
                    CheckEq(Spectrum.Combine(game, BothScales, new[] { (double)f, (double)t }).Risk, 1.0,
                            "(" + f + ", " + t + ") expects 14");

            // A copy of the game gives the same player, and a missing scale gives none.
            Check(SameWeights(Spectrum.Combine(game.Clone(), BothScales, new[] { 0.0, 100.0 }), coward), "a copy gives the same player");
            Check(Spectrum.Combine(game, new[] { "fight", "no_such_scale" }, new[] { 0.0, 100.0 }) == null, "a missing scale gives no player");
            Check(Spectrum.Combine(game, BothScales, new[] { 0.0 }) == null, "one handle per scale");
        }
    }
}
