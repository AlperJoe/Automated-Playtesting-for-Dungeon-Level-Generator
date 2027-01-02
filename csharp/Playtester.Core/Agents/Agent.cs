// The agent: plays a level in the designer's place, as one persona
// (Definition/Persona.cs). It plays with the same rules as the designer
// (Rules), so it plays the same game.
//
// What it knows. It sees the whole map, which things are gone and the hero's
// stats, like the player. It does not see the damage a monster will deal.
// When it tries a plan, it plays the plan on a copy of the game, and the copy
// counts damage the way its persona assumes (Persona.Risk: a share of the way
// from the best case to the worst case, PlaySettings.AtShare). That guess is
// worked out from the range and never reads the numbers rolled for the
// level; only the real game (RandomMode.Seeded) reads them. After a fight,
// the hero's HP tells it what the monster really did, as it tells the player.
//
// How it chooses. It picks a target, walks toward it, and picks again when it
// gets there or when anything on the map was taken on the way (a fight, a
// treasure, a potion). The candidates are the seven strategies of Holmgård
// et al. (2014), read from the definition instead of written for MiniDungeons:
//   - for each kind of Threat thing, the nearest one (the nearest monster);
//   - for every other kind of thing the hero can take, the nearest one by the
//     shortest way and the nearest one by the way with the fewest threats
//     (the nearest treasure and the nearest potion, each two ways);
//   - the win (the exit), by the shortest way and by the way with the fewest
//     threats.
// It tries each candidate on a copy: it walks there, then on to the win by
// the better of the two ways, and scores what happened with the persona's
// weights, the HP left at the win included. With Depth 2 it can also go to a second target before the win.
// It takes the candidate with the highest score. When two candidates score
// the same, its goal does not care which, so it takes the one where the hero
// loses less HP (no player takes damage for nothing, and a potion drunk later
// does not undo the damage), then the one that leaves the hero more HP, and
// then the one listed first. Holmgård et al. trained a network to choose between the strategies.
// This agent needs no training, because trying each one on a copy turns the
// weights into a choice directly.
//
// Cornered. When every candidate ends in the hero's death with the persona's
// guess, the agent asks the solver (Solver.SolveFrom) for a way from where it
// stands to the win that it survives with the same guess, and walks that way
// to the next thing on it; then it chooses again. A careful player who sees
// no safe plan looks for any way out first. Only when no such way exists
// does it hope: it counts the damage one step better (the middle, then the
// best case) and takes the best plan with that luck. Looking further ahead
// everywhere would find these ways too, but costs about three times the time
// on every choice; the solver is asked only in the rare cornered choices.
//
// Wasted things. While the hero's HP is full, a potion heals nothing, but
// stepping on it still uses it up. So a thing that would change nothing now
// (every stat it raises is at its upper limit) is no target, and the agent's
// ways go around it when such a way exists; when the thing is on every way,
// the way goes over it. Around monsters comes first: the safest way has the
// fewest monsters, then the fewest wasted things, then the fewest steps.
//
// Keeping away. A persona with a NearThreat weight below 0 dislikes walking
// beside a monster, like a player who fears them: each such step costs it
// that weight. Its safest way then also passes beside as few monsters as it
// can, after having the fewest monsters on it.
//
// It has no randomness of its own, so the same level and seed always give the
// same game.
//
// A PathPilot walks a way given as tiles instead, for example the Scout's way,
// so the tool can show that way as a game too. Both are pilots (IPilot):
// something that gives the hero's next move.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // What an agent did in one game.
    public class Playtrace
    {
        public string Persona = "";
        public List<Dir> Moves = new List<Dir>();
        public List<int> Path = new List<int>();            // the hero's tiles, the start included
        public PlayResult Result = PlayResult.Playing;
        public string EndText = "";                         // the condition that ended the game, in words
        public List<int> Stats = new List<int>();           // the stats at the end
        public int[] Taken = new int[0];                    // per object index: how many the hero took
        public double Score;                                // the persona's score for this game
        public int Decisions;                               // how many times it chose a target
        public int Cornered;                                // how many of those choices were cornered (see Agent)
        public bool Stuck;                                  // it found nothing to go to before the game ended

        public int Steps => Moves.Count;

        // How many of this object the hero took, for example monsters killed.
        public int TakenOf(GameDefinition game, string objectId)
        {
            int i = game.ObjectIndex(objectId);
            return i >= 0 && i < Taken.Length ? Taken[i] : 0;
        }
    }

    // Something that chooses the hero's moves: an agent, or a fixed way.
    public interface IPilot
    {
        // The next move in the game `state` on `level`, or null when there is
        // none. It does not change the state: the caller plays the move.
        Dir? NextMove(Level level, PlayState state);

        // Forgets what it did, for a new game.
        void Reset();
    }

    public class Agent : IPilot
    {
        const double Tie = 1e-9;   // scores closer than this count as equal

        public GameDefinition Game { get; }
        public Persona Persona { get; }

        // How many times it chose a target since it started or was reset,
        // and how many of those times it was cornered.
        public int Decisions { get; private set; }
        public int Cornered { get; private set; }

        // How a copy counts damage: the persona's risk first, then, for a
        // hero with no way to survive, each more hopeful one.
        readonly List<PlaySettings> hopes = new List<PlaySettings>();
        readonly double[] takeWeight;       // per object index
        readonly bool[] threat;             // per object index: a Threat thing
        readonly bool[] target;             // per object index: a thing worth going to
        readonly List<int>[] raises;        // per object index: the stats it only raises, each with an upper
                                            // limit (a potion: HP), or null when it can never be wasted
        readonly List<int> winObjects = new List<int>();
        readonly int hpStat = -1;           // the stat a lose condition watches (HP), or -1

        // The plan: the tiles still to walk, and the map as it was when the
        // plan was made (the level, and how many things were taken).
        Level planLevel;
        readonly List<int> plan = new List<int>();
        int planNext;
        int planTaken = -1;
        int expectedHero = -1;

        public Agent(GameDefinition game, Persona persona)
        {
            Game = game;
            Persona = persona;
            // The persona's own guess, then the middle and the best case when
            // they are more hopeful. Seeded would read the numbers rolled for
            // the level, so it is never used here.
            hopes.Add(PlaySettings.AtShare(persona.Risk));
            if (persona.Risk > 0.5) hopes.Add(new PlaySettings(RandomMode.Fixed));
            if (persona.Risk > 0) hopes.Add(new PlaySettings(RandomMode.BestCase));

            foreach (Condition c in game.Goal.Lose)
                if (c.Kind == ConditionKind.StatAtMost && hpStat < 0) hpStat = game.StatIndex(c.Stat);
            foreach (Condition c in game.Goal.Win)
            {
                if (c.Kind != ConditionKind.OnObject) continue;
                int o = game.ObjectIndex(c.Object);
                if (o >= 0 && !winObjects.Contains(o)) winObjects.Add(o);
            }
            int n = game.Objects.Count;
            takeWeight = new double[n];
            threat = new bool[n];
            target = new bool[n];
            raises = new List<int>[n];
            for (int i = 0; i < n; ++i)
            {
                ObjectDef o = game.Objects[i];
                takeWeight[i] = persona.WeightOf(o.Id);
                threat[i] = o.Category == Category.Threat;
                target[i] = o.Layer == Layer.Thing && !o.HeroStart && !o.Blocks && !winObjects.Contains(i) &&
                            DoesSomething(o);
                if (target[i] && !threat[i]) raises[i] = OnlyRaises(game, o);
            }
        }

        // The stats `o` raises when it is taken, when that is all it does and
        // each of them has an upper limit (a potion raises HP up to Max HP);
        // otherwise null, because taking it always changes something.
        static List<int> OnlyRaises(GameDefinition game, ObjectDef o)
        {
            var stats = new List<int>();
            foreach (Behavior b in o.Behaviors)
            {
                if (b.Trigger != Trigger.OnEnter) continue;
                foreach (Effect e in b.Effects)
                {
                    if (e.Kind != EffectKind.ChangeStat) continue;
                    int stat = game.StatIndex(e.Stat);
                    if (e.Sign < 0 || stat < 0 || game.StatIndex(game.Stats[stat].MaxStat) < 0) return null;
                    stats.Add(stat);
                }
            }
            return stats.Count > 0 ? stats : null;
        }

        // Per object index: taking it in `s` would change nothing, because
        // every stat it raises is at its upper limit (a potion at full HP).
        bool[] WastedNow(PlayState s)
        {
            var wasted = new bool[raises.Length];
            for (int i = 0; i < raises.Length; ++i)
                if (raises[i] != null) wasted[i] = Full(s, raises[i]);
            return wasted;
        }

        // Every stat in `stats` is at its upper limit in `s`.
        bool Full(PlayState s, List<int> stats)
        {
            foreach (int stat in stats)
            {
                int max = Game.StatIndex(Game.Stats[stat].MaxStat);
                if (s.Stats[stat] < s.Stats[max]) return false;
            }
            return true;
        }

        // Forgets the plan, for a new game.
        public void Reset()
        {
            planLevel = null;
            cacheLevel = null;   // the ways are found again, in case the level changed between games
            plan.Clear();
            planNext = 0;
            planTaken = -1;
            expectedHero = -1;
            Decisions = 0;
            Cornered = 0;
        }

        // The next move in the game `state` on `level`, or null when the game
        // is over or there is nothing to go to. It does not change the state:
        // the caller plays the move, with the real rules.
        public Dir? NextMove(Level level, PlayState state)
        {
            if (state.Result != PlayResult.Playing || state.Hero < 0) return null;
            int taken = CountTaken(state);
            if (level != planLevel || taken != planTaken || state.Hero != expectedHero || planNext >= plan.Count)
                Choose(level, state, taken);
            if (planNext >= plan.Count) return null;
            int next = plan[planNext++];
            expectedHero = next;
            return DirTo(level, state.Hero, next);
        }

        // ── Choosing a target ───────────────────────────────────────────────

        // A plan's score, whether the plan ends in the hero's death, the HP
        // the hero loses on the way (potions do not count against it), and
        // the hero's HP at its end (the stat the lose condition watches).
        struct Outcome
        {
            public double Score;
            public bool Dies;
            public int Lost;
            public int Hp;
        }

        // A higher score wins; on the same score, less HP lost wins, and then
        // more HP left.
        static bool Better(Outcome a, Outcome b)
        {
            if (a.Score > b.Score + Tie) return true;
            if (a.Score < b.Score - Tie) return false;
            if (a.Lost != b.Lost) return a.Lost < b.Lost;
            return a.Hp > b.Hp;
        }

        // Tries every candidate with the persona's damage and takes the one
        // with the highest score. When every candidate ends in death, the
        // hero is cornered: it walks the solver's way out when there is one
        // it survives with the same damage (WayOut). Otherwise it hopes, and
        // counts the damage one step better (the middle, then the best
        // case), until some way can be survived with luck.
        void Choose(Level level, PlayState state, int taken)
        {
            ++Decisions;
            planLevel = level;
            planTaken = taken;
            plan.Clear();
            planNext = 0;
            expectedHero = state.Hero;

            List<int> chosen = null;
            for (int h = 0; h < hopes.Count; ++h)
            {
                PlaySettings settings = hopes[h];
                List<int> best = null;
                Outcome bestOutcome = default;
                bool allDie = true;
                foreach (List<int> way in Candidates(level, state, true))
                {
                    Outcome o = Try(level, state, way, Persona.Depth, settings);
                    allDie &= o.Dies;
                    if (best == null || Better(o, bestOutcome))
                    {
                        best = way;
                        bestOutcome = o;
                    }
                }
                chosen = best;
                if (!allDie) break;
                if (h == 0)
                {
                    ++Cornered;
                    List<int> way = WayOut(level, state, settings);
                    if (way != null)
                    {
                        chosen = way;
                        break;
                    }
                }
            }
            if (chosen != null) plan.AddRange(chosen);
        }

        // The solver's way from the hero to the win, with the damage counted
        // by `settings` (the persona's guess, never the rolled numbers), up to
        // and including the first thing on it worth going to; the agent
        // chooses again there. Null when no way can be survived that way.
        List<int> WayOut(Level level, PlayState state, PlaySettings settings)
        {
            SolverResult r = Solver.SolveFrom(Game, level, state, settings);
            if (!r.Ran || !r.Survivable || r.Path.Count < 2) return null;
            var way = new List<int>();
            for (int k = 1; k < r.Path.Count; ++k)
            {
                int cell = r.Path[k];
                way.Add(cell);
                int t = level.Thing[cell];
                if (t >= 0 && !state.Removed[cell] && target[t]) break;
            }
            return way;
        }

        // Walks `way` on a copy of `from`, then adds the best that can follow
        // with `depth` targets of planning.
        Outcome Try(Level level, PlayState from, List<int> way, int depth, PlaySettings settings)
        {
            PlayState s = from.Clone();
            Outcome o = Walk(level, s, way, settings);
            if (s.Result != PlayResult.Playing) return o;
            Outcome next = Follow(level, s, depth - 1, settings);
            return new Outcome { Score = o.Score + next.Score, Dies = next.Dies, Lost = o.Lost + next.Lost, Hp = next.Hp };
        }

        // The best that can follow from `s`: the way to the win, or, with
        // depth left, another target first. Nothing to go to scores 0.
        Outcome Follow(Level level, PlayState s, int depth, PlaySettings settings)
        {
            Outcome best = new Outcome { Hp = HpOf(s) };
            bool any = false;
            foreach (List<int> way in Candidates(level, s, depth > 0))
            {
                Outcome o = Try(level, s, way, depth, settings);
                if (!any || Better(o, best))
                {
                    best = o;
                    any = true;
                }
            }
            return best;
        }

        // Walks `way` in `s`, counting damage with `settings`, and scores each
        // step with the persona's weights. Stops when the game ends.
        Outcome Walk(Level level, PlayState s, List<int> way, PlaySettings settings)
        {
            double score = 0;
            int lost = 0;
            foreach (int cell in way)
            {
                Dir? d = DirTo(level, s.Hero, cell);
                if (d == null) break;
                int thing = level.Thing[cell];
                bool there = thing >= 0 && !s.Removed[cell];
                int hpBefore = HpOf(s);
                Rules.StepQuiet(Game, level, s, d.Value, settings);
                if (HpOf(s) < hpBefore) lost += hpBefore - HpOf(s);
                score += Persona.Step;
                if (Persona.NearThreat != 0 && BesideThreat(level, s, cell)) score += Persona.NearThreat;
                if (there && s.Removed[cell]) score += takeWeight[thing];
                if (s.Result == PlayResult.Lost)
                    return new Outcome { Score = score + Persona.Death, Dies = true, Lost = lost, Hp = HpOf(s) };
                if (s.Result == PlayResult.Won)
                    return new Outcome { Score = score + Persona.Win + Persona.HpLeft * HpOf(s), Lost = lost, Hp = HpOf(s) };
            }
            return new Outcome { Score = score, Lost = lost, Hp = HpOf(s) };
        }

        // True when a side of `cell` touches a threat that is still there.
        bool BesideThreat(Level level, PlayState s, int cell) => BesideThreat(level, s, cell, threat);

        // The same, with `threat` marking the objects that are threats.
        internal static bool BesideThreat(Level level, PlayState s, int cell, bool[] threat)
        {
            int x = cell % level.Width, y = cell / level.Width;
            for (int k = 0; k < 4; ++k)
            {
                int nx = x + Dx[k], ny = y + Dy[k];
                if (!level.Inside(nx, ny)) continue;
                int nb = level.Cell(nx, ny);
                int t = level.Thing[nb];
                if (t >= 0 && !s.Removed[nb] && threat[t]) return true;
            }
            return false;
        }

        // Per tile: a side touches a threat that is still there. Null for a
        // persona that does not mind walking beside monsters.
        bool[] BesideThreats(Level level, PlayState s)
        {
            if (Persona.NearThreat == 0) return null;
            var beside = new bool[level.Ground.Length];
            for (int cell = 0; cell < beside.Length; ++cell) beside[cell] = BesideThreat(level, s, cell);
            return beside;
        }

        // The stat the lose condition watches (HP), or 0 when there is none.
        internal int HpOf(PlayState s) => hpStat >= 0 && hpStat < s.Stats.Count ? s.Stats[hpStat] : 0;

        // Candidates looked up before, by what they depend on: the hero's
        // tile, which things are gone, which kinds would be wasted now, and
        // whether things are asked for. The plans of one game meet the same
        // state many times, and the ways never change for the same state.
        Level cacheLevel;
        int[] thingCells;
        readonly Dictionary<(int, ulong, ulong, bool), List<List<int>>> cache = new Dictionary<(int, ulong, ulong, bool), List<List<int>>>();

        // The ways to the candidates, in a fixed order: for each kind of
        // thing, in the definition's order, the nearest one, and for kinds
        // that are not threats also the nearest one by the way with the fewest
        // threats; then the win by the shortest and by the safest way. A kind
        // that would be wasted now (a potion at full HP) is left out. A way
        // is the list of tiles to walk, without the hero's own tile. The same
        // way is listed once. Without `things`, only the ways to the win.
        List<List<int>> Candidates(Level level, PlayState s, bool things)
        {
            if (level != cacheLevel)
            {
                cacheLevel = level;
                cache.Clear();
                var cells = new List<int>();
                for (int c = 0; c < level.Thing.Length; ++c)
                    if (level.Thing[c] >= 0) cells.Add(c);
                thingCells = cells.Count <= 64 && Game.Objects.Count <= 64 ? cells.ToArray() : null;
            }
            if (thingCells == null) return FindCandidates(level, s, things);
            ulong gone = 0, waste = 0;
            for (int i = 0; i < thingCells.Length; ++i)
                if (s.Removed[thingCells[i]]) gone |= 1UL << i;
            for (int i = 0; i < raises.Length; ++i)
                if (raises[i] != null && Full(s, raises[i])) waste |= 1UL << i;
            var key = (s.Hero, gone, waste, things);
            if (!cache.TryGetValue(key, out List<List<int>> ways))
            {
                ways = FindCandidates(level, s, things);
                cache[key] = ways;
            }
            return ways;
        }

        List<List<int>> FindCandidates(Level level, PlayState s, bool things)
        {
            var ways = new List<List<int>>();
            int n = level.Ground.Length;
            var shortParent = new int[n];
            var safeParent = new int[n];
            bool[] wasted = WastedNow(s);
            bool[] beside = BesideThreats(level, s);
            int[] shortest = Search(level, s, false, wasted, null, shortParent);
            int[] safest = Search(level, s, true, wasted, beside, safeParent);
            if (things)
                for (int obj = 0; obj < Game.Objects.Count; ++obj)
                {
                    if (!target[obj] || wasted[obj]) continue;
                    AddWay(ways, Nearest(level, s, obj, shortest), s.Hero, shortParent);
                    if (!threat[obj]) AddWay(ways, Nearest(level, s, obj, safest), s.Hero, safeParent);
                }
            AddWay(ways, NearestWin(level, shortest), s.Hero, shortParent);
            AddWay(ways, NearestWin(level, safest), s.Hero, safeParent);
            return ways;
        }

        // The tile of the nearest thing of kind `obj` that is still there, by
        // `cost`, or -1. On a tie, the first tile in the map's order.
        int Nearest(Level level, PlayState s, int obj, int[] cost)
        {
            int best = -1;
            for (int i = 0; i < level.Thing.Length; ++i)
            {
                if (level.Thing[i] != obj || s.Removed[i] || i == s.Hero || cost[i] == int.MaxValue) continue;
                if (best < 0 || cost[i] < cost[best]) best = i;
            }
            return best;
        }

        int NearestWin(Level level, int[] cost)
        {
            int best = -1;
            for (int i = 0; i < level.Ground.Length; ++i)
            {
                if (cost[i] == int.MaxValue || cost[i] == 0) continue;
                if (!winObjects.Contains(level.Ground[i]) && !winObjects.Contains(level.Thing[i])) continue;
                if (best < 0 || cost[i] < cost[best]) best = i;
            }
            return best;
        }

        static void AddWay(List<List<int>> ways, int to, int from, int[] parent)
        {
            if (to < 0) return;
            var way = new List<int>();
            for (int c = to; c != from && c >= 0; c = parent[c]) way.Add(c);
            way.Reverse();
            foreach (List<int> w in ways)
                if (Same(w, way)) return;
            ways.Add(way);
        }

        static bool Same(List<int> a, List<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; ++i)
                if (a[i] != b[i]) return false;
            return true;
        }

        // The cost of reaching every tile from the hero, with the things that
        // are gone left out; int.MaxValue where the hero cannot go. Each step
        // costs 1. Stepping on a thing that would be wasted now (`wasted`: a
        // potion at full HP) costs more than any way's steps, so a way around it wins
        // when there is one. A step on a tile beside a threat (`beside`, for a
        // persona that keeps away; null otherwise) costs the same. With
        // `safe`, stepping on a threat that is still there costs more than all
        // of those together, so the way with the fewest threats wins, then the
        // one with the fewest wasted things and steps beside threats, and then
        // the shortest of those.
        int[] Search(Level level, PlayState s, bool safe, bool[] wasted, bool[] beside, int[] parent)
        {
            int n = level.Ground.Length;
            int far = n + 1;                // more than the steps of any way
            int farther = 2 * far * far;    // more than all wasted things and steps beside threats on a way
            var cost = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; ++i)
            {
                cost[i] = int.MaxValue;
                parent[i] = -1;
            }
            cost[s.Hero] = 0;
            // Dijkstra's search. Each round takes the cheapest open tile, and
            // on equal cost the first in the map's order. A heap of (cost,
            // tile) finds it; an entry whose tile got cheaper later is
            // skipped. This takes the tiles in exactly the order of looking
            // through every tile each round, which the agent did before
            // 2 January and which took most of its time.
            heapCount = 0;
            Push((long)cost[s.Hero] * n + s.Hero);
            while (heapCount > 0)
            {
                int c = (int)(Pop() % n);
                if (done[c]) continue;
                done[c] = true;
                // The game ends on a win tile, so no way goes on through one.
                if (c != s.Hero && IsWin(level, c)) continue;
                int x = c % level.Width, y = c / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int nb = level.Cell(nx, ny);
                    if (done[nb] || !Open(level, s, nb)) continue;
                    int step = 1;
                    int t = level.Thing[nb];
                    if (t >= 0 && !s.Removed[nb])
                    {
                        if (safe && threat[t]) step += farther;
                        if (wasted[t]) step += far;
                    }
                    if (beside != null && beside[nb]) step += far;
                    if (cost[c] + step >= cost[nb]) continue;
                    cost[nb] = cost[c] + step;
                    parent[nb] = c;
                    Push((long)cost[nb] * n + nb);
                }
            }
            return cost;
        }

        // The heap of Search: (cost × tiles + tile), the smallest on top.
        long[] heap = new long[256];
        int heapCount;

        void Push(long key)
        {
            if (heapCount == heap.Length) Array.Resize(ref heap, heap.Length * 2);
            int i = heapCount++;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (heap[up] <= key) break;
                heap[i] = heap[up];
                i = up;
            }
            heap[i] = key;
        }

        long Pop()
        {
            long top = heap[0], last = heap[--heapCount];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= heapCount) break;
                if (child + 1 < heapCount && heap[child + 1] < heap[child]) ++child;
                if (heap[child] >= last) break;
                heap[i] = heap[child];
                i = child;
            }
            if (heapCount > 0) heap[i] = last;
            return top;
        }

        bool IsWin(Level level, int cell) => winObjects.Contains(level.Ground[cell]) || winObjects.Contains(level.Thing[cell]);

        // Can the hero stand on this tile now? Like Rules.CanMove: things that
        // are gone do not block.
        bool Open(Level level, PlayState s, int cell)
        {
            int g = level.Ground[cell];
            if (g < 0 || Game.Objects[g].Blocks) return false;
            int t = level.Thing[cell];
            return t < 0 || s.Removed[cell] || !Game.Objects[t].Blocks;
        }

        // ── Small helpers ───────────────────────────────────────────────────

        static readonly int[] Dx = { 1, -1, 0, 0 };
        static readonly int[] Dy = { 0, 0, 1, -1 };

        static bool DoesSomething(ObjectDef o)
        {
            foreach (Behavior b in o.Behaviors)
                if (b.Trigger == Trigger.OnEnter && b.Effects.Count > 0) return true;
            return false;
        }

        static int CountTaken(PlayState s)
        {
            int count = 0;
            foreach (bool r in s.Removed)
                if (r) ++count;
            return count;
        }

        // The move from one tile to the tile next to it, or null.
        public static Dir? DirTo(Level level, int from, int to)
        {
            if (from < 0 || to < 0) return null;
            int fx = from % level.Width, fy = from / level.Width;
            int tx = to % level.Width, ty = to / level.Width;
            if (tx == fx + 1 && ty == fy) return Dir.Right;
            if (tx == fx - 1 && ty == fy) return Dir.Left;
            if (tx == fx && ty == fy + 1) return Dir.Down;
            if (tx == fx && ty == fy - 1) return Dir.Up;
            return null;
        }

        // The tile a move leads to, or -1 off the map.
        public static int Neighbor(Level level, int cell, Dir d)
        {
            int x = cell % level.Width, y = cell / level.Width;
            switch (d)
            {
                case Dir.Up: --y; break;
                case Dir.Down: ++y; break;
                case Dir.Left: --x; break;
                case Dir.Right: ++x; break;
            }
            return level.Inside(x, y) ? level.Cell(x, y) : -1;
        }
    }

    // Walks a way given as tiles, start included, one tile a move: for
    // example the Scout's way (SolverResult.Path), so it can be watched like
    // an agent's game. It finds the hero on the way, so a game that starts
    // again starts the way again.
    public class PathPilot : IPilot
    {
        readonly List<int> path;
        int at;   // where on the way the hero should be

        public PathPilot(IList<int> path)
        {
            this.path = new List<int>(path);
        }

        public void Reset()
        {
            at = 0;
        }

        public Dir? NextMove(Level level, PlayState state)
        {
            if (state.Result != PlayResult.Playing || state.Hero < 0) return null;
            int here = -1;
            for (int k = at; k < path.Count; ++k)
                if (path[k] == state.Hero)
                {
                    here = k;
                    break;
                }
            if (here < 0 || here + 1 >= path.Count) return null;
            at = here + 1;
            return Agent.DirTo(level, state.Hero, path[here + 1]);
        }
    }

    public static class Agents
    {
        // One game of `level`, played by an agent as `persona`. The monsters'
        // damage is rolled from `seed`, like the real game, and the agent
        // learns it only in the fight. With another `damage`, every monster
        // hits the best case, the middle or the worst case instead, the way
        // the tool's damage buttons count it; the agent still does not know
        // the number before the fight.
        public static Playtrace Play(GameDefinition game, Level level, ulong seed, Persona persona, int turnLimit = 1000,
                                     RandomMode damage = RandomMode.Seeded)
        {
            var agent = new Agent(game, persona);
            Playtrace trace = Run(game, level, seed, agent, persona, new PlaySettings(damage, turnLimit));
            trace.Decisions = agent.Decisions;
            trace.Cornered = agent.Cornered;
            return trace;
        }

        // The game of walking `path` (for example the Scout's way) with the
        // damage counted as `damage`. It has no persona, so its score is 0.
        public static Playtrace Replay(GameDefinition game, Level level, ulong seed, IList<int> path,
                                       RandomMode damage = RandomMode.Seeded, int turnLimit = 1000)
        {
            return Run(game, level, seed, new PathPilot(path), null, new PlaySettings(damage, turnLimit));
        }

        static Playtrace Run(GameDefinition game, Level level, ulong seed, IPilot pilot, Persona persona, PlaySettings real)
        {
            var trace = new Playtrace { Persona = persona != null ? persona.Id : "", Taken = new int[game.Objects.Count] };
            int hpStat = -1;
            foreach (Condition c in game.Goal.Lose)
                if (c.Kind == ConditionKind.StatAtMost && hpStat < 0) hpStat = game.StatIndex(c.Stat);
            // A persona that keeps away pays for each step beside a monster
            // in the game's score too, as it does when it plans.
            bool[] threats = null;
            if (persona != null && persona.NearThreat != 0)
            {
                threats = new bool[game.Objects.Count];
                for (int i = 0; i < threats.Length; ++i) threats[i] = game.Objects[i].Category == Category.Threat;
            }
            PlayState s = Rules.Start(game, level, seed);
            trace.Path.Add(s.Hero);
            while (s.Result == PlayResult.Playing)
            {
                Dir? d = pilot.NextMove(level, s);
                if (d == null)
                {
                    trace.Stuck = true;
                    break;
                }
                int cell = Agent.Neighbor(level, s.Hero, d.Value);
                int thing = cell >= 0 ? level.Thing[cell] : -1;
                bool there = thing >= 0 && !s.Removed[cell];
                List<PlayEvent> events = Rules.Step(game, level, s, d.Value, real);
                if (events.Count == 0 && s.Hero != cell) break;   // the move could not be made
                trace.Moves.Add(d.Value);
                trace.Path.Add(s.Hero);
                if (persona != null) trace.Score += persona.Step;
                if (threats != null && Agent.BesideThreat(level, s, cell, threats)) trace.Score += persona.NearThreat;
                if (there && s.Removed[cell])
                {
                    ++trace.Taken[thing];
                    if (persona != null) trace.Score += persona.WeightOf(game.Objects[thing].Id);
                }
                foreach (PlayEvent e in events)
                    if (e.Stat < 0) trace.EndText = e.Text;
            }
            trace.Result = s.Result;
            if (persona != null)
            {
                int hp = hpStat >= 0 && hpStat < s.Stats.Count ? s.Stats[hpStat] : 0;
                if (s.Result == PlayResult.Lost) trace.Score += persona.Death;
                if (s.Result == PlayResult.Won) trace.Score += persona.Win + persona.HpLeft * hp;
            }
            trace.Stats = new List<int>(s.Stats);
            return trace;
        }
    }
}
