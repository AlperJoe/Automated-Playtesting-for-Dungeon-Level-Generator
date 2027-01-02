// The designer's goal: one point on the square (PlayerSquare), with ranges.
// The player at that point plays every new level, and the level is kept when
// the player reaches the goal of the game and pays its prices within the
// ranges (the decisions of 29 and 30 December).
//
// Which price decides. A point can have a wish on each scale. Each wish has
// one deciding price: of the measures that can decide on that side
// (PointMeasure.CanDecide), the one that shows up in the most development
// levels. A price against a counterpart shows up in a level when it is above
// 0, and a number of the player's own game always does. On a side that uses
// map facts (the runner's side in MiniDungeons), the fact with a range
// decides. Only levels where the point's player reached the goal count.
//
// The default range is the middle half of the levels where the price shows
// up. So by default a level where the wish costs nothing is not kept.
//
// What is offered. A range is offered when at least 8 of the 300 development
// levels pass with it, because a search of 50 tries then finds a level for at
// least 70 of 100 level numbers. Each end moves on its own while everything
// else stays at its default. A price whose own default is not offered is not
// used at that point.
//
// All of this is read from the point table (PointTable), so nothing here
// plays a game except Run and Card.
//
// Other players only inform (SideCard). The opposite point and the guard
// were removed on 2 January: the price is already measured against the same
// point without the wish, so the opposite player added nothing to whether a
// level fits the chosen player.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Playtester.Core
{
    // The price or map fact that decides on one side of a point.
    public class DecidingPrice
    {
        public PointMeasure Measure;        // null for a map fact
        public PointFact Fact;              // null for a price
        public string Id => Measure != null ? Measure.Id : Fact.Fact;
        public string Label => Measure != null ? Measure.Label : Fact.Label;
        public string Unit => Measure != null ? Measure.Unit : Fact.Unit;
        public List<Param> Range => Measure != null ? Measure.Range : Fact.Range;

        public int ShowsUp;                 // in how many development levels it shows up
        public int DefaultMin, DefaultMax;  // the default range
        public bool Offered;                // its default range is offered, so the goal uses it
    }

    // The values each end of a range can move to while everything else stays
    // at its default. An end that has none has From above To.
    public class OfferedRange
    {
        public int AtLeastFrom, AtLeastTo;
        public int AtMostFrom, AtMostTo;
        public bool AtLeast(int x) => x >= AtLeastFrom && x <= AtLeastTo;
        public bool AtMost(int x) => x >= AtMostFrom && x <= AtMostTo;
    }

    // Why a player of the goal did not keep a level.
    public enum SquareFailure
    {
        Died,
        DidNotReachGoal,    // it stopped on the way
        PriceOutOfRange,
        FactOutOfRange,
    }

    // One price or map fact, read on one level.
    public class PriceReading
    {
        public string Id = "", Label = "", Unit = "";
        public bool IsFact;             // read from the map, no agent
        public bool Decides;            // the goal asks for a range
        public int Value, Min, Max;     // the range only when it decides
        public bool InRange => !Decides || (Value >= Min && Value <= Max);
    }

    // What one player of the goal did on a level.
    public class SquarePlayer
    {
        public List<double> Handles = new List<double>();
        public bool Reached, Died;
        public List<PriceReading> Prices = new List<PriceReading>();    // the ones that decide
        public List<SquareFailure> Failures = new List<SquareFailure>();
        public Playtrace Game;                                          // null when a map fact had already failed
        public bool Passed => Failures.Count == 0;
    }

    // Information about the level that is shown. It never changes whether the
    // level passes.
    public class SideCard
    {
        public List<double> Handles = new List<double>();               // the chosen point
        public List<PriceReading> Others = new List<PriceReading>();    // its prices and facts that do not decide
        public int Neighbours;          // the points within 5 on each scale, up to 8
        public int SamePrices;          // of those, how many have the same deciding prices
        public int InRange;             // of those, how many reach the goal with every price in the chosen point's ranges
        public List<List<double>> Deaths = new List<List<double>>();    // the points among all of these whose player died
    }

    // The chosen point's deciding prices on a level, with the games they were
    // read from. The guided change loop (ChangeLoop) reads its changes from
    // these games.
    public class SquareReading
    {
        public SquarePlayer Player;
        // The counterparts' games, by the scale whose handle is at 50: one
        // for each deciding price read against a counterpart.
        public Dictionary<string, Playtrace> Counterparts = new Dictionary<string, Playtrace>();
        public double Score;    // SquareGoal.Score: 0 when the level fits the point
    }

    public static class SquareGoal
    {
        // A range is offered when this many of the development levels pass.
        public const int LevelsNeeded = 8;

        // The settings of the check besides its handles, which have the ids
        // of the scales.
        public const string Enabled = "enabled";

        // ── What decides at a point ─────────────────────────────────────────

        // The deciding price of each side of the point, in the order of the
        // square's scales, then the map facts with a range. A price that never
        // shows up, or whose default is not offered, is in the list with
        // Offered false. Empty when the table does not have the point.
        public static List<DecidingPrice> Deciding(PlayerSquare q, IList<double> handles)
        {
            var all = new List<DecidingPrice>();
            PointRow row = q?.Table?.At(handles);
            if (row == null) return all;
            foreach (string scale in q.Scales)
            {
                DecidingPrice best = null;
                foreach (PointMeasure m in q.MeasuresAt(handles))
                {
                    if (m.Scale != scale || !m.CanDecide || !row.Prices.TryGetValue(m.Id, out int[] values)) continue;
                    List<int> shown = Shown(row, m, values);
                    if (best != null && shown.Count <= best.ShowsUp) continue;
                    best = new DecidingPrice { Measure = m, ShowsUp = shown.Count };
                    if (shown.Count > 0) MiddleHalf(shown, out best.DefaultMin, out best.DefaultMax);
                }
                if (best != null) all.Add(best);
            }
            foreach (PointFact f in q.FactsAt(handles))
                if (f.Range.Count > 0)
                    all.Add(new DecidingPrice
                    {
                        Fact = f, ShowsUp = row.Reached.Count(r => r), DefaultMin = f.DefaultMin, DefaultMax = f.DefaultMax,
                    });

            // A price is used when its default is offered. When the defaults
            // together pass too few levels, the price that shows up in the
            // fewest goes first, and the others are counted again without it.
            foreach (DecidingPrice d in all) d.Offered = d.ShowsUp > 0;
            while (true)
            {
                List<DecidingPrice> used = all.FindAll(d => d.Offered);
                if (used.Count == 0 || Passing(q, handles, used) >= LevelsNeeded) return all;
                DecidingPrice rarest = null;
                foreach (DecidingPrice d in used)
                    if (rarest == null || d.ShowsUp < rarest.ShowsUp) rarest = d;
                rarest.Offered = false;
            }
        }

        // The prices the goal uses at a point.
        public static List<DecidingPrice> Used(PlayerSquare q, IList<double> handles) => Deciding(q, handles).FindAll(d => d.Offered);

        // The values of a measure on the levels where it shows up, sorted.
        static List<int> Shown(PointRow row, PointMeasure m, int[] values)
        {
            var shown = new List<int>();
            for (int i = 0; i < values.Length; ++i)
                if (row.Reached[i] && (!IsPrice(m) || values[i] > 0)) shown.Add(values[i]);
            shown.Sort();
            return shown;
        }

        // True for a price against a counterpart, false for a number of the
        // player's own game (HP at the exit).
        static bool IsPrice(PointMeasure m) => Array.IndexOf(Measures.Compared, m.Measure) >= 0 ||
                                               m.Measure.StartsWith(Measures.LeftPrefix, StringComparison.Ordinal);

        // The middle half of sorted values: the 25th percentile taken down,
        // and the 75th taken up, to a value that occurs (numpy's percentile
        // with method "lower" and "higher").
        public static void MiddleHalf(List<int> sorted, out int min, out int max)
        {
            int last = sorted.Count - 1;
            min = sorted[last / 4];
            max = sorted[(3 * last + 3) / 4];
        }

        // ── What is offered ─────────────────────────────────────────────────

        // How many development levels pass at a point with these prices at
        // their default ranges.
        static int Passing(PlayerSquare q, IList<double> handles, List<DecidingPrice> used)
        {
            var asked = new List<Asked> { new Asked(q, handles, used, true) };
            int n = 0;
            for (int i = 0; i < q.Table.Levels; ++i)
                if (asked.TrueForAll(a => a.Passes(i))) ++n;
            return n;
        }

        // How many development levels pass the goal as the designer has set it
        // now. -1 without a point or a table.
        public static int Passing(GameDefinition game)
        {
            List<Asked> asked = AskedOf(game, false);
            if (asked == null) return -1;
            int n = 0;
            for (int i = 0; i < game.Square.Table.Levels; ++i)
                if (asked.TrueForAll(a => a.Passes(i))) ++n;
            return n;
        }

        // The values that each end of a deciding price's range can move to at
        // the point the designer picked, by the id of the price or the map
        // fact. Everything else stays at its default. The other side of each
        // end runs to the lowest and the
        // highest value on the development levels, which is no limit. Null
        // when the price does not decide there.
        public static OfferedRange Offers(GameDefinition game, string id)
        {
            List<Asked> asked = AskedOf(game, true);
            if (asked == null) return null;
            Asked.Range moved = null;
            Asked owner = null;
            foreach (Asked a in asked)
                foreach (Asked.Range r in a.Ranges)
                    if (r.Price.Id == id) { moved = r; owner = a; }
            if (moved == null) return null;

            // The levels everything else keeps, with the moved price's value.
            int min = moved.Min, max = moved.Max;
            moved.Min = int.MinValue;
            moved.Max = int.MaxValue;
            var kept = new List<int>();
            for (int i = 0; i < game.Square.Table.Levels; ++i)
                if (asked.TrueForAll(a => a.Passes(i))) kept.Add(moved.Values[i]);
            var seen = new List<int>();
            for (int i = 0; i < moved.Values.Length; ++i)
                if (owner.Row.Reached[i]) seen.Add(moved.Values[i]);

            var o = new OfferedRange { AtLeastFrom = seen.Min(), AtMostTo = seen.Max() };
            o.AtLeastTo = o.AtLeastFrom - 1;
            for (int x = o.AtLeastFrom; x <= max && kept.Count(v => v >= x && v <= max) >= LevelsNeeded; ++x) o.AtLeastTo = x;
            o.AtMostFrom = o.AtMostTo + 1;
            for (int y = o.AtMostTo; y >= min && kept.Count(v => v >= min && v <= y) >= LevelsNeeded; --y) o.AtMostFrom = y;
            return o;
        }

        // What is asked of one player on the development levels.
        class Asked
        {
            public class Range
            {
                public DecidingPrice Price;
                public int Min, Max;
                public int[] Values;
            }

            public readonly PointRow Row;
            public readonly List<Range> Ranges = new List<Range>();

            public Asked(PlayerSquare q, IList<double> handles, List<DecidingPrice> used, bool defaults)
            {
                Row = q.Table.At(handles);
                foreach (DecidingPrice d in used)
                {
                    var r = new Range { Price = d, Min = d.DefaultMin, Max = d.DefaultMax };
                    if (!defaults) Read(d.Range, out r.Min, out r.Max);
                    r.Values = d.Measure != null ? Row.Prices[d.Id] : q.Table.Facts[d.Id];
                    Ranges.Add(r);
                }
            }

            public bool Passes(int level)
            {
                if (!Row.Reached[level]) return false;
                foreach (Range r in Ranges)
                    if (r.Values[level] < r.Min || r.Values[level] > r.Max) return false;
                return true;
            }
        }

        // The chosen point with its ranges.
        static List<Asked> AskedOf(GameDefinition game, bool defaults)
        {
            Check check = CheckOf(game);
            List<double> handles = Handles(game, check);
            if (handles == null || game.Square.Table?.At(handles) == null) return null;
            return new List<Asked> { new Asked(game.Square, handles, Used(game.Square, handles), defaults) };
        }

        // ── The designer's values ───────────────────────────────────────────

        // The game's square check, or null.
        public static Check CheckOf(GameDefinition game) => game.Goal.Checks.Find(c => c.Kind == CheckKind.Square);

        // The point the designer picked, or null when the goal is off.
        public static List<double> Picked(GameDefinition game)
        {
            Check check = CheckOf(game);
            return check == null || Def.Setting(check, Enabled, 0) == 0 ? null : Handles(game, check);
        }

        static List<double> Handles(GameDefinition game, Check check)
        {
            if (check == null || game.Square == null) return null;
            return game.Square.Scales.ConvertAll(s => (double)Def.Setting(check, s, (int)PlayerSquare.Middle));
        }

        // The designer picks a point: the goal is on, and the ranges are the
        // defaults of the point. The
        // handles move to the nearest point of the table. False when the game
        // has no square goal or no table.
        public static bool Pick(GameDefinition game, IList<double> handles)
        {
            Check check = CheckOf(game);
            PlayerSquare q = game.Square;
            if (check == null || q?.Table == null || handles == null || handles.Count != q.Scales.Count) return false;
            List<double> at = handles.Select(PointTable.Snap).ToList();
            if (q.Table.At(at) == null) return false;
            for (int k = 0; k < at.Count; ++k) Set(check.Settings, q.Scales[k], (int)at[k]);
            Set(check.Settings, Enabled, 1);
            foreach (PointMeasure m in q.Measures) SetRange(m.Range, 0, 0);
            foreach (PointFact f in q.Facts) SetRange(f.Range, f.DefaultMin, f.DefaultMax);
            foreach (DecidingPrice d in Used(q, at)) SetRange(d.Range, d.DefaultMin, d.DefaultMax);
            return true;
        }

        // The goal is off again.
        public static void Clear(GameDefinition game)
        {
            Check check = CheckOf(game);
            if (check != null) Set(check.Settings, Enabled, 0);
        }

        static void Set(List<Param> list, string id, int value)
        {
            Param p = list.Find(x => x.Id == id);
            if (p != null) p.Value = value;
        }

        static void SetRange(List<Param> range, int min, int max)
        {
            Set(range, "min", min);
            Set(range, "max", max);
        }

        static void Read(List<Param> range, out int min, out int max)
        {
            Param lo = range.Find(p => p.Id == "min"), hi = range.Find(p => p.Id == "max");
            min = lo == null ? int.MinValue : lo.Value;
            max = hi == null ? int.MaxValue : hi.Value;
        }

        // ── The check ───────────────────────────────────────────────────────

        // Plays the chosen point beside the counterparts its deciding prices
        // need, once each with the level's
        // seed, and checks the ranges. With `fast` it stops at the first
        // failure: a map fact needs no game, so facts come first.
        //
        // CheckResult.Square holds the player with its prices, their ranges
        // and why it failed. Value is the first price of the chosen point and
        // Cells its way, so pointing at the rule shows that way.
        public static CheckResult Run(GameDefinition game, Level level, Check check, ulong seed, bool fast)
        {
            var r = new CheckResult { Id = check.Id, Label = check.Label, Ran = true };
            List<double> handles = Handles(game, check);
            if (handles == null || game.Square.Table?.At(handles) == null)
            {
                // Not "did not run": a goal that cannot be read must not let
                // every level through.
                r.Passed = false;
                r.Reason = "The point table does not have this point, so the goal cannot be checked.";
                return r;
            }
            if (Deciding(game.Square, handles).Count == 0)
            {
                r.Ran = false;
                r.Reason = "There is nothing to test at " + At(handles) + ".";
                return r;
            }
            var games = new Games(game, level, seed);
            r.Square.Add(Play(games, handles, fast));
            r.Passed = r.Square.TrueForAll(p => p.Passed);
            r.Reason = string.Join(" ", r.Square.Select(p => Words(p, Checks.GoalName(game))));
            if (r.Square[0].Prices.Count > 0) r.Value = r.Square[0].Prices[0].Value;
            if (r.Square[0].Game != null) r.Cells = new List<int>(r.Square[0].Game.Path);
            return r;
        }

        static SquarePlayer Play(Games games, List<double> handles, bool fast)
        {
            var p = new SquarePlayer { Handles = handles };
            List<DecidingPrice> used = Used(games.Game.Square, handles);
            foreach (DecidingPrice d in used)
            {
                if (d.Fact == null) continue;
                PriceReading fact = games.Read(d.Fact, true);
                p.Prices.Add(fact);
                if (!fact.InRange) p.Failures.Add(SquareFailure.FactOutOfRange);
            }
            if (fast && p.Failures.Count > 0) return p;

            p.Game = games.At(handles);
            p.Reached = p.Game.Result == PlayResult.Won;
            p.Died = p.Game.Result == PlayResult.Lost;
            if (!p.Reached) p.Failures.Insert(0, p.Died ? SquareFailure.Died : SquareFailure.DidNotReachGoal);
            if (fast && p.Failures.Count > 0) return p;
            int first = 0;   // the prices stand before the facts
            foreach (DecidingPrice d in used)
            {
                if (d.Measure == null) continue;
                PriceReading price = games.Read(d.Measure, handles, true);
                p.Prices.Insert(first++, price);
                // A player that did not reach the goal has not paid its
                // price in full, so only the first failure is named.
                if (p.Reached && !price.InRange) p.Failures.Add(SquareFailure.PriceOutOfRange);
            }
            return p;
        }

        // ── How far a level is from fitting (the guided change loop) ────────

        // The score of a player that did not reach the goal: higher than any
        // level where it did.
        public const double NotReached = 100;

        // How far the player's deciding prices lie from their ranges. For each
        // price out of range: the distance to the nearest end of the range,
        // divided by the spread of that price at the point on the development
        // levels, so that steps and HP can be added. 0 when the level fits.
        // A player that played and did not reach the goal scores NotReached.
        // A player that did not play, because a map fact was out of range
        // (the fast check), adds 1 for its prices, which were not read.
        public static double Score(PlayerSquare q, IList<double> handles, SquarePlayer p)
        {
            if (p.Game != null && !p.Reached) return NotReached;
            PointRow row = q?.Table?.At(handles);
            double score = p.Game == null && p.Failures.Count > 0 ? 1 : 0;
            foreach (PriceReading r in p.Prices)
            {
                if (!r.Decides || r.InRange) continue;
                int distance = r.Value < r.Min ? r.Min - r.Value : r.Value - r.Max;
                score += distance / (double)Spread(q, row, r);
            }
            return score;
        }

        // The spread of a price or map fact at the point on the development
        // levels where the player reached the goal (highest minus lowest), at
        // least 1.
        public static int Spread(PlayerSquare q, PointRow row, PriceReading r)
        {
            int[] values = null;
            if (r.IsFact) q?.Table?.Facts.TryGetValue(r.Id, out values);
            else row?.Prices.TryGetValue(r.Id, out values);
            if (values == null || row == null) return 1;
            int lo = int.MaxValue, hi = int.MinValue;
            for (int i = 0; i < values.Length; ++i)
            {
                if (!row.Reached[i]) continue;
                lo = Math.Min(lo, values[i]);
                hi = Math.Max(hi, values[i]);
            }
            return hi > lo ? hi - lo : 1;
        }

        // Plays the point and the counterparts its deciding prices need on a
        // level, in full, and scores how far the level is from fitting. The
        // ranges are the designer's. Null when the goal cannot be read at the
        // point.
        public static SquareReading ReadAt(GameDefinition game, Level level, ulong seed, List<double> handles)
        {
            PlayerSquare q = game.Square;
            if (handles == null || q?.Table?.At(handles) == null) return null;
            var games = new Games(game, level, seed);
            var r = new SquareReading { Player = Play(games, handles, false) };
            foreach (DecidingPrice d in Used(q, handles))
                if (d.Measure != null && IsPrice(d.Measure) && !r.Counterparts.ContainsKey(d.Measure.Scale))
                    r.Counterparts[d.Measure.Scale] = games.At(q.Counterpart(handles, d.Measure.Scale));
            r.Score = Score(q, handles, r.Player);
            return r;
        }

        // True for a price against a counterpart, by its measure's id.
        public static bool IsPrice(PlayerSquare q, string id)
        {
            PointMeasure m = q?.Measures.Find(x => x.Id == id);
            return m != null && IsPrice(m);
        }

        // The games of one level, each player once.
        class Games
        {
            public readonly GameDefinition Game;
            readonly Level level;
            readonly ulong seed;
            readonly Dictionary<string, Playtrace> played = new Dictionary<string, Playtrace>();

            public Games(GameDefinition game, Level level, ulong seed)
            {
                Game = game;
                this.level = level;
                this.seed = seed;
            }

            public Playtrace At(IList<double> handles)
            {
                string key = string.Join(" ", handles);
                if (!played.TryGetValue(key, out Playtrace t))
                    played[key] = t = Agents.Play(Game, level, seed, PointPlay.Player(Game, handles));
                return t;
            }

            public PriceReading Read(PointMeasure m, IList<double> handles, bool decides)
            {
                // A number of the player's own game needs no counterpart.
                Playtrace t = At(handles), other = IsPrice(m) ? At(Game.Square.Counterpart(handles, m.Scale)) : t;
                var r = new PriceReading
                {
                    Id = m.Id, Label = m.Label, Unit = m.Unit, Decides = decides,
                    Value = (int)Math.Round(PointPlay.Read(Game, level, m, t, other).Value),
                };
                if (decides) SquareGoal.Read(m.Range, out r.Min, out r.Max);
                return r;
            }

            public PriceReading Read(PointFact f, bool decides)
            {
                var r = new PriceReading
                {
                    Id = f.Fact, Label = f.Label, Unit = f.Unit, IsFact = true, Decides = decides,
                    Value = MapFacts.Of(Game, level, f.Fact).Value,
                };
                if (decides) SquareGoal.Read(f.Range, out r.Min, out r.Max);
                return r;
            }
        }

        // ── The side card ───────────────────────────────────────────────────

        // What the other players do on a level: information for the designer.
        // Null when the goal is off or has nothing to test.
        public static SideCard Card(GameDefinition game, Level level, ulong seed)
        {
            List<double> handles = Picked(game);
            PlayerSquare q = game.Square;
            if (handles == null || q.Table?.At(handles) == null || Deciding(q, handles).Count == 0) return null;
            var games = new Games(game, level, seed);
            List<DecidingPrice> used = Used(q, handles);
            var card = new SideCard { Handles = handles };

            foreach (PointMeasure m in q.MeasuresAt(handles))
                if (!used.Exists(d => d.Measure == m)) card.Others.Add(games.Read(m, handles, false));
            foreach (PointFact f in q.FactsAt(handles))
                if (!used.Exists(d => d.Fact == f)) card.Others.Add(games.Read(f, false));

            var players = new List<List<double>> { handles };
            foreach (List<double> n in Neighbours(q, handles))
            {
                ++card.Neighbours;
                players.Add(n);
                List<DecidingPrice> near = Used(q, n);
                if (used.Count == 0 || !near.Select(d => d.Id).SequenceEqual(used.Select(d => d.Id))) continue;
                ++card.SamePrices;
                if (games.At(n).Result == PlayResult.Won &&
                    near.TrueForAll(d => (d.Measure != null ? games.Read(d.Measure, n, true) : games.Read(d.Fact, true)).InRange))
                    ++card.InRange;
            }
            foreach (List<double> p in players)
                if (games.At(p).Result == PlayResult.Lost && !card.Deaths.Exists(d => d.SequenceEqual(p))) card.Deaths.Add(p);
            return card;
        }

        // The points one step away on one or more scales, on the table.
        static List<List<double>> Neighbours(PlayerSquare q, List<double> handles)
        {
            var near = new List<List<double>> { new List<double>() };
            foreach (double h in handles)
                near = near.SelectMany(start => new[] { h - PointTable.Step, h, h + PointTable.Step },
                                       (start, at) => new List<double>(start) { at }).ToList();
            return near.FindAll(n => !n.SequenceEqual(handles) && q.Table.At(n) != null);
        }

        // ── Words ───────────────────────────────────────────────────────────

        // "(100, 50)"
        public static string At(IList<double> handles) => "(" + string.Join(", ", handles) + ")";

        // "The player at (100, 50) reached the exit. HP at the exit: 9 (asked 5 to 12)."
        static string Words(SquarePlayer p, string exit)
        {
            var said = new List<string>();
            string who = "The player at " + At(p.Handles);
            if (p.Game != null)
                said.Add(who + (p.Reached ? " reached " + exit + "." : p.Died ? " died." : " did not reach " + exit + "."));
            else
                said.Add(who + " did not play, because a map fact is out of range.");
            foreach (PriceReading r in p.Prices)
                if (r.IsFact || p.Reached)
                    said.Add(r.Label + ": " + r.Value + (r.InRange ? " (asked " : ", out of range (asked ") +
                             (r.IsFact && r.Min <= 0 ? "at most " + r.Max : r.Min + " to " + r.Max) + ").");
            return string.Join(" ", said);
        }
    }
}
