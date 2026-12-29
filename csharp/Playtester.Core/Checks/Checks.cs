// Part 4: checks whether a level is good enough, using the Goal in the game
// definition. The reasons are kept as data, so the UI can mark tiles on the
// map and the generation loop can count failures per check.
//
// The searches visit neighbours in the same order as the C++ code (right,
// left, down, up), so the measured paths are the same tiles, not only the
// same lengths.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    public class CheckResult
    {
        public string Id = "";
        public string Label = "";
        public bool Ran;                          // false when the check is off or needs agents
        public bool Passed = true;
        public string Reason = "";
        public List<int> Cells = new List<int>(); // problem tiles, or the path that was measured
        public int Value = -1;                    // the measured number, when there is one
        public List<AgentResult> Agents = new List<AgentResult>();   // a check that plays agents: one per agent
        // A check that plays agents, on the level the tool shows: on how many
        // of Rolls other damage rolls it would also hold (-1 when not counted).
        public int Rolls, RollsHeld = -1;
    }

    // One agent's game in a check that plays agents, and whether it did what
    // the check asks. The UI shows these as each agent's success or failure.
    public class AgentResult
    {
        public string Persona = "";     // the persona's id ("killer")
        public string Name = "";        // the spectrum's word for it ("Monster Killer")
        public double Point;            // its place on the spectrum, 0 to 100
        public bool Passed;             // it did what the check asks
        public bool Won;                // it reached the goal
        public bool Died;               // it lost (with Won false and Died false it stopped on the way)
        public int Value = -1;          // what the check measured for this agent (its TopMeasure or BottomMeasure)
        public int Extra = -1;          // extra threats it took: beyond the fewest needed to reach the goal
        public int StatLeft = -1;       // the stat a lose condition watches (HP) at the end
        public List<int> Fights = new List<int>();   // the tiles of the threats it fought, in order
        public List<int> Took = new List<int>();     // the tiles of the other things it took, in order
        public string Reason = "";
        public Playtrace Game;          // the whole game: its path, its moves, what it took
    }

    public static class Checks
    {
        static readonly int[] Dx = { 1, -1, 0, 0 };
        static readonly int[] Dy = { 0, 0, 1, -1 };

        // Every check of the game on a level, in the game's order. The checks
        // that play agents run after the others. With `fast` (the generation
        // loop) they run only when every other check passed, because the
        // level is thrown away anyway, and they stop playing as soon as the
        // check has failed. Without it every check that is on runs in full,
        // so the designer sees every agent's game.
        public static List<CheckResult> RunChecks(GameDefinition game, Level level, ulong seed = 0, bool fast = false)
        {
            var results = new CheckResult[game.Goal.Checks.Count];
            for (int i = 0; i < results.Length; ++i)
            {
                Check check = game.Goal.Checks[i];
                if (Def.Setting(check, "enabled", 1) == 0) results[i] = NotRun(check, "Off.");
                else if (!check.NeedsAgents) results[i] = Measure(game, level, check, seed);
            }
            bool othersPassed = true;
            foreach (CheckResult r in results)
                if (r != null && r.Ran && !r.Passed) othersPassed = false;
            for (int i = 0; i < results.Length; ++i)
            {
                if (results[i] != null) continue;
                Check check = game.Goal.Checks[i];
                results[i] = fast && !othersPassed ? NotRun(check, "Waits for the other rules.")
                                                   : Measure(game, level, check, seed, fast);
                // A later rule that plays agents waits too once one has failed.
                if (results[i].Ran && !results[i].Passed) othersPassed = false;
            }
            return new List<CheckResult>(results);
        }

        // Runs one check on a level, even when the check is off. The tool
        // uses it to show what an order that is off would measure, and so the
        // Scout can report on a level when the survival order is off. `fast`
        // lets a check that plays agents stop once it has failed.
        public static CheckResult Measure(GameDefinition game, Level level, Check check, ulong seed = 0, bool fast = false)
        {
            switch (check.Kind)
            {
                case CheckKind.Connectivity: return Connectivity(game, level, check);
                case CheckKind.Distance:     return Distance(game, level, check);
                case CheckKind.ThreatsOnWay: return Threats(game, level, check);
                case CheckKind.Survival:     return Survival(game, level, check, seed);
                case CheckKind.Cases:        return Cases(game, level, check, seed);
                case CheckKind.SpectrumEnds: return SpectrumEnds(game, level, check, seed, fast);
                case CheckKind.Players:      return Players(game, level, check, seed, fast);
            }
            return NotRun(check, "Unknown kind of check.");
        }

        // The ways of counting a Cases check asks about, with their setting ids.
        public static readonly string[] CaseIds = { "best", "average", "worst" };
        public static readonly RandomMode[] CaseModes = { RandomMode.BestCase, RandomMode.Fixed, RandomMode.WorstCase };
        static readonly string[] CaseNames = { "best case", "average case", "worst case" };

        // Does the hero live or die as asked in each case? A case set to 0
        // (any) is not counted. Value is how many cases were asked about.
        static CheckResult Cases(GameDefinition game, Level level, Check check, ulong seed)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true, Passed = true, Value = 0 };
            var said = new List<string>();
            for (int i = 0; i < CaseIds.Length; ++i)
            {
                int want = Def.Setting(check, CaseIds[i], 0);
                if (want == 0) continue;
                SolverResult s = Solver.Solve(game, level, null, CaseModes[i], seed);
                if (!s.Ran)
                {
                    r.Ran = false;
                    r.Reason = s.Problem;
                    return r;
                }
                if ((want == 1) != s.Survivable)
                {
                    r.Passed = false;
                    // The way the hero lived through, when "dies" was asked
                    // (none when "lives" was asked and he died).
                    if (r.Cells.Count == 0) r.Cells = s.Path;
                }
                said.Add(CaseNames[i] + (s.Survivable ? " lives" : " dies"));
                ++r.Value;
            }
            if (said.Count == 0) return NotRun(check, "Every case is Any.");
            r.Reason = "The hero: " + string.Join(", ", said) + ".";
            return r;
        }

        // True when every check that ran has passed.
        public static bool AllPassed(IEnumerable<CheckResult> results)
        {
            foreach (var r in results)
                if (r.Ran && !r.Passed) return false;
            return true;
        }

        // ── Building blocks, also used by tests ─────────────────────────────

        // Can the hero stand on this tile? A tile needs ground, and neither its
        // ground nor its thing may block movement.
        public static bool Walkable(GameDefinition game, Level level, int cell)
        {
            int g = level.Ground[cell];
            if (g < 0 || game.Objects[g].Blocks) return false;
            int t = level.Thing[cell];
            return t < 0 || !game.Objects[t].Blocks;
        }

        // The hero's start tile, or -1.
        public static int StartCell(GameDefinition game, Level level)
        {
            return level.Find(game.HeroStartObject());
        }

        // Steps from `from` to every tile, or -1 where it cannot be reached.
        public static int[] Distances(GameDefinition game, Level level, int from)
        {
            return Bfs(game, level, from, null);
        }

        // Tiles holding an object that a win condition of kind OnObject names.
        public static List<int> WinCells(GameDefinition game, Level level)
        {
            var cells = new List<int>();
            foreach (var c in game.Goal.Win)
            {
                if (c.Kind != ConditionKind.OnObject) continue;
                int obj = game.ObjectIndex(c.Object);
                for (int i = 0; i < level.Ground.Length; ++i)
                    if (obj >= 0 && (level.Ground[i] == obj || level.Thing[i] == obj)) cells.Add(i);
            }
            return cells;
        }

        // The shortest way from the hero's start to the goal, both tiles
        // included, or an empty list when the goal cannot be reached. When
        // several ways are equally short, it is always the same one.
        public static List<int> ShortestWay(GameDefinition game, Level level)
        {
            var parent = new int[level.Ground.Length];
            int[] dist = Bfs(game, level, StartCell(game, level), parent);
            int best = -1;
            foreach (int t in WinCells(game, level))
                if (dist[t] >= 0 && (best < 0 || dist[t] < dist[best])) best = t;
            return best < 0 ? new List<int>() : PathTo(parent, best);
        }

        // The shortest way that passes the most of the object `obj` (its
        // index), with their number. When the way above passes as many as any
        // other, it is that way. An empty list when the goal cannot be reached.
        public static List<int> ShortestWayWithMost(GameDefinition game, Level level, int obj, out int most)
        {
            int n = level.Ground.Length;
            var order = new List<int>();
            int[] dist = Bfs(game, level, StartCell(game, level), null, order);
            // passed[c] is the most of the object on any shortest way to c.
            // The tiles are visited by distance, so every shortest way into c
            // is known before c is visited.
            var passed = new int[n];
            var parent = new int[n];
            for (int i = 0; i < n; ++i) { passed[i] = -1; parent[i] = -1; }
            foreach (int c in order)
            {
                passed[c] = Math.Max(0, passed[c]) + (level.Thing[c] == obj ? 1 : 0);
                int x = c % level.Width, y = c / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int nb = level.Cell(nx, ny);
                    if (dist[nb] != dist[c] + 1 || passed[c] <= passed[nb]) continue;
                    passed[nb] = passed[c];
                    parent[nb] = c;
                }
            }
            int best = -1;
            foreach (int t in WinCells(game, level))
                if (dist[t] >= 0 && (best < 0 || dist[t] < dist[best] || (dist[t] == dist[best] && passed[t] > passed[best]))) best = t;
            most = best < 0 ? -1 : passed[best];
            return best < 0 ? new List<int>() : PathTo(parent, best);
        }

        // The fewest Threat objects the hero must step on to reach any tile in
        // `targets`, with the path when `path` is given. Returns -1 when no
        // target can be reached.
        public static int ThreatsOnWay(GameDefinition game, Level level, int from, IList<int> targets,
                                       List<int> path = null)
        {
            path?.Clear();
            if (from < 0 || !Walkable(game, level, from)) return -1;
            int n = level.Ground.Length;
            var cost = new int[n];
            var parent = new int[n];
            for (int i = 0; i < n; ++i) { cost[i] = int.MaxValue; parent[i] = -1; }

            // 0-1 breadth-first search: stepping on a Threat costs 1, anything else 0.
            var open = new LinkedList<int>();
            cost[from] = 0;
            open.AddLast(from);
            while (open.Count > 0)
            {
                int c = open.First.Value;
                open.RemoveFirst();
                int x = c % level.Width, y = c / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int nb = level.Cell(nx, ny);
                    if (!Walkable(game, level, nb)) continue;
                    int t = level.Thing[nb];
                    int w = (t >= 0 && game.Objects[t].Category == Category.Threat) ? 1 : 0;
                    if (cost[c] + w >= cost[nb]) continue;
                    cost[nb] = cost[c] + w;
                    parent[nb] = c;
                    if (w == 0) open.AddFirst(nb);
                    else open.AddLast(nb);
                }
            }

            int best = -1;
            foreach (int t in targets)
                if (cost[t] != int.MaxValue && (best < 0 || cost[t] < cost[best])) best = t;
            if (best < 0) return -1;
            if (path != null) path.AddRange(PathTo(parent, best));
            return cost[best];
        }

        // How a survival check counts random amounts, from its "random"
        // setting, in the order of its options: 0 the numbers rolled for the
        // level's seed (the real game), 1 the best case for the hero, 2 the
        // middle of each range, 3 the worst case.
        public static readonly RandomMode[] SurvivalModes =
            { RandomMode.Seeded, RandomMode.BestCase, RandomMode.Fixed, RandomMode.WorstCase };

        public static RandomMode SurvivalMode(Check check)
        {
            int i = Def.Setting(check, "random", 0);
            return i >= 0 && i < SurvivalModes.Length ? SurvivalModes[i] : RandomMode.Seeded;
        }

        // The same for a game: the setting of its first survival check, or the
        // rolled numbers when it has none.
        public static RandomMode SurvivalMode(GameDefinition game)
        {
            foreach (var c in game.Goal.Checks)
                if (c.Kind == CheckKind.Survival) return SurvivalMode(c);
            return RandomMode.Seeded;
        }

        // ── The checks ──────────────────────────────────────────────────────

        // The steps from `from` to every tile, -1 where the hero cannot get.
        // `order` gets the tiles in the order they were visited.
        static int[] Bfs(GameDefinition game, Level level, int from, int[] parent, List<int> order = null)
        {
            int n = level.Ground.Length;
            var dist = new int[n];
            for (int i = 0; i < n; ++i) dist[i] = -1;
            if (parent != null)
                for (int i = 0; i < n; ++i) parent[i] = -1;
            if (from < 0 || !Walkable(game, level, from)) return dist;
            var open = new Queue<int>();
            open.Enqueue(from);
            dist[from] = 0;
            while (open.Count > 0)
            {
                int c = open.Dequeue();
                order?.Add(c);
                int x = c % level.Width, y = c / level.Width;
                for (int d = 0; d < 4; ++d)
                {
                    int nx = x + Dx[d], ny = y + Dy[d];
                    if (!level.Inside(nx, ny)) continue;
                    int nb = level.Cell(nx, ny);
                    if (dist[nb] >= 0 || !Walkable(game, level, nb)) continue;
                    dist[nb] = dist[c] + 1;
                    if (parent != null) parent[nb] = c;
                    open.Enqueue(nb);
                }
            }
            return dist;
        }

        static List<int> PathTo(int[] parent, int end)
        {
            var path = new List<int>();
            for (int c = end; c >= 0; c = parent[c]) path.Add(c);
            path.Reverse();
            return path;
        }

        static string Plural(int n, string one, string many) => n + " " + (n == 1 ? one : many);

        static CheckResult NotRun(Check check, string why)
        {
            return new CheckResult { Id = check.Id, Label = check.Label, Ran = false, Reason = why };
        }

        static CheckResult Connectivity(GameDefinition game, Level level, Check check)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            int start = StartCell(game, level);
            if (start < 0)
            {
                r.Passed = false;
                r.Reason = "The map has no start for the hero.";
                return r;
            }
            int[] dist = Distances(game, level, start);
            for (int i = 0; i < level.Thing.Length; ++i)
                if (level.Thing[i] >= 0 && dist[i] < 0) r.Cells.Add(i);
            r.Value = r.Cells.Count;
            r.Passed = r.Cells.Count == 0;
            r.Reason = r.Passed ? "Every object can be reached."
                                : Plural(r.Value, "object cannot", "objects cannot") + " be reached.";
            return r;
        }

        static CheckResult Distance(GameDefinition game, Level level, Check check)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            int min = Def.Setting(check, "min", 0);
            int max = Def.Setting(check, "max", int.MaxValue);
            List<int> way = ShortestWay(game, level);
            if (way.Count == 0)
            {
                r.Passed = false;
                r.Reason = "The goal cannot be reached.";
                return r;
            }
            r.Value = way.Count - 1;
            r.Cells = way;
            r.Passed = r.Value >= min && r.Value <= max;
            r.Reason = "Shortest path: " + Plural(r.Value, "step", "steps") +
                       (max == int.MaxValue ? " (needs at least " + min + ")." : " (allowed " + min + " to " + max + ").");
            return r;
        }

        // Can the hero reach a win alive? Value is the main stat left at the
        // end (HP), Cells the way the solver found. `seed` is the level's
        // seed, for the rolled amounts.
        static CheckResult Survival(GameDefinition game, Level level, Check check, ulong seed)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            SolverResult s = Solver.Solve(game, level, null, SurvivalMode(check), seed);
            if (!s.Ran)
            {
                r.Ran = false;
                r.Reason = s.Problem;
                return r;
            }
            if (!string.IsNullOrEmpty(s.Problem))
            {
                r.Passed = false;
                r.Reason = s.Problem;
                return r;
            }
            r.Passed = s.Survivable;
            r.Cells = s.Path;
            r.Value = s.StatLeft;
            string goal = GoalName(game);
            if (!s.Survivable)
                r.Reason = "The hero cannot reach " + goal + " alive.";
            else if (s.Stat >= 0)
                r.Reason = "Can reach " + goal + " alive with " + s.StatLeft + " " + game.Stats[s.Stat].Label + " left (" +
                           Plural(s.Steps, "step", "steps") + ").";
            else
                r.Reason = "Can reach " + goal + " alive (" + Plural(s.Steps, "step", "steps") + ").";
            return r;
        }

        // "the exit": the object of the first win condition that names one,
        // so the texts use the game's own words.
        public static string GoalName(GameDefinition game)
        {
            foreach (var c in game.Goal.Win)
            {
                if (c.Kind != ConditionKind.OnObject) continue;
                ObjectDef o = game.FindObject(c.Object);
                if (o != null && !string.IsNullOrEmpty(o.Name)) return "the " + o.Name.ToLowerInvariant();
            }
            return "the goal";
        }

        // ── The check that plays agents ─────────────────────────────────────

        // The two ends of a spectrum play the level once each, with the
        // amounts rolled from the level's seed like the real game (Almanac
        // 7.3). The end at 100 must reach the goal with its TopMeasure from
        // "min" to "max". The end at 0 must reach the goal with its
        // BottomMeasure at least "keep" (or at most, with BottomAtMost). The
        // measures are named in the definition (Measures), so a new rule is
        // data. In MiniDungeons the fight rule asks the killer for extra
        // fights and the coward for HP left, and the treasure rule asks the
        // hunter for extra steps and the runner for few treasures on its way.
        //
        // The end at 100 plays first. With `fast`, the end at 0 plays only
        // when the end at 100 passed. Value is the measure of the end at 100
        // and Cells its way, so pointing at the rule shows that way.
        static CheckResult SpectrumEnds(GameDefinition game, Level level, Check check, ulong seed, bool fast)
        {
            Spectrum spectrum = game.FindSpectrum(check.Spectrum);
            if (spectrum == null || spectrum.Points.Count < 2) return NotRun(check, "The game has no such spectrum.");
            SpectrumPoint lowEnd = spectrum.Points[0], highEnd = spectrum.Points[spectrum.Points.Count - 1];
            Persona low = game.FindPersona(lowEnd.Persona), high = game.FindPersona(highEnd.Persona);
            if (low == null || high == null) return NotRun(check, "An end of the spectrum has no persona.");

            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            int fewest = ThreatsOnWay(game, level, StartCell(game, level), WinCells(game, level));
            if (fewest < 0)
            {
                r.Passed = false;
                r.Reason = "The goal cannot be reached.";
                return r;
            }
            int min = Def.Setting(check, "min", 0);
            int max = Def.Setting(check, "max", int.MaxValue);
            int keep = Def.Setting(check, "keep", check.BottomAtMost ? int.MaxValue : int.MinValue);
            int stat = LoseStat(game);
            string goal = GoalName(game);

            AgentResult top = PlayEnd(game, level, seed, high, highEnd.At, spectrum.HighName, fewest, stat);
            top.Value = (int)Math.Round(Measures.Of(game, level, top.Game, check.TopMeasure));
            top.Passed = top.Won && top.Value >= min && top.Value <= max;
            string asked = max == int.MaxValue ? "at least " + min : min + " to " + max;
            if (top.Won)
                top.Reason = "The " + top.Name + " had " + Unit(check.TopUnit, top.Value) +
                             (top.Passed ? " and reached " + goal + "." : " (asked " + asked + ").");
            else
                top.Reason = "The " + top.Name + (top.Died ? " died." : " did not reach " + goal + ".");
            r.Agents.Add(top);
            r.Value = top.Value;
            r.Cells = new List<int>(top.Game.Path);
            r.Passed = top.Passed;
            r.Reason = top.Reason;
            if (fast && !top.Passed) return r;

            AgentResult bottom = PlayEnd(game, level, seed, low, lowEnd.At, spectrum.LowName, fewest, stat);
            bottom.Value = (int)Math.Round(Measures.Of(game, level, bottom.Game, check.BottomMeasure));
            bool within = check.BottomAtMost ? bottom.Value <= keep : bottom.Value >= keep;
            bottom.Passed = bottom.Won && within;
            if (bottom.Won)
                bottom.Reason = "The " + bottom.Name + " reached " + goal + " with " + Unit(check.BottomUnit, bottom.Value) +
                                (within ? "." : check.BottomAtMost ? " (at most " + keep + ")." : " (needs " + keep + ").");
            else
                bottom.Reason = "The " + bottom.Name + (bottom.Died ? " died." : " did not reach " + goal + ".");
            r.Agents.Add(bottom);
            r.Passed = top.Passed && bottom.Passed;
            r.Reason = top.Reason + " " + bottom.Reason;
            return r;
        }

        // A list of players play the level once each, with the amounts rolled
        // from the level's seed like the real game. Each must reach the goal
        // with its measure inside its range (PlayerGoal). A player is a point
        // on one or more scales (Spectrum.Combine), so a player who mixes two
        // preferences can decide whether a level is kept. In MiniDungeons the
        // treasure-loving coward and the treasure-loving killer must both take
        // treasure, and the killer can be asked for a close call.
        //
        // The players play in order. With `fast`, a later player plays only
        // when the ones before it did what the check asks. Value is the
        // measure of the first player and Cells its way.
        static CheckResult Players(GameDefinition game, Level level, Check check, ulong seed, bool fast)
        {
            if (check.Players.Count == 0) return NotRun(check, "The check has no players.");
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true, Passed = true };
            int fewest = ThreatsOnWay(game, level, StartCell(game, level), WinCells(game, level));
            if (fewest < 0)
            {
                r.Passed = false;
                r.Reason = "The goal cannot be reached.";
                return r;
            }
            int stat = LoseStat(game);
            string goal = GoalName(game);
            var reasons = new List<string>();
            foreach (PlayerGoal pg in check.Players)
            {
                Persona persona = pg.Scales.Count > 0 ? Spectrum.Combine(game, pg.Scales, pg.Handles) : game.FindPersona(pg.Persona);
                if (persona == null) return NotRun(check, "A player of the check is missing.");
                double point = pg.Handles.Count > 0 ? pg.Handles[0] : -1;
                AgentResult a = PlayEnd(game, level, seed, persona, point, pg.Name, fewest, stat);
                a.Value = (int)Math.Round(Measures.Of(game, level, a.Game, pg.Measure));
                int min = string.IsNullOrEmpty(pg.MinSetting) ? int.MinValue : Def.Setting(check, pg.MinSetting, int.MinValue);
                int max = string.IsNullOrEmpty(pg.MaxSetting) ? int.MaxValue : Def.Setting(check, pg.MaxSetting, int.MaxValue);
                bool within = a.Value >= min && a.Value <= max;
                a.Passed = a.Won && within;
                string asked = min == int.MinValue ? "at most " + max : max == int.MaxValue ? "at least " + min : min + " to " + max;
                if (a.Won)
                    a.Reason = "The " + a.Name + " reached " + goal + " with " + Unit(pg.Unit, a.Value) +
                               (within ? "." : " (asked " + asked + ").");
                else
                    a.Reason = "The " + a.Name + (a.Died ? " died." : " did not reach " + goal + ".");
                if (r.Agents.Count == 0)
                {
                    r.Value = a.Value;
                    r.Cells = new List<int>(a.Game.Path);
                }
                r.Agents.Add(a);
                reasons.Add(a.Reason);
                if (!a.Passed) r.Passed = false;
                if (fast && !r.Passed) break;
            }
            r.Reason = string.Join(" ", reasons);
            return r;
        }

        // On how many of `rolls` other damage rolls a check that plays agents
        // would also hold on this level. Roll k uses the seed + k * 7919, as
        // the evaluation does (Methodology 11.4 and 11.6).
        public static int HoldsOnRolls(GameDefinition game, Level level, Check check, ulong seed, int rolls)
        {
            int held = 0;
            for (int k = 1; k <= rolls; ++k)
                if (Measure(game, level, check, unchecked(seed + (ulong)k * 7919UL)).Passed) ++held;
            return held;
        }

        // "4 extra fights" from "extra fight|extra fights".
        public static string Unit(string units, int n)
        {
            if (string.IsNullOrEmpty(units)) return n.ToString();
            string[] words = units.Split('|');
            return n + " " + (n == 1 || words.Length < 2 ? words[0] : words[1]);
        }

        // One game of the level by `persona`, with what a check needs to know.
        static AgentResult PlayEnd(GameDefinition game, Level level, ulong seed, Persona persona, double point,
                                   string name, int fewest, int stat)
        {
            Playtrace t = Agents.Play(game, level, seed, persona);
            var a = new AgentResult
            {
                Persona = persona.Id,
                Name = string.IsNullOrEmpty(name) ? persona.Name : name,
                Point = point,
                Won = t.Result == PlayResult.Won,
                Died = t.Result == PlayResult.Lost,
                Game = t,
            };
            int threats = 0;
            for (int o = 0; o < game.Objects.Count && o < t.Taken.Length; ++o)
                if (game.Objects[o].Category == Category.Threat) threats += t.Taken[o];
            a.Extra = Math.Max(0, threats - fewest);
            a.StatLeft = stat >= 0 && stat < t.Stats.Count ? t.Stats[stat] : -1;
            // The first step onto a tile with a thing takes it. A threat is a
            // fight. The thing is gone afterwards, so a later step onto that
            // tile takes nothing.
            var seen = new HashSet<int>();
            for (int i = 1; i < t.Path.Count; ++i)
            {
                int cell = t.Path[i], thing = level.Thing[cell];
                if (thing < 0 || !seen.Add(cell) || game.Objects[thing].Blocks) continue;
                if (game.Objects[thing].Category == Category.Threat) a.Fights.Add(cell);
                else if (game.Objects[thing].Category == Category.Supplement) a.Took.Add(cell);
            }
            return a;
        }

        // The stat the first "at most" lose condition watches (HP), or -1.
        static int LoseStat(GameDefinition game)
        {
            foreach (Condition c in game.Goal.Lose)
                if (c.Kind == ConditionKind.StatAtMost)
                {
                    int i = game.StatIndex(c.Stat);
                    if (i >= 0) return i;
                }
            return -1;
        }

        static CheckResult Threats(GameDefinition game, Level level, Check check)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            int min = Def.Setting(check, "min", 0);
            int max = Def.Setting(check, "max", int.MaxValue);
            r.Value = ThreatsOnWay(game, level, StartCell(game, level), WinCells(game, level), r.Cells);
            if (r.Value < 0)
            {
                r.Passed = false;
                r.Reason = "The goal cannot be reached.";
                return r;
            }
            r.Passed = r.Value >= min && r.Value <= max;
            r.Reason = r.Value + " on the way (allowed " + min + " to " + max + ").";
            return r;
        }
    }
}
