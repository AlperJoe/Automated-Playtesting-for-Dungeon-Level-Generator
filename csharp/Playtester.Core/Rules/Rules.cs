// Part 3: plays a game on a level, step by step, with the rules in the game
// definition. It is a game engine without a screen. The designer's play
// preview uses it now, and agents will use it later.
//
// The C++ names are State, Event, Settings and Result inside a `rules`
// namespace. Here they are PlayState, PlayEvent, PlaySettings and
// PlayResult, because Event and the short names clash with Unity's types.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // How a random range becomes a number.
    public enum RandomMode
    {
        Seeded,     // a random number from the game's own random number generator
        WorstCase,  // the number that is worst for the hero (highest damage, lowest heal)
        Fixed,      // the middle of the range
    }

    public enum PlayResult { Playing, Won, Lost }

    public enum Dir { Up, Down, Left, Right }

    // The tool's own random number generator (SplitMix64). It gives the same
    // numbers on every platform, unlike the built-in random tools of C++ and
    // C#, so the same seed gives the same game in C++ and in Unity.
    public class Rng
    {
        public ulong State;

        public Rng() { }
        public Rng(ulong state) { State = state; }

        public ulong Next()
        {
            unchecked
            {
                ulong z = (State += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        // lo..hi, both included.
        public int Range(int lo, int hi)
        {
            if (hi <= lo) return lo;
            unchecked
            {
                return lo + (int)(Next() % (ulong)(hi - lo + 1));
            }
        }

        public Rng Clone() => new Rng(State);
    }

    // Everything that changes during a game. Clone() copies the game, random
    // numbers included.
    public class PlayState
    {
        public int Hero = -1;                       // the hero's tile
        public List<int> Stats = new List<int>();   // by the definition's stat order
        public bool[] Removed = new bool[0];        // per tile: the thing there is gone
        public int Turn;
        public PlayResult Result = PlayResult.Playing;
        public Rng Rng = new Rng();

        public PlayState Clone()
        {
            return new PlayState
            {
                Hero = Hero,
                Stats = new List<int>(Stats),
                Removed = (bool[])Removed.Clone(),
                Turn = Turn,
                Result = Result,
                Rng = Rng.Clone(),
            };
        }
    }

    public class PlayEvent
    {
        public string Text = "";
        public int Cell = -1;
        public int Stat = -1;     // the stat that changed, or -1
        public int Change;        // how much it changed

        public PlayEvent() { }

        public PlayEvent(string text, int cell, int stat = -1, int change = 0)
        {
            Text = text;
            Cell = cell;
            Stat = stat;
            Change = change;
        }
    }

    public class PlaySettings
    {
        public RandomMode Mode = RandomMode.Seeded;
        public int TurnLimit = 1000;    // a safety limit so that every game ends

        public PlaySettings() { }

        public PlaySettings(RandomMode mode, int turnLimit = 1000)
        {
            Mode = mode;
            TurnLimit = turnLimit;
        }
    }

    public static class Rules
    {
        // The number an effect uses, from one of the object's parameters.
        public static int Resolve(Param p, int sign, RandomMode mode, Rng rng)
        {
            if (p.Type != ParamType.Amount || !p.Random) return p.Value;
            switch (mode)
            {
                case RandomMode.Seeded:    return rng.Range(p.Lo, p.Hi);
                case RandomMode.WorstCase: return sign < 0 ? p.Hi : p.Lo;
                case RandomMode.Fixed:     return (p.Lo + p.Hi) / 2;
            }
            return p.Value;
        }

        // The hero on the start tile, with the stats' start values.
        public static PlayState Start(GameDefinition game, Level level, ulong seed)
        {
            var s = new PlayState
            {
                Hero = Checks.StartCell(game, level),
                Removed = new bool[level.Thing.Length],
                Rng = new Rng(seed),
            };
            foreach (var stat in game.Stats)
            {
                int v = 0;
                if (!string.IsNullOrEmpty(stat.StartParam))
                {
                    Param p = game.FindParam(stat.StartObject, stat.StartParam);
                    if (p != null) v = p.Value;
                }
                s.Stats.Add(v);
            }
            if (s.Hero < 0) s.Result = PlayResult.Lost;
            return s;
        }

        public static bool CanMove(GameDefinition game, Level level, PlayState s, Dir d)
        {
            if (s.Result != PlayResult.Playing || s.Hero < 0) return false;
            int t = TargetCell(level, s.Hero, d);
            if (t < 0) return false;
            int g = level.Ground[t];
            if (g < 0 || game.Objects[g].Blocks) return false;
            int th = level.Thing[t];
            return th < 0 || s.Removed[t] || !game.Objects[th].Blocks;
        }

        public static List<Dir> LegalMoves(GameDefinition game, Level level, PlayState s)
        {
            var moves = new List<Dir>();
            foreach (Dir d in new[] { Dir.Up, Dir.Down, Dir.Left, Dir.Right })
                if (CanMove(game, level, s, d)) moves.Add(d);
            return moves;
        }

        // Whether a goal condition holds. Win, lose and test goals all use this.
        public static bool ConditionTrue(GameDefinition game, Level level, PlayState s, Condition c)
        {
            switch (c.Kind)
            {
                case ConditionKind.OnObject:
                {
                    int obj = game.ObjectIndex(c.Object);
                    if (obj < 0 || s.Hero < 0) return false;
                    return level.Ground[s.Hero] == obj || (level.Thing[s.Hero] == obj && !s.Removed[s.Hero]);
                }
                case ConditionKind.StatAtMost:
                {
                    int i = game.StatIndex(c.Stat);
                    return i >= 0 && s.Stats[i] <= c.Value;
                }
                case ConditionKind.StatAtLeast:
                {
                    int i = game.StatIndex(c.Stat);
                    return i >= 0 && s.Stats[i] >= c.Value;
                }
            }
            return false;
        }

        // Moves the hero one tile. The "on enter" behaviors of the objects on
        // the new tile run in the order written in the definition, then the
        // lose and win conditions are checked. Returns what happened; a move
        // that cannot be made changes nothing and returns no events.
        public static List<PlayEvent> Step(GameDefinition game, Level level, PlayState s, Dir d,
                                           PlaySettings settings = null)
        {
            settings = settings ?? new PlaySettings();
            var events = new List<PlayEvent>();
            if (!CanMove(game, level, s, d)) return events;
            s.Hero = TargetCell(level, s.Hero, d);
            ++s.Turn;

            RunBehaviors(game, s, level.Ground[s.Hero], s.Hero, settings, events);
            if (!s.Removed[s.Hero]) RunBehaviors(game, s, level.Thing[s.Hero], s.Hero, settings, events);

            foreach (var c in game.Goal.Lose)
                if (ConditionTrue(game, level, s, c))
                {
                    s.Result = PlayResult.Lost;
                    events.Add(new PlayEvent("Lost: " + c.Label, s.Hero));
                    return events;
                }
            foreach (var c in game.Goal.Win)
                if (ConditionTrue(game, level, s, c))
                {
                    s.Result = PlayResult.Won;
                    events.Add(new PlayEvent("Won: " + c.Label, s.Hero));
                    return events;
                }
            if (s.Turn >= settings.TurnLimit)
            {
                s.Result = PlayResult.Lost;
                events.Add(new PlayEvent("Lost: the turn limit was reached.", s.Hero));
            }
            return events;
        }

        // A copy whose future random numbers are new. Agents use it, so copying
        // the state does not tell them the next damage before it happens.
        public static PlayState WithFreshRandomness(PlayState s, ulong seed)
        {
            PlayState copy = s.Clone();
            unchecked
            {
                copy.Rng.State ^= seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
            }
            copy.Rng.Next();
            return copy;
        }

        // ── Inside ──────────────────────────────────────────────────────────

        static int TargetCell(Level level, int cell, Dir d)
        {
            int x = cell % level.Width, y = cell / level.Width;
            switch (d)
            {
                case Dir.Up:    --y; break;
                case Dir.Down:  ++y; break;
                case Dir.Left:  --x; break;
                case Dir.Right: ++x; break;
            }
            return level.Inside(x, y) ? level.Cell(x, y) : -1;
        }

        static int StatLimit(GameDefinition game, PlayState s, int stat)
        {
            int max = game.StatIndex(game.Stats[stat].MaxStat);
            return max < 0 ? int.MaxValue : s.Stats[max];
        }

        static void RunBehaviors(GameDefinition game, PlayState s, int obj, int cell, PlaySettings settings,
                                 List<PlayEvent> events)
        {
            if (obj < 0) return;
            ObjectDef o = game.Objects[obj];
            foreach (var b in o.Behaviors)
            {
                if (b.Trigger != Trigger.OnEnter) continue;
                foreach (var e in b.Effects)
                {
                    if (e.Kind == EffectKind.Remove)
                    {
                        s.Removed[cell] = true;
                        continue;
                    }
                    int stat = game.StatIndex(e.Stat);
                    Param p = game.FindParam(o.Id, e.Param);
                    if (stat < 0 || p == null) continue;
                    int amount = Resolve(p, e.Sign, settings.Mode, s.Rng);
                    int before = s.Stats[stat];
                    s.Stats[stat] = Math.Min(before + e.Sign * amount, StatLimit(game, s, stat));
                    int change = s.Stats[stat] - before;
                    events.Add(new PlayEvent(o.Name + ": " + game.Stats[stat].Label + " " +
                                             (change >= 0 ? "+" : "") + change + " (now " + s.Stats[stat] + ")",
                                             cell, stat, change));
                }
            }
        }
    }
}
