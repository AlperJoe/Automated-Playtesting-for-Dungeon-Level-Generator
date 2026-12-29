// Named measures: a number read from an agent's game, by name, so that a
// game definition can say in data what a scale, a rule or a point looks at.
//
// Read from one game (Of):
//   "steps"          the moves the hero made
//   "extra_threats"  the threats it took beyond the fewest it must take on
//                    any way to the goal (in MiniDungeons, extra fights)
//   "threats_left"   the threats still on the level at the end (monsters left
//                    alive)
//   "extra_steps"    the steps beyond the shortest way to the goal
//   "stat_left"      the stat a lose condition watches (HP) at the end, and
//                    0 when the game was lost
//   "taken:<id>"     how many of the object <id> it took ("taken:treasure")
//
// Read against the neutral player's game of the same level with the same
// damage (Against). The neutral player has no wish of its own (the regular
// player in MiniDungeons), so it marks the zero point of every price:
//   "steps_added"    the steps beyond the neutral player's
//   "stat_kept"      the HP it has left beyond the neutral player's
//   "stat_given_up"  the HP the neutral player has left beyond its own
// Each is a difference with a sign, so it is below 0 when the player moved
// the other way. "stat_given_up" is "stat_kept" with the other sign.
//
// Read between two players' games of the same level with the same damage
// (Between):
//   "left:<id>"      how many of the object <id> the other player takes and
//                    this one leaves, counted thing by thing
//
// A scale uses them to measure how its players differ (Spectrum.LowMeasure
// and HighMeasure), and so to bend its handle (Spectrum.Bend). A point on
// the square uses them to measure what its wish costs (PlayerSquare).

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public static class Measures
    {
        public static readonly string[] Plain = { "steps", "extra_threats", "threats_left", "extra_steps", "stat_left" };
        public static readonly string[] Compared = { "steps_added", "stat_kept", "stat_given_up" };
        public const string TakenPrefix = "taken:";
        public const string LeftPrefix = "left:";

        // True when `name` is a measure this game can read from one game.
        public static bool Known(GameDefinition game, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (Array.IndexOf(Plain, name) >= 0) return true;
            return name.StartsWith(TakenPrefix, StringComparison.Ordinal) &&
                   game.ObjectIndex(name.Substring(TakenPrefix.Length)) >= 0;
        }

        // True when `name` is read against the neutral player's game.
        public static bool IsCompared(string name) => Array.IndexOf(Compared, name) >= 0;

        // True when `name` is read between two players' games, for an object
        // this game has.
        public static bool IsBetween(GameDefinition game, string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith(LeftPrefix, StringComparison.Ordinal) &&
                   game.ObjectIndex(name.Substring(LeftPrefix.Length)) >= 0;
        }

        // The measure `name` of the game `t` on `level`. NaN for a name that
        // is not read from one game.
        public static double Of(GameDefinition game, Level level, Playtrace t, string name)
        {
            switch (name)
            {
                case "steps":
                    return t.Steps;
                case "extra_threats":
                {
                    int fewest = Checks.ThreatsOnWay(game, level, Checks.StartCell(game, level), Checks.WinCells(game, level));
                    return Math.Max(0, ThreatsTaken(game, t) - Math.Max(0, fewest));
                }
                case "threats_left":
                {
                    int threats = 0;
                    foreach (int thing in level.Thing)
                        if (thing >= 0 && game.Objects[thing].Category == Category.Threat) ++threats;
                    return Math.Max(0, threats - ThreatsTaken(game, t));
                }
                case "extra_steps":
                {
                    int shortest = Checks.ShortestWay(game, level).Count - 1;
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

        // The compared measure `name` of the game `t`, against `neutral`: the
        // neutral player's game of the same level with the same seed. NaN for
        // a name that is not compared.
        public static double Against(GameDefinition game, Level level, Playtrace t, Playtrace neutral, string name)
        {
            switch (name)
            {
                case "steps_added":
                    return Of(game, level, t, "steps") - Of(game, level, neutral, "steps");
                case "stat_kept":
                    return Of(game, level, t, "stat_left") - Of(game, level, neutral, "stat_left");
                case "stat_given_up":
                    return Of(game, level, neutral, "stat_left") - Of(game, level, t, "stat_left");
            }
            return double.NaN;
        }

        // The measure `name` between two games of the same level with the same
        // seed: how many of an object the `other` player takes and `t` leaves.
        // It compares the things and not the counts, so a thing only `t` takes
        // makes up for nothing. NaN for a name that is not read between two.
        public static double Between(GameDefinition game, Level level, Playtrace t, Playtrace other, string name)
        {
            if (!IsBetween(game, name)) return double.NaN;
            int o = game.ObjectIndex(name.Substring(LeftPrefix.Length));
            HashSet<int> left = TakenCells(level, other, o);
            left.ExceptWith(TakenCells(level, t, o));
            return left.Count;
        }

        // The tiles of the things of object `o` that the hero took. The first
        // step onto a thing takes it, and the start tile is no step.
        public static HashSet<int> TakenCells(Level level, Playtrace t, int o)
        {
            var cells = new HashSet<int>();
            for (int i = 1; i < t.Path.Count; ++i)
                if (level.Thing[t.Path[i]] == o) cells.Add(t.Path[i]);
            return cells;
        }

        static int ThreatsTaken(GameDefinition game, Playtrace t)
        {
            int threats = 0;
            for (int o = 0; o < game.Objects.Count && o < t.Taken.Length; ++o)
                if (game.Objects[o].Category == Category.Threat) threats += t.Taken[o];
            return threats;
        }
    }
}
