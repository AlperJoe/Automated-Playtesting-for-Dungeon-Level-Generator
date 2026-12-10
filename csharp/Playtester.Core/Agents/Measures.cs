// Named measures: a number read from one agent's game, by name, so that a
// game definition can say in data what a scale or a rule looks at.
//
//   "steps"          the moves the hero made
//   "extra_threats"  the threats it took beyond the fewest it must take on
//                    any way to the goal (in MiniDungeons, extra fights)
//   "extra_steps"    the steps beyond the shortest way to the goal
//   "stat_left"      the stat a lose condition watches (HP) at the end, and
//                    0 when the game was lost
//   "taken:<id>"     how many of the object <id> it took ("taken:treasure")
//
// A scale uses them to measure how its players differ (Spectrum.LowMeasure
// and HighMeasure), and so to bend its handle (Spectrum.Bend).

using System;

namespace Playtester.Core
{
    public static class Measures
    {
        public static readonly string[] Plain = { "steps", "extra_threats", "extra_steps", "stat_left" };
        public const string TakenPrefix = "taken:";

        // True when `name` is a measure this game can read.
        public static bool Known(GameDefinition game, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (Array.IndexOf(Plain, name) >= 0) return true;
            return name.StartsWith(TakenPrefix, StringComparison.Ordinal) &&
                   game.ObjectIndex(name.Substring(TakenPrefix.Length)) >= 0;
        }

        // The measure `name` of the game `t` on `level`. NaN for a name the
        // game does not know.
        public static double Of(GameDefinition game, Level level, Playtrace t, string name)
        {
            switch (name)
            {
                case "steps":
                    return t.Steps;
                case "extra_threats":
                {
                    int fewest = Checks.ThreatsOnWay(game, level, Checks.StartCell(game, level), Checks.WinCells(game, level));
                    int threats = 0;
                    for (int o = 0; o < game.Objects.Count && o < t.Taken.Length; ++o)
                        if (game.Objects[o].Category == Category.Threat) threats += t.Taken[o];
                    return Math.Max(0, threats - Math.Max(0, fewest));
                }
                case "extra_steps":
                {
                    int[] dist = Checks.Distances(game, level, Checks.StartCell(game, level));
                    int shortest = -1;
                    foreach (int c in Checks.WinCells(game, level))
                        if (dist[c] >= 0 && (shortest < 0 || dist[c] < shortest)) shortest = dist[c];
                    return Math.Max(0, t.Steps - Math.Max(0, shortest));
                }
                case "stat_left":
                {
                    int stat = Solver.MainStat(game, out _);
                    if (stat < 0 || stat >= t.Stats.Count) return double.NaN;
                    return t.Result == PlayResult.Lost ? 0 : Math.Max(0, t.Stats[stat]);
                }
            }
            if (name != null && name.StartsWith(TakenPrefix, StringComparison.Ordinal))
            {
                int o = game.ObjectIndex(name.Substring(TakenPrefix.Length));
                return o >= 0 && o < t.Taken.Length ? t.Taken[o] : double.NaN;
            }
            return double.NaN;
        }
    }
}
