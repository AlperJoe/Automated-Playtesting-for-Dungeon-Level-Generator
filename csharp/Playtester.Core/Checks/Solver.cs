// Part 4, the solver: is there a way from the start to a win on which the
// hero stays alive? It answers for any game, because it reads everything from
// the definition: the objects' "on enter" behaviors, the stats with their
// upper limits, and the win and lose conditions. It applies them in the same
// order as Rules.Step.
//
// How it searches: a breadth-first search over states. A state is the hero's
// tile plus which of the "relevant" things are already gone. A thing is
// relevant when stepping on it changes a stat that a win or lose condition
// uses (in MiniDungeons: monsters and potions change HP). Other things, like
// treasures, never block and never matter for surviving, so they stay out of
// the state; this keeps the search small.
//
// For each state the search keeps only the best stat values found so far
// (for MiniDungeons: the most HP). A new way into a state is only followed
// when it is better in some stat and not worse in any. So the search ends,
// and it finds the most HP the hero can have at the exit.
//
// Random amounts (a monster's 5 to 14 damage) need one number. The caller
// picks how: RandomMode.Seeded uses the numbers rolled for this level's seed
// when it starts (Fate: the real game for that seed), RandomMode.BestCase the
// number that is best for the hero (Fortune), RandomMode.Fixed the middle of
// the range (Fair fight) and RandomMode.WorstCase the worst (Doom). An agent
// that is cornered asks with its own guess instead (SolveFrom, with
// PlaySettings.AtShare), from the game it is in.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public class SolverResult
    {
        public bool Ran;                 // false when the solver could not work on this level (see Problem)
        public string Problem = "";      // why it did not run
        public bool Survivable;          // a way to a win exists on which the hero stays alive
        public int Stat = -1;            // the stat the lose condition watches (HP), or -1
        public int StatLeft = -1;        // that stat's best value at the end of the way, or -1
        public int Steps = -1;           // steps of that way
        public List<int> Path = new List<int>();       // its tiles, start and end included
        public List<int> EndStats = new List<int>();   // the stats at the end of that way (for a run of levels);
                                                       // stats the solver does not follow keep their start values
    }

    public static class Solver
    {
        // The most relevant things the state can hold (one bit each).
        public const int MaxThings = 30;

        // A safety limit, so a strange game can never make the tool hang.
        public const int MaxStates = 3000000;

        static readonly int[] Dx = { 1, -1, 0, 0 };
        static readonly int[] Dy = { 0, 0, 1, -1 };

        // `startStats` are the stats at the start (null: the game's own start
        // values). A run of levels passes the stats left at the previous exit.
        // `seed` is the level's seed; only Seeded mode uses it, for the rolls.
        public static SolverResult Solve(GameDefinition game, Level level, IList<int> startStats, RandomMode mode,
                                         ulong seed = 0)
        {
            PlayState start = Rules.Start(game, level, seed);
            if (startStats != null)
                for (int i = 0; i < start.Stats.Count && i < startStats.Count; ++i) start.Stats[i] = startStats[i];
            return Search(game, level, start, new PlaySettings(mode));
        }

        // The same search from a game in progress: from the hero's tile in
        // `from`, with its stats, and with the things already taken gone. An
        // agent uses it with its own guess for random amounts
        // (PlaySettings.AtShare), so it never reads the numbers rolled for
        // the level. The way starts on the hero's tile.
        public static SolverResult SolveFrom(GameDefinition game, Level level, PlayState from, PlaySettings settings)
        {
            return Search(game, level, from.Clone(), settings);
        }

        static SolverResult Search(GameDefinition game, Level level, PlayState start, PlaySettings settings)
        {
            var result = new SolverResult();
            Dictionary<long, int> rolls = start.Rolls;
            result.Stat = MainStat(game, out bool higherIsBetter);
            if (start.Hero < 0)
            {
                result.Ran = true;
                result.Problem = "The map has no start for the hero.";
                result.EndStats = new List<int>(start.Stats);
                return result;
            }

            // Which stats matter, and which way is better for each of them.
            int statCount = game.Stats.Count;
            int[] direction = StatDirections(game);   // +1 higher is better, -1 lower is better, 2 must match, 0 ignored

            // The relevant things on this level get one bit each.
            int cells = level.Width * level.Height;
            var bit = new int[cells];
            int things = 0;
            for (int c = 0; c < cells; ++c)
            {
                bit[c] = -1;
                int t = level.Thing[c];
                if (t >= 0 && !game.Objects[t].Blocks && IsRelevant(game, t, direction)) bit[c] = things++;
            }
            if (things > MaxThings)
            {
                result.Problem = "The level has " + things + " objects that change the hero's state. The solver can follow " +
                                 MaxThings + ".";
                result.EndStats = new List<int>(start.Stats);
                return result;
            }

            // The search. Nodes are kept in lists, so the way can be read back.
            var nodeCell = new List<int>();
            var nodeMask = new List<int>();
            var nodeParent = new List<int>();
            var nodeSteps = new List<int>();
            var nodeDead = new List<bool>();
            var stats = new List<int>();   // statCount numbers per node
            var best = new Dictionary<long, List<int>>();   // state -> nodes that are not beaten

            int AddNode(int cell, int mask, int parent, int steps, int[] values)
            {
                int id = nodeCell.Count;
                nodeCell.Add(cell);
                nodeMask.Add(mask);
                nodeParent.Add(parent);
                nodeSteps.Add(steps);
                nodeDead.Add(false);
                stats.AddRange(values);
                return id;
            }

            // Keeps `values` for a state when no kept node is at least as good,
            // and marks the kept nodes it beats. Returns false when it is beaten.
            bool Keep(long key, int[] values, out List<int> list)
            {
                if (!best.TryGetValue(key, out list))
                {
                    list = new List<int>();
                    best[key] = list;
                    return true;
                }
                foreach (int other in list)
                    if (AtLeastAsGood(stats, other * statCount, values, direction)) return false;
                for (int i = list.Count - 1; i >= 0; --i)
                    if (AtLeastAsGood(values, stats, list[i] * statCount, direction))
                    {
                        nodeDead[list[i]] = true;
                        list.RemoveAt(i);
                    }
                return true;
            }

            // Things already taken (in a game in progress) start as gone.
            int startMask = 0;
            for (int c = 0; c < cells && c < start.Removed.Length; ++c)
                if (bit[c] >= 0 && start.Removed[c]) startMask |= 1 << bit[c];

            int[] first = start.Stats.ToArray();
            long Key(int cell, int mask) => (long)mask * cells + cell;
            Keep(Key(start.Hero, startMask), first, out List<int> firstList);
            firstList.Add(AddNode(start.Hero, startMask, -1, 0, first));

            int winner = -1;
            var queue = new Queue<int>();
            queue.Enqueue(0);
            var values = new int[statCount];
            while (queue.Count > 0)
            {
                int node = queue.Dequeue();
                if (nodeDead[node]) continue;
                if (nodeCell.Count > MaxStates)
                {
                    result.Problem = "The level is too large for the solver.";
                    result.EndStats = new List<int>(start.Stats);
                    return result;
                }
                int cell = nodeCell[node], mask = nodeMask[node];
                int x = cell % level.Width, y = cell / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int next = level.Cell(nx, ny);
                    if (!Checks.Walkable(game, level, next)) continue;

                    // Step in: ground behaviors first, then the thing's, like Rules.Step.
                    for (int s = 0; s < statCount; ++s) values[s] = stats[node * statCount + s];
                    int nextMask = mask;
                    bool thingGone = bit[next] >= 0 && (mask & (1 << bit[next])) != 0;
                    Apply(game, level.Ground[next], next, 0, values, direction, settings, rolls, ref thingGone);
                    if (!thingGone && level.Thing[next] >= 0)
                        Apply(game, level.Thing[next], next, 1, values, direction, settings, rolls, ref thingGone);
                    if (thingGone && bit[next] >= 0) nextMask |= 1 << bit[next];

                    // Then lose, then win.
                    if (AnyTrue(game, level, game.Goal.Lose, next, thingGone, values)) continue;
                    if (AnyTrue(game, level, game.Goal.Win, next, thingGone, values))
                    {
                        int end = AddNode(next, nextMask, node, nodeSteps[node] + 1, values);
                        if (winner < 0 || BetterEnd(stats, end, winner, statCount, result.Stat, higherIsBetter))
                            winner = end;
                        continue;
                    }

                    long key = Key(next, nextMask);
                    if (!Keep(key, values, out List<int> kept)) continue;
                    int id = AddNode(next, nextMask, node, nodeSteps[node] + 1, values);
                    kept.Add(id);
                    queue.Enqueue(id);
                }
            }

            result.Ran = true;
            if (winner < 0)
            {
                result.EndStats = new List<int>(start.Stats);
                return result;
            }
            result.Survivable = true;
            result.Steps = nodeSteps[winner];
            for (int n = winner; n >= 0; n = nodeParent[n]) result.Path.Add(nodeCell[n]);
            result.Path.Reverse();
            for (int s = 0; s < statCount; ++s) result.EndStats.Add(stats[winner * statCount + s]);
            if (result.Stat >= 0) result.StatLeft = result.EndStats[result.Stat];
            return result;
        }

        // The stat of the first lose condition that watches a stat (HP in
        // MiniDungeons), and whether more of it is better. -1 when no lose
        // condition watches a stat.
        public static int MainStat(GameDefinition game, out bool higherIsBetter)
        {
            higherIsBetter = true;
            foreach (var c in game.Goal.Lose)
            {
                if (c.Kind == ConditionKind.OnObject) continue;
                int i = game.StatIndex(c.Stat);
                if (i < 0) continue;
                higherIsBetter = c.Kind == ConditionKind.StatAtMost;
                return i;
            }
            return -1;
        }

        // ── Inside ──────────────────────────────────────────────────────────

        // Per stat: which way is better. A lose condition "at most" means
        // more is better; "at least" means less is better. A win condition
        // the other way round. A stat that is the upper limit of a followed
        // stat is better when higher. A stat pulled both ways must match.
        static int[] StatDirections(GameDefinition game)
        {
            var dir = new int[game.Stats.Count];
            void Want(int stat, int way)
            {
                if (stat < 0) return;
                if (dir[stat] == 0) dir[stat] = way;
                else if (dir[stat] != way) dir[stat] = 2;
            }
            foreach (var c in game.Goal.Lose)
                if (c.Kind != ConditionKind.OnObject)
                    Want(game.StatIndex(c.Stat), c.Kind == ConditionKind.StatAtMost ? +1 : -1);
            foreach (var c in game.Goal.Win)
                if (c.Kind != ConditionKind.OnObject)
                    Want(game.StatIndex(c.Stat), c.Kind == ConditionKind.StatAtLeast ? +1 : -1);
            // Upper limits of followed stats: a higher limit is never worse.
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < game.Stats.Count; ++i)
                {
                    if (dir[i] == 0) continue;
                    int max = game.StatIndex(game.Stats[i].MaxStat);
                    if (max >= 0 && dir[max] == 0)
                    {
                        dir[max] = +1;
                        changed = true;
                    }
                }
            }
            return dir;
        }

        // Does stepping on this object change a stat that matters?
        static bool IsRelevant(GameDefinition game, int obj, int[] direction)
        {
            foreach (var b in game.Objects[obj].Behaviors)
            {
                if (b.Trigger != Trigger.OnEnter) continue;
                foreach (var e in b.Effects)
                {
                    if (e.Kind != EffectKind.ChangeStat) continue;
                    int s = game.StatIndex(e.Stat);
                    if (s >= 0 && direction[s] != 0) return true;
                }
            }
            // An object a win or lose condition names, when it can disappear.
            foreach (var list in new[] { game.Goal.Win, game.Goal.Lose })
                foreach (var c in list)
                    if (c.Kind == ConditionKind.OnObject && game.ObjectIndex(c.Object) == obj && Removes(game, obj))
                        return true;
            return false;
        }

        static bool Removes(GameDefinition game, int obj)
        {
            foreach (var b in game.Objects[obj].Behaviors)
                foreach (var e in b.Effects)
                    if (e.Kind == EffectKind.Remove) return true;
            return false;
        }

        // The object's "on enter" effects on the stats that matter, like
        // Rules.RunBehaviors. Stats that do not matter (treasures) are left
        // alone. `gone` becomes true when the object removes the thing on the tile.
        static void Apply(GameDefinition game, int obj, int cell, int layer, int[] values, int[] direction,
                          PlaySettings settings, Dictionary<long, int> rolls, ref bool gone)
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
                        gone = true;
                        continue;
                    }
                    int stat = game.StatIndex(e.Stat);
                    Param p = game.FindParam(o.Id, e.Param);
                    if (stat < 0 || p == null || direction[stat] == 0) continue;
                    int amount = Rules.Amount(rolls, cell, layer, o, p, e.Sign, settings, null);
                    int max = game.StatIndex(game.Stats[stat].MaxStat);
                    int limit = max < 0 ? int.MaxValue : values[max];
                    values[stat] = Math.Min(values[stat] + e.Sign * amount, limit);
                }
            }
        }

        // Rules.ConditionTrue for a state of the search.
        static bool AnyTrue(GameDefinition game, Level level, List<Condition> conditions, int cell, bool thingGone,
                            int[] values)
        {
            foreach (var c in conditions)
            {
                switch (c.Kind)
                {
                    case ConditionKind.OnObject:
                    {
                        int obj = game.ObjectIndex(c.Object);
                        if (obj >= 0 && (level.Ground[cell] == obj || (level.Thing[cell] == obj && !thingGone)))
                            return true;
                        break;
                    }
                    case ConditionKind.StatAtMost:
                    {
                        int i = game.StatIndex(c.Stat);
                        if (i >= 0 && values[i] <= c.Value) return true;
                        break;
                    }
                    case ConditionKind.StatAtLeast:
                    {
                        int i = game.StatIndex(c.Stat);
                        if (i >= 0 && values[i] >= c.Value) return true;
                        break;
                    }
                }
            }
            return false;
        }

        // Is `a` (at offset ao) at least as good as `b` (at offset bo) in
        // every stat that matters?
        static bool AtLeastAsGood(List<int> a, int ao, int[] b, int[] direction)
        {
            for (int s = 0; s < direction.Length; ++s)
            {
                int x = a[ao + s], y = b[s];
                if (direction[s] == +1 && x < y) return false;
                if (direction[s] == -1 && x > y) return false;
                if (direction[s] == 2 && x != y) return false;
            }
            return true;
        }

        static bool AtLeastAsGood(int[] a, List<int> b, int bo, int[] direction)
        {
            for (int s = 0; s < direction.Length; ++s)
            {
                int x = a[s], y = b[bo + s];
                if (direction[s] == +1 && x < y) return false;
                if (direction[s] == -1 && x > y) return false;
                if (direction[s] == 2 && x != y) return false;
            }
            return true;
        }

        // Of two ways to a win, the one that leaves more of the main stat.
        // On a tie the earlier one stays; it is never longer.
        static bool BetterEnd(List<int> stats, int a, int b, int statCount, int main, bool higherIsBetter)
        {
            if (main < 0) return false;
            int x = stats[a * statCount + main], y = stats[b * statCount + main];
            return higherIsBetter ? x > y : x < y;
        }
    }
}
