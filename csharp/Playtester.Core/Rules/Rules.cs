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
        Seeded,     // rolled once per tile when the level starts, from the seed (the real game)
        WorstCase,  // the number that is worst for the hero (highest damage, lowest heal)
        Fixed,      // the middle of the range
        BestCase,   // the number that is best for the hero (lowest damage, highest heal)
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

        // The random amounts of this level, rolled once when it started (see
        // Rules.RollAmounts). They never change during a game, so copies share them.
        public Dictionary<long, int> Rolls = new Dictionary<long, int>();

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
                Rolls = Rolls,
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

        // An agent's guess for random amounts, used instead of Mode when it is
        // 0 or more: how far from the best end of each range toward the worst
        // end (see Rules.AtShare). 0 is the best case, 1 the worst case, and
        // more than 1 goes past the worst end. -1 leaves it to Mode. It never
        // reads the numbers rolled for the level.
        public double Share = -1;

        public PlaySettings() { }

        public PlaySettings(RandomMode mode, int turnLimit = 1000)
        {
            Mode = mode;
            TurnLimit = turnLimit;
        }

        // Random amounts counted at `share` of the way from the best end to the worst end.
        public static PlaySettings AtShare(double share, int turnLimit = 1000)
        {
            return new PlaySettings(RandomMode.Fixed, turnLimit) { Share = share };
        }
    }

    public static class Rules
    {
        // The number an effect uses, from one of the object's parameters.
        // Seeded draws a new number here; a game in progress uses the number
        // rolled when the level started instead (see Amount).
        public static int Resolve(Param p, int sign, RandomMode mode, Rng rng)
        {
            if (p.Type != ParamType.Amount || !p.Random) return p.Value;
            switch (mode)
            {
                case RandomMode.Seeded:    return rng != null ? rng.Range(p.Lo, p.Hi) : (p.Lo + p.Hi) / 2;
                case RandomMode.WorstCase: return sign < 0 ? p.Hi : p.Lo;
                case RandomMode.Fixed:     return (p.Lo + p.Hi) / 2;
                case RandomMode.BestCase:  return sign < 0 ? p.Lo : p.Hi;
            }
            return p.Value;
        }

        // The number `share` of the way from the best end of the range to the
        // worst end: 0 is the best case, 1 the worst case, and more than 1
        // goes past the worst end (never below 0). For damage (sign -1) the
        // best end is the lowest number; for healing it is the highest. It is
        // rounded to the nearest whole number, a half down, so 0.5 gives the
        // same number as Fixed (9 for a monster's 5 to 14).
        public static int AtShare(Param p, int sign, double share)
        {
            if (p.Type != ParamType.Amount || !p.Random) return p.Value;
            double best = sign < 0 ? p.Lo : p.Hi, worst = sign < 0 ? p.Hi : p.Lo;
            return Math.Max(0, (int)Math.Ceiling(best + share * (worst - best) - 0.5));
        }

        // Amount with the way of counting in `settings`: its share when it has
        // one, otherwise its mode.
        public static int Amount(Dictionary<long, int> rolls, int cell, int layer, ObjectDef o, Param p, int sign,
                                 PlaySettings settings, Rng rng)
        {
            if (settings.Share >= 0) return AtShare(p, sign, settings.Share);
            return Amount(rolls, cell, layer, o, p, sign, settings.Mode, rng);
        }

        // The number an effect of the object on `cell` uses. In Seeded mode it
        // is the number rolled for that tile when the level started, so a
        // monster's damage is the same whenever it is counted, like in the
        // original MiniDungeons. The solver uses this too, so its Seeded
        // answer is the game that will really be played for that seed.
        public static int Amount(Dictionary<long, int> rolls, int cell, int layer, ObjectDef o, Param p, int sign,
                                 RandomMode mode, Rng rng)
        {
            if (mode == RandomMode.Seeded && rolls != null && p.Type == ParamType.Amount && p.Random &&
                rolls.TryGetValue(RollKey(cell, layer, ParamSlot(o, p)), out int rolled))
                return rolled;
            return Resolve(p, sign, mode, rng);
        }

        // Rolls every random amount the level's objects use, once, from the
        // seed: tile by tile, ground first, in the definition's order. The rolls
        // use their own random numbers, so the game's own Rng starts at the seed.
        // An amount the level fixes (Level.Amounts) takes the place of its roll.
        public static Dictionary<long, int> RollAmounts(GameDefinition game, Level level, ulong seed)
        {
            var rolls = new Dictionary<long, int>();
            foreach (FixedAmount a in Rolled(game, level, seed)) rolls[RollKey(a.Cell, a.Layer, a.Slot)] = a.Value;
            foreach (FixedAmount a in level.Amounts)
            {
                long key = RollKey(a.Cell, a.Layer, a.Slot);
                if (rolls.ContainsKey(key)) rolls[key] = a.Value;
            }
            return rolls;
        }

        // The numbers rolled from the seed for every random amount of the
        // level, whatever the level fixes, in the order they are rolled.
        public static List<FixedAmount> Rolled(GameDefinition game, Level level, ulong seed)
        {
            var rolled = new List<FixedAmount>();
            var rng = new Rng(unchecked(seed ^ 0xD1B54A32D192ED03UL));
            for (int cell = 0; cell < level.Thing.Length; ++cell)
                for (int layer = 0; layer < 2; ++layer)
                {
                    int obj = layer == 0 ? level.Ground[cell] : level.Thing[cell];
                    if (obj < 0) continue;
                    ObjectDef o = game.Objects[obj];
                    foreach (Param p in UsedAmounts(game, o))
                        rolled.Add(new FixedAmount { Cell = cell, Layer = layer, Slot = ParamSlot(o, p), Value = rng.Range(p.Lo, p.Hi) });
                }
            return rolled;
        }

        // Fixes every random amount of the level at the number the game
        // plays it with for `seed` (its roll, or what the level already
        // fixes). After this the level plays the same whatever the seed.
        public static void FixAmounts(GameDefinition game, Level level, ulong seed)
        {
            Dictionary<long, int> rolls = RollAmounts(game, level, seed);
            level.Amounts = Rolled(game, level, seed);
            foreach (FixedAmount a in level.Amounts) a.Value = rolls[RollKey(a.Cell, a.Layer, a.Slot)];
        }

        // The random amount at a place of an object (FixedAmount.Slot), or
        // null when that place holds no random amount.
        public static Param AmountParam(ObjectDef o, int slot)
        {
            int k = 0;
            foreach (var list in new[] { o.Properties, o.Placement })
                foreach (Param q in list)
                {
                    if (k == slot) return q.Type == ParamType.Amount && q.Random ? q : null;
                    ++k;
                }
            return null;
        }

        // The hero on the start tile, with the stats' start values and the
        // level's random amounts rolled.
        public static PlayState Start(GameDefinition game, Level level, ulong seed)
        {
            var s = new PlayState
            {
                Hero = Checks.StartCell(game, level),
                Removed = new bool[level.Thing.Length],
                Rng = new Rng(seed),
                Rolls = RollAmounts(game, level, seed),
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
            var events = new List<PlayEvent>();
            Step(game, level, s, d, settings, events);
            return events;
        }

        // The same step without its events: the state changes exactly as in
        // Step. An agent's plans play many steps that nobody reads, and
        // writing their events took most of its time.
        public static void StepQuiet(GameDefinition game, Level level, PlayState s, Dir d, PlaySettings settings = null)
        {
            Step(game, level, s, d, settings, null);
        }

        static void Step(GameDefinition game, Level level, PlayState s, Dir d, PlaySettings settings, List<PlayEvent> events)
        {
            settings = settings ?? new PlaySettings();
            if (!CanMove(game, level, s, d)) return;
            s.Hero = TargetCell(level, s.Hero, d);
            ++s.Turn;

            RunBehaviors(game, s, level.Ground[s.Hero], s.Hero, 0, settings, events);
            if (!s.Removed[s.Hero]) RunBehaviors(game, s, level.Thing[s.Hero], s.Hero, 1, settings, events);

            foreach (var c in game.Goal.Lose)
                if (ConditionTrue(game, level, s, c))
                {
                    s.Result = PlayResult.Lost;
                    events?.Add(new PlayEvent("Lost: " + c.Label, s.Hero));
                    return;
                }
            foreach (var c in game.Goal.Win)
                if (ConditionTrue(game, level, s, c))
                {
                    s.Result = PlayResult.Won;
                    events?.Add(new PlayEvent("Won: " + c.Label, s.Hero));
                    return;
                }
            if (s.Turn >= settings.TurnLimit)
            {
                s.Result = PlayResult.Lost;
                events?.Add(new PlayEvent("Lost: the turn limit was reached.", s.Hero));
            }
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

        static long RollKey(int cell, int layer, int slot) => ((long)cell << 16) | ((long)layer << 8) | (long)slot;

        // A parameter's place in its object: properties first, then placement.
        static int ParamSlot(ObjectDef o, Param p)
        {
            int slot = 0;
            foreach (var list in new[] { o.Properties, o.Placement })
                foreach (Param q in list)
                {
                    if (ReferenceEquals(q, p)) return slot;
                    ++slot;
                }
            return -1;
        }

        // The random amounts the object's behaviors use, in the object's order.
        static List<Param> UsedAmounts(GameDefinition game, ObjectDef o)
        {
            var used = new List<Param>();
            foreach (var b in o.Behaviors)
                foreach (var e in b.Effects)
                {
                    if (e.Kind != EffectKind.ChangeStat) continue;
                    Param p = game.FindParam(o.Id, e.Param);
                    if (p != null && p.Type == ParamType.Amount && p.Random && !used.Contains(p)) used.Add(p);
                }
            used.Sort((a, b) => ParamSlot(o, a).CompareTo(ParamSlot(o, b)));
            return used;
        }

        static int StatLimit(GameDefinition game, PlayState s, int stat)
        {
            int max = game.StatIndex(game.Stats[stat].MaxStat);
            return max < 0 ? int.MaxValue : s.Stats[max];
        }

        static void RunBehaviors(GameDefinition game, PlayState s, int obj, int cell, int layer, PlaySettings settings,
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
                    int amount = Amount(s.Rolls, cell, layer, o, p, e.Sign, settings, s.Rng);
                    int before = s.Stats[stat];
                    s.Stats[stat] = Math.Min(before + e.Sign * amount, StatLimit(game, s, stat));
                    if (events == null) continue;
                    int change = s.Stats[stat] - before;
                    events.Add(new PlayEvent(o.Name + ": " + game.Stats[stat].Label + " " +
                                             (change >= 0 ? "+" : "") + change + " (now " + s.Stats[stat] + ")",
                                             cell, stat, change));
                }
            }
        }
    }
}
