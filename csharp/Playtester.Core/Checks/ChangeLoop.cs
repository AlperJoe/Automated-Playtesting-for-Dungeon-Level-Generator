// Part 4, the guided change loop (decided on 2 January). When none of the
// tried levels fits the player on the square (SquareGoal), the loop changes
// the closest of them step by step. Each change is read from the games of the
// player and its counterparts: the things behind the price that lies
// furthest from its range. A change is kept when the level still keeps every
// rule without agents and its score (SquareGoal.Score) does not rise, so the
// player's results lead every change. The generator itself never changes.
//
// Three stages, and the level gets the label of the stage that made it fit:
//   1. Generated: generate and test, as GenerationLoop does, up to the try
//      limit. The valid level with the lowest score is where stage 2 starts.
//   2. Positions: one thing moves at a time, to a tile chosen from the games.
//      A monster keeps its damage when it moves (Level.Amounts). When no
//      change helps, the stage starts once more from the next closest level.
//   3. Damage: only when a price paid in HP is still out of range. The steps
//      a player adds hardly change with damage (measured on 2 January: 13% of
//      the spread of the hunter's steps added for treasure changes with the
//      damage roll alone on the same map, against 86% of the killer's HP at
//      the exit). Only a monster that the player fought and its counterpart
//      did not changes, by 1 at a time and inside its range (5 to 14), so the
//      change still comes from the player's own game.
// After every change the players play the level again, because a player
// sees its HP after a fight and can choose differently from then on.
//
// Research data stays apart: the development levels, the ranges and the point
// table are measured on generated levels with their rolled damage, and every
// level the loop returns carries its label, its changes and the final check
// below, so a study can count the four labels apart.
//
// The final check plays the level's map again with other damage rolls and
// counts on how many of them the player still fits. It shows whether the fit
// comes from the map or from the damages.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace Playtester.Core
{
    public enum FitLabel
    {
        Generated,   // a tried level fitted as it came from the generator
        Positions,   // it fitted after things were moved
        Damage,      // it fitted after damage was changed as well
        NoFit,       // no level fitted; the closest one is shown
    }

    public enum ChangeKind
    {
        Move,
        Damage,
    }

    // One change the loop kept.
    public class LevelChange
    {
        public ChangeKind Kind;
        public int Object = -1;              // the object's index in the game
        public int From = -1, To = -1;       // Move: the tiles; Damage: both the monster's tile
        public int DamageFrom, DamageTo;     // Damage only
        public string Price = "";            // the id of the deciding price it was made for
        public string Reason = "";           // what the games showed, in words
        public double ScoreAfter;            // the level's score once the change was made
    }

    // What the loop did for one level.
    public class ChangeReport
    {
        public FitLabel Label = FitLabel.NoFit;
        public ulong StartSeed;                  // the number that made the level the changes start from
        public double StartScore, EndScore;      // SquareGoal.Score before and after the changes
        public List<LevelChange> Changes = new List<LevelChange>();
        public int DamageTotal;                  // all damage changes added up, each as a positive number
        public int Candidates;                   // changes tried
        public int Games;                        // games played to judge them
        public int Restarts;                     // starts from the next closest level
        public double Seconds;
        public int OtherRolls, OtherRollsFit;    // the final check: other damage rolls on the same map, and how many fit

        public int Moves => Changes.Count(c => c.Kind == ChangeKind.Move);
        public int DamageChanges => Changes.Count(c => c.Kind == ChangeKind.Damage);
    }

    public static class ChangeLoop
    {
        // Changes tried in the positions stage, restart included, and in the
        // damage stage. A game takes about 9 ms, so a search takes seconds.
        public const int PositionBudget = 200;
        public const int DamageBudget = 100;

        // Tiles tried for each thing, nearest first, and changes per round.
        public const int TilesPerThing = 6;
        public const int ThingsPerRule = 4;
        public const int CandidatesPerRound = 40;

        // Kept changes in a row that leave the score where it was end a stage.
        public const int Stall = 12;

        // The final check: other damage rolls on the same map.
        public const int OtherRolls = 10;
        public const ulong OtherRollStep = 7919;

        // A new level for the player on the square: generate and test, then
        // the loop when no tried level fits. Without a point on the square it
        // is GenerationLoop.GenerateUntilPass, and Loop stays null. `progress`,
        // when given, is told what is happening and how far along (0 to 1),
        // so the tool can show a bar during a long search.
        public static GenerationReport Generate(GameDefinition game, ILevelSource source, ulong seed,
                                                Action<string, float> progress = null)
        {
            var clock = Stopwatch.StartNew();
            List<double> handles = SquareGoal.Picked(game);
            Check square = SquareGoal.CheckOf(game);
            bool on = handles != null && square != null && game.Square?.Table?.At(handles) != null &&
                      SquareGoal.Deciding(game.Square, handles).Count > 0;
            var starts = new List<Start>();
            Action<Level, ulong, List<CheckResult>> seen = null;
            int tries = Math.Max(1, game.Generator.TryLimit.Value), tried = 0;
            if (on)
                seen = (level, s, results) =>
                {
                    ++tried;
                    progress?.Invoke("Trying level " + tried + " of " + tries + ".", 0.5f * tried / tries);
                    if (!RulesPassed(game, results)) return;
                    CheckResult r = results.Find(x => x.Id == square.Id);
                    if (r == null || !r.Ran || r.Square.Count == 0) return;
                    starts.Add(new Start { Level = level, Seed = s, Score = SquareGoal.Score(game.Square, handles, r.Square[0]), Order = starts.Count });
                };
            GenerationReport report = GenerationLoop.GenerateUntilPass(game, source, seed, seen);
            if (!on) return report;

            var loop = new ChangeReport();
            report.Loop = loop;
            if (report.Passed)
            {
                loop.Label = FitLabel.Generated;
                loop.StartSeed = report.Seed;
            }
            else if (starts.Count > 0)
            {
                Search(game, handles, starts, report, loop, progress);
            }
            if (loop.Label != FitLabel.NoFit) CountOtherRolls(game, square, report.Level, report.Seed, loop);
            loop.Seconds = clock.Elapsed.TotalSeconds;
            return report;
        }

        class Start
        {
            public Level Level;
            public ulong Seed;
            public double Score;
            public int Order;
        }

        // A level during the search, with the games it was judged by.
        class State
        {
            public Level Level;
            public ulong Seed;
            public SquareReading Reading;
            public List<LevelChange> Changes = new List<LevelChange>();
            public double Score => Reading.Score;
        }

        // One change to try.
        class Candidate
        {
            public Action<Level> Apply;
            public LevelChange Change;
        }

        static void Search(GameDefinition game, List<double> handles, List<Start> starts, GenerationReport report, ChangeReport loop,
                           Action<string, float> progress)
        {
            List<Start> ordered = starts.OrderBy(s => s.Score).ThenBy(s => s.Order).ToList();
            var search = new Searcher(game, handles, loop, progress);
            State best = null;
            int budget = PositionBudget;
            for (int k = 0; k < Math.Min(2, ordered.Count) && budget > 0; ++k)
            {
                State s = search.Begin(ordered[k].Level, ordered[k].Seed);
                if (k == 0)
                {
                    loop.StartSeed = s.Seed;
                    loop.StartScore = s.Score;
                }
                else
                {
                    ++loop.Restarts;
                }
                int before = loop.Candidates;
                s = search.Improve(s, false, budget);
                budget -= loop.Candidates - before;
                if (best == null || s.Score < best.Score) best = s;
                if (best.Score <= 0) break;
            }
            if (best.Score > 0 && search.HpPriceOut(best)) best = search.Improve(best, true, DamageBudget);

            loop.Changes = best.Changes;
            loop.DamageTotal = best.Changes.Where(c => c.Kind == ChangeKind.Damage).Sum(c => Math.Abs(c.DamageTo - c.DamageFrom));
            loop.EndScore = best.Score;
            report.Level = best.Level;
            report.Seed = best.Seed;
            report.Results = Checks.RunChecks(game, best.Level, best.Seed);
            report.Passed = Checks.AllPassed(report.Results);
            loop.Label = !report.Passed ? FitLabel.NoFit : loop.DamageChanges > 0 ? FitLabel.Damage : FitLabel.Positions;
        }

        // The final check: the same map with other damage rolls, the player
        // judged by the square goal alone.
        static void CountOtherRolls(GameDefinition game, Check square, Level level, ulong seed, ChangeReport loop)
        {
            Level map = level.Clone();
            map.Amounts.Clear();
            for (int k = 1; k <= OtherRolls; ++k)
            {
                ulong s = unchecked(seed + OtherRollStep * (ulong)k);
                CheckResult r = Checks.Measure(game, map, square, s, true);
                ++loop.OtherRolls;
                if (r.Ran && r.Passed) ++loop.OtherRollsFit;
            }
        }

        // Every rule without agents that ran on a tried level passed.
        static bool RulesPassed(GameDefinition game, List<CheckResult> results)
        {
            foreach (CheckResult r in results)
            {
                Check c = game.Goal.Checks.Find(x => x.Id == r.Id);
                if (c != null && !c.NeedsAgents && r.Ran && !r.Passed) return false;
            }
            return true;
        }

        // Every rule without agents that is on still holds on a changed level.
        public static bool RulesHold(GameDefinition game, Level level, ulong seed)
        {
            foreach (Check c in game.Goal.Checks)
            {
                if (c.NeedsAgents || Def.Setting(c, "enabled", 1) == 0) continue;
                CheckResult r = Checks.Measure(game, level, c, seed);
                if (r.Ran && !r.Passed) return false;
            }
            return true;
        }

        // ── The search ──────────────────────────────────────────────────────

        class Searcher
        {
            readonly GameDefinition game;
            readonly List<double> handles;
            readonly ChangeReport loop;
            readonly PlayerSquare q;
            readonly PointRow row;
            readonly bool[] threat, heal, movable;
            readonly Action<string, float> progress;

            public Searcher(GameDefinition game, List<double> handles, ChangeReport loop, Action<string, float> progress)
            {
                this.game = game;
                this.handles = handles;
                this.loop = loop;
                this.progress = progress;
                q = game.Square;
                row = q.Table.At(handles);
                int n = game.Objects.Count, main = Solver.MainStat(game, out _);
                string hp = main >= 0 ? game.Stats[main].Id : "";
                threat = new bool[n];
                heal = new bool[n];
                movable = new bool[n];
                for (int i = 0; i < n; ++i)
                {
                    ObjectDef o = game.Objects[i];
                    threat[i] = o.Category == Category.Threat;
                    movable[i] = o.Layer == Layer.Thing && (o.Category == Category.Threat || o.Category == Category.Supplement);
                    foreach (Behavior b in o.Behaviors)
                        foreach (Effect e in b.Effects)
                            if (e.Kind == EffectKind.ChangeStat && e.Stat == hp && e.Sign > 0) heal[i] = true;
                }
            }

            public State Begin(Level generated, ulong seed)
            {
                Level level = generated.Clone();
                Rules.FixAmounts(game, level, seed);
                SquareReading reading = SquareGoal.ReadAt(game, level, seed, handles);
                loop.Games += 1 + reading.Counterparts.Count;
                return new State { Level = level, Seed = seed, Reading = reading };
            }

            // Makes changes until the level fits, the budget is used, no
            // change helps, or Stall kept changes in a row leave the score
            // where it was. Without `damage` things move; with it damage
            // changes.
            public State Improve(State s, bool damage, int budget)
            {
                var visited = new HashSet<string> { Key(s.Level) };
                int used = 0, stall = 0;
                double bestScore = s.Score;
                while (s.Score > 0 && used < budget)
                {
                    bool kept = false;
                    foreach (Candidate c in damage ? DamageChanges(s) : Moves(s))
                    {
                        if (used >= budget) break;
                        Level copy = s.Level.Clone();
                        c.Apply(copy);
                        if (!visited.Add(Key(copy))) continue;
                        ++used;
                        ++loop.Candidates;
                        progress?.Invoke("Changing the closest level: " + loop.Candidates + " changes tried, " + s.Changes.Count + " kept.",
                                         0.5f + 0.5f * Math.Min(1f, loop.Candidates / (float)(PositionBudget + DamageBudget)));
                        if (!RulesHold(game, copy, s.Seed)) continue;
                        SquareReading reading = SquareGoal.ReadAt(game, copy, s.Seed, handles);
                        loop.Games += 1 + reading.Counterparts.Count;
                        if (reading.Score > s.Score + 1e-9) continue;
                        c.Change.ScoreAfter = reading.Score;
                        s = new State { Level = copy, Seed = s.Seed, Reading = reading, Changes = new List<LevelChange>(s.Changes) { c.Change } };
                        kept = true;
                        break;
                    }
                    if (!kept) break;
                    if (s.Score < bestScore - 1e-9)
                    {
                        bestScore = s.Score;
                        stall = 0;
                    }
                    else if (++stall >= Stall)
                    {
                        break;
                    }
                }
                return s;
            }

            // A deciding price paid in HP is out of range.
            public bool HpPriceOut(State s) => Out(s).Exists(r => !r.IsFact && PaidInHp(r.Id));

            bool PaidInHp(string id)
            {
                PointMeasure m = q.Measures.Find(x => x.Id == id);
                return m != null && m.Measure.StartsWith("stat_", StringComparison.Ordinal);
            }

            // The deciding prices out of range, the furthest first.
            List<PriceReading> Out(State s) =>
                s.Reading.Player.Prices.Where(r => r.Decides && !r.InRange)
                 .OrderByDescending(r => Distance(r) / (double)SquareGoal.Spread(q, row, r)).ToList();

            static int Distance(PriceReading r) => r.Value < r.Min ? r.Min - r.Value : r.Value - r.Max;

            // ── Moves ───────────────────────────────────────────────────────

            List<Candidate> Moves(State s)
            {
                var list = new List<Candidate>();
                Playtrace player = s.Reading.Player.Game;
                foreach (PriceReading r in Out(s))
                {
                    bool low = r.Value < r.Min;
                    if (r.IsFact)
                    {
                        FactMoves(s.Level, r, low, list);
                    }
                    else if (player != null)
                    {
                        PointMeasure m = q.Measures.Find(x => x.Id == r.Id);
                        s.Reading.Counterparts.TryGetValue(m.Scale, out Playtrace other);
                        if (m.Measure == "stat_given_up") HpMoves(s.Level, r, low, player, other, list);
                        else if (m.Measure == "steps_added") StepMoves(s.Level, r, low, player, other, list);
                        else if (m.Measure.StartsWith(Measures.LeftPrefix, StringComparison.Ordinal))
                            LeftMoves(s.Level, r, low, player, other, game.ObjectIndex(m.Measure.Substring(Measures.LeftPrefix.Length)), list);
                    }
                    if (list.Count >= CandidatesPerRound) break;
                }
                return list.Take(CandidatesPerRound).ToList();
            }

            // The HP a player gives up against its counterpart: what it loses
            // in its fights minus what it heals, against the same for the
            // counterpart.
            void HpMoves(Level level, PriceReading r, bool low, Playtrace player, Playtrace other, List<Candidate> list)
            {
                List<int> way = player.Path, otherWay = other?.Path ?? new List<int>();
                HashSet<int> fought = Taken(level, player, threat), otherFought = Taken(level, other, threat);
                HashSet<int> healed = Taken(level, player, heal), otherHealed = Taken(level, other, heal);
                if (low)
                {
                    // It has to give up more.
                    Add(list, level, r, healed.OrderBy(c => otherHealed.Contains(c) ? 1 : 0), c => Away(level, c, way),
                        "Moved a {0} the player drank away from its way");
                    Add(list, level, r, Things(level, threat).Where(c => !fought.Contains(c)), c => Onto(level, c, way),
                        "Moved a {0} the player left alive onto its way");
                    Add(list, level, r, otherFought.Where(c => !fought.Contains(c)), c => Away(level, c, otherWay),
                        "Moved a {0} only its counterpart fought away from the counterpart's way");
                }
                else
                {
                    // It gives up too much.
                    List<int> before = BeforeHardestFight(level, player, fought, otherFought);
                    Add(list, level, r, Things(level, heal).Where(c => !healed.Contains(c)), c => Onto(level, c, before),
                        "Moved a {0} onto the player's way before its hardest fight");
                    Add(list, level, r, fought.Where(c => !otherFought.Contains(c)).OrderByDescending(c => DamageAt(level, c)),
                        c => Away(level, c, way), "Moved a {0} only the player fought away from its way");
                    Add(list, level, r, Things(level, threat).Where(c => !otherFought.Contains(c) && !fought.Contains(c)),
                        c => Onto(level, c, otherWay), "Moved a {0} onto its counterpart's way");
                }
            }

            // The steps a player adds against its counterpart: the detours to
            // things the counterpart leaves, or around monsters it fights.
            void StepMoves(Level level, PriceReading r, bool low, Playtrace player, Playtrace other, List<Candidate> list)
            {
                List<int> otherWay = other?.Path ?? new List<int>();
                bool[] things = new bool[game.Objects.Count];
                for (int i = 0; i < things.Length; ++i) things[i] = movable[i] && !threat[i];
                HashSet<int> taken = Taken(level, player, things), otherTaken = Taken(level, other, things);
                HashSet<int> fought = Taken(level, player, threat), otherFought = Taken(level, other, threat);
                IEnumerable<int> extra = taken.Where(c => !otherTaken.Contains(c));
                if (low)
                {
                    int[] from = WayDistances(level, otherWay);
                    Add(list, level, r, extra, c => Away(level, c, otherWay, from[c] + 2),
                        "Moved a {0} only the player took further from its counterpart's way");
                    Add(list, level, r, Things(level, threat).Where(c => !fought.Contains(c) && !otherFought.Contains(c)),
                        c => Onto(level, c, otherWay), "Moved a {0} onto its counterpart's way");
                }
                else
                {
                    Add(list, level, r, extra, c => Closer(level, c, otherWay),
                        "Moved a {0} only the player took closer to its counterpart's way");
                    Add(list, level, r, otherFought.Where(c => !fought.Contains(c)), c => Away(level, c, otherWay),
                        "Moved a {0} the player went around off its counterpart's way");
                }
            }

            // The things of `obj` its counterpart takes and the player leaves.
            void LeftMoves(Level level, PriceReading r, bool low, Playtrace player, Playtrace other, int obj, List<Candidate> list)
            {
                if (obj < 0) return;
                bool[] kind = new bool[game.Objects.Count];
                kind[obj] = true;
                HashSet<int> taken = Taken(level, player, kind), otherTaken = Taken(level, other, kind);
                HashSet<int> fought = Taken(level, player, threat);
                List<int> monsters = Things(level, threat).Where(c => !fought.Contains(c)).ToList();
                if (low)
                {
                    foreach (int t in taken)
                    {
                        int target = t;
                        List<int> beside = Beside(level, target);
                        Add(list, level, r, monsters.OrderBy(c => Steps(level, c, target)).Take(2), c => beside,
                            "Moved a {0} beside a " + game.Objects[obj].Id + " the player took");
                    }
                }
                else
                {
                    foreach (int t in otherTaken.Where(c => !taken.Contains(c)))
                    {
                        int target = t;
                        var near = new List<int> { target };
                        Add(list, level, r, Things(level, threat).Where(c => Steps(level, c, target) <= 2), c => Away(level, c, near, 3),
                            "Moved a {0} away from a " + game.Objects[obj].Id + " the player left");
                    }
                }
            }

            // A map fact with a range: the things of an object on the shortest way.
            void FactMoves(Level level, PriceReading r, bool low, List<Candidate> list)
            {
                const string prefix = "on_shortest_way:";
                if (!r.Id.StartsWith(prefix, StringComparison.Ordinal)) return;
                int obj = game.ObjectIndex(r.Id.Substring(prefix.Length));
                if (obj < 0) return;
                if (low)
                {
                    List<int> way = Checks.ShortestWay(game, level);
                    Add(list, level, r, Things(level, obj).Where(c => !way.Contains(c)), c => Onto(level, c, way),
                        "Moved a {0} onto the shortest way");
                }
                else
                {
                    List<int> way = Checks.ShortestWayWithMost(game, level, obj, out _);
                    Add(list, level, r, Things(level, obj).Where(c => way.Contains(c)), c => Away(level, c, way),
                        "Moved a {0} off the shortest way");
                }
            }

            void Add(List<Candidate> list, Level level, PriceReading r, IEnumerable<int> things, Func<int, List<int>> tiles, string words)
            {
                foreach (int from in things.Take(ThingsPerRule))
                {
                    int obj = level.Thing[from];
                    if (obj < 0 || !movable[obj]) continue;
                    string reason = string.Format(words, game.Objects[obj].Id) + " (" + Said(r) + ").";
                    foreach (int to in tiles(from).Take(TilesPerThing))
                    {
                        int a = from, b = to;
                        list.Add(new Candidate
                        {
                            Apply = l => l.MoveThing(a, b),
                            Change = new LevelChange { Kind = ChangeKind.Move, Object = obj, From = a, To = b, Price = r.Id, Reason = reason },
                        });
                    }
                }
            }

            static string Said(PriceReading r) => r.Label + " " + r.Value + ", asked " + r.Min + " to " + r.Max;

            // ── Damage ──────────────────────────────────────────────────────

            // Only monsters the player fought and its counterpart did not: a
            // fight both take costs both the same. The hardest goes down first,
            // the softest goes up first, by 1.
            List<Candidate> DamageChanges(State s)
            {
                var list = new List<Candidate>();
                Playtrace player = s.Reading.Player.Game;
                if (player == null) return list;
                Level level = s.Level;
                foreach (PriceReading r in Out(s))
                {
                    if (r.IsFact || !PaidInHp(r.Id)) continue;
                    PointMeasure m = q.Measures.Find(x => x.Id == r.Id);
                    s.Reading.Counterparts.TryGetValue(m.Scale, out Playtrace other);
                    HashSet<int> otherFought = Taken(level, other, threat);
                    // HP given up rises with the damage of the player's own
                    // fights; HP kept and HP at the exit fall with it.
                    bool more = (r.Value < r.Min) == (m.Measure == "stat_given_up");
                    IEnumerable<int> extra = Taken(level, player, threat).Where(c => !otherFought.Contains(c));
                    extra = more ? extra.OrderBy(c => DamageAt(level, c)) : extra.OrderByDescending(c => DamageAt(level, c));
                    foreach (int cell in extra)
                    {
                        int obj = level.Thing[cell];
                        foreach (FixedAmount a in level.Amounts.Where(x => x.Cell == cell && x.Layer == 1))
                        {
                            Param p = Rules.AmountParam(game.Objects[obj], a.Slot);
                            if (p == null) continue;
                            int sign = LossSign(game.Objects[obj], p);
                            int to = a.Value + (more ? sign : -sign);
                            if (to < p.Lo || to > p.Hi) continue;
                            int c = cell, slot = a.Slot, from = a.Value;
                            list.Add(new Candidate
                            {
                                Apply = l => l.AmountAt(c, 1, slot).Value = to,
                                Change = new LevelChange
                                {
                                    Kind = ChangeKind.Damage, Object = obj, From = c, To = c, DamageFrom = from, DamageTo = to, Price = r.Id,
                                    Reason = (to < from ? "Lowered" : "Raised") + " the damage of a " + game.Objects[obj].Id +
                                             " only the player fought from " + from + " to " + to + " (" + Said(r) + ").",
                                },
                            });
                        }
                    }
                }
                return list.Take(CandidatesPerRound).ToList();
            }

            // +1 when a higher number of this amount makes the hero lose more
            // of the main stat, -1 when it makes it lose less.
            int LossSign(ObjectDef o, Param p)
            {
                foreach (Behavior b in o.Behaviors)
                    foreach (Effect e in b.Effects)
                        if (e.Kind == EffectKind.ChangeStat && e.Param == p.Id) return e.Sign < 0 ? 1 : -1;
                return 1;
            }

            int DamageAt(Level level, int cell)
            {
                int sum = 0;
                foreach (FixedAmount a in level.Amounts)
                    if (a.Cell == cell && a.Layer == 1) sum += a.Value;
                return sum;
            }

            // ── Tiles ───────────────────────────────────────────────────────

            // The tiles of things of these kinds that the hero took in `t`.
            HashSet<int> Taken(Level level, Playtrace t, bool[] kinds)
            {
                var cells = new HashSet<int>();
                if (t == null) return cells;
                for (int i = 1; i < t.Path.Count; ++i)
                {
                    int thing = level.Thing[t.Path[i]];
                    if (thing >= 0 && kinds[thing]) cells.Add(t.Path[i]);
                }
                return cells;
            }

            List<int> Things(Level level, bool[] kinds)
            {
                var cells = new List<int>();
                for (int c = 0; c < level.Thing.Length; ++c)
                    if (level.Thing[c] >= 0 && kinds[level.Thing[c]]) cells.Add(c);
                return cells;
            }

            List<int> Things(Level level, int obj)
            {
                var cells = new List<int>();
                for (int c = 0; c < level.Thing.Length; ++c)
                    if (level.Thing[c] == obj) cells.Add(c);
                return cells;
            }

            bool Free(Level level, int c) => level.Thing[c] < 0 && Checks.Walkable(game, level, c);

            // Free tiles, nearest to `from` first, that pass `keep`.
            List<int> Nearest(Level level, int from, Func<int, bool> keep)
            {
                int[] d = Checks.Distances(game, level, from);
                var tiles = new List<int>();
                for (int c = 0; c < d.Length; ++c)
                    if (d[c] > 0 && Free(level, c) && keep(c)) tiles.Add(c);
                return tiles.OrderBy(c => d[c]).ThenBy(c => c).ToList();
            }

            // Free tiles on a way.
            List<int> Onto(Level level, int from, List<int> way)
            {
                var on = new HashSet<int>(way);
                return Nearest(level, from, c => on.Contains(c));
            }

            // Free tiles at least `min` steps from a way, and at least 3.
            List<int> Away(Level level, int from, List<int> way, int min = 3)
            {
                int[] d = WayDistances(level, way);
                int far = Math.Max(3, min);
                return Nearest(level, from, c => d[c] < 0 || d[c] >= far);
            }

            // Free tiles nearer to a way than `from` is.
            List<int> Closer(Level level, int from, List<int> way)
            {
                int[] d = WayDistances(level, way);
                return Nearest(level, from, c => d[c] >= 0 && d[c] < d[from]);
            }

            // Free tiles beside a tile.
            List<int> Beside(Level level, int cell)
            {
                var tiles = new List<int>();
                int x = cell % level.Width, y = cell / level.Width;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (level.Inside(x + dx, y + dy) && Free(level, level.Cell(x + dx, y + dy))) tiles.Add(level.Cell(x + dx, y + dy));
                return tiles;
            }

            // The player's way up to the monster it fought alone that hits
            // hardest, or its whole way when there is none.
            List<int> BeforeHardestFight(Level level, Playtrace player, HashSet<int> fought, HashSet<int> otherFought)
            {
                int hardest = -1, most = -1;
                foreach (int c in fought)
                    if (!otherFought.Contains(c) && DamageAt(level, c) > most)
                    {
                        most = DamageAt(level, c);
                        hardest = c;
                    }
                int end = hardest < 0 ? player.Path.Count : player.Path.IndexOf(hardest);
                return player.Path.Take(Math.Max(0, end)).ToList();
            }

            int Steps(Level level, int from, int to)
            {
                int[] d = Checks.Distances(game, level, from);
                return d[to] < 0 ? int.MaxValue : d[to];
            }

            // Steps from the nearest tile of a way to every tile, or -1.
            int[] WayDistances(Level level, List<int> way)
            {
                var d = new int[level.Thing.Length];
                for (int i = 0; i < d.Length; ++i) d[i] = -1;
                var queue = new Queue<int>();
                foreach (int c in way)
                    if (c >= 0 && c < d.Length && d[c] < 0)
                    {
                        d[c] = 0;
                        queue.Enqueue(c);
                    }
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), x = c % level.Width, y = c / level.Width;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (!level.Inside(x + dx, y + dy)) continue;
                        int n = level.Cell(x + dx, y + dy);
                        if (d[n] >= 0 || !Checks.Walkable(game, level, n)) continue;
                        d[n] = d[c] + 1;
                        queue.Enqueue(n);
                    }
                }
                return d;
            }

            static string Key(Level level)
            {
                var key = new StringBuilder(string.Join(",", level.Thing));
                foreach (FixedAmount a in level.Amounts.OrderBy(a => a.Cell).ThenBy(a => a.Layer).ThenBy(a => a.Slot))
                    key.Append('|').Append(a.Cell).Append(':').Append(a.Slot).Append(':').Append(a.Value);
                return key.ToString();
            }
        }

        // ── Words ───────────────────────────────────────────────────────────

        public static string LabelWords(FitLabel label)
        {
            switch (label)
            {
                case FitLabel.Generated: return "Generated: a tried level fitted as the generator made it.";
                case FitLabel.Positions: return "Positions: it fitted after things were moved.";
                case FitLabel.Damage: return "Damage: it fitted after a monster's damage was changed as well.";
            }
            return "No fit: the closest level is shown.";
        }
    }
}
