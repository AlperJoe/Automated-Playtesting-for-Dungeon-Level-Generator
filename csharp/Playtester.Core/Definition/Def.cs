// Part 1: a game as pure data. This file holds the categories, the builders
// that make a definition read like a list, and the checks on a definition.
//
// Write `using static Playtester.Core.Def;` to use the builders without a
// prefix, like the C++ definitions do with `using namespace def;`.

using System;
using System.Collections.Generic;

namespace Playtester.Core
{
    // The tabs the designer sees.
    public enum Category { Environment, MainCharacter, Threat, Supplement, Goal }

    public static class Def
    {
        public const int CategoryCount = 5;

        public static string CategoryName(Category c)
        {
            switch (c)
            {
                case Category.Environment:   return "Environment";
                case Category.MainCharacter: return "Main Character";
                case Category.Threat:        return "Threat";
                case Category.Supplement:    return "Supplement/Items";
                case Category.Goal:          return "Goal";
            }
            return "?";
        }

        // ── Parameter builders ──────────────────────────────────────────────

        public static Param Number(string id, string label, int value, int min, int max, string help = "")
        {
            return new Param
            {
                Id = id, Label = label, Help = help, Type = ParamType.Number,
                Value = value, Min = min, Max = max,
            };
        }

        public static Param AmountFixed(string id, string label, int value, int min, int max, string help = "")
        {
            Param p = Number(id, label, value, min, max, help);
            p.Type = ParamType.Amount;
            p.Random = false;
            p.Lo = value;
            p.Hi = value;
            return p;
        }

        public static Param AmountRange(string id, string label, int lo, int hi, int min, int max, string help = "")
        {
            Param p = Number(id, label, (lo + hi) / 2, min, max, help);
            p.Type = ParamType.Amount;
            p.Random = true;
            p.Lo = lo;
            p.Hi = hi;
            return p;
        }

        public static Param Toggle(string id, string label, bool on, string help = "")
        {
            Param p = Number(id, label, on ? 1 : 0, 0, 1, help);
            p.Type = ParamType.Toggle;
            return p;
        }

        public static Param Choice(string id, string label, IList<string> options, int index, string help = "")
        {
            Param p = Number(id, label, index, 0, options.Count == 0 ? 0 : options.Count - 1, help);
            p.Type = ParamType.Choice;
            p.Options = new List<string>(options);
            return p;
        }

        // Chainable setters. Like the C++ ones they return a changed copy.
        public static Param Fixed(Param p)  { p = p.Clone(); p.Editable = false; return p; }                     // visible, not editable
        public static Param Hidden(Param p) { p = p.Clone(); p.Visible = false; p.Editable = false; return p; }  // not visible, not editable
        public static Param Quiet(Param p)  { p = p.Clone(); p.Quiet = true; return p; }                         // shown small, used always
        public static Param Bound(Param p, string generatorParam) { p = p.Clone(); p.GeneratorParam = generatorParam; return p; }
        // A Choice with one short line of help per option, in the options' order.
        public static Param OptionHelp(Param p, params string[] help) { p = p.Clone(); p.OptionHelp = new List<string>(help); return p; }

        public static Effect ChangeStat(string stat, string param, int sign = +1)
        {
            return new Effect { Kind = EffectKind.ChangeStat, Stat = stat, Param = param, Sign = sign };
        }

        public static Effect RemoveSelf() => new Effect { Kind = EffectKind.Remove };

        public static List<Param> CloneParams(List<Param> list)
        {
            var copy = new List<Param>(list.Count);
            foreach (var p in list) copy.Add(p.Clone());
            return copy;
        }

        // The value of a setting such as a check's "enabled" or "min".
        public static int Setting(Check check, string paramId, int fallback)
        {
            foreach (var p in check.Settings)
                if (p.Id == paramId) return p.Value;
            return fallback;
        }

        // ── Validation ──────────────────────────────────────────────────────

        // Problems a programmer made in a definition: repeated ids or symbols,
        // or a reference to an object, stat or parameter that does not exist.
        // An empty list means the definition is consistent.
        public static List<string> Validate(GameDefinition game)
        {
            var problems = new List<string>();
            void Problem(string s) => problems.Add(game.Id + ": " + s);

            var ids = new HashSet<string>();
            var symbols = new HashSet<char>();
            foreach (var o in game.Objects)
            {
                if (string.IsNullOrEmpty(o.Id)) Problem("an object has no id");
                if (!ids.Add(o.Id)) Problem("object id '" + o.Id + "' is used twice");
                if (o.Look.HasIcon && !Look.IsValidIconName(o.Look.Icon))
                    Problem("object '" + o.Id + "' has the icon name '" + o.Look.Icon +
                            "'; use only lower-case letters, digits, '-' and '_'");
                if (o.Symbol != '\0')
                {
                    if (o.Layer == Layer.None)
                        Problem("object '" + o.Id + "' has a symbol but is not on the map");
                    if (!symbols.Add(o.Symbol))
                        Problem("symbol '" + o.Symbol + "' is used twice");
                }
                var pids = new HashSet<string>();
                foreach (var list in new[] { o.Properties, o.Placement })
                    foreach (var p in list)
                        if (!pids.Add(p.Id))
                            Problem("object '" + o.Id + "' has parameter '" + p.Id + "' twice");
                foreach (var b in o.Behaviors)
                    foreach (var e in b.Effects)
                    {
                        if (e.Kind != EffectKind.ChangeStat) continue;
                        if (game.StatIndex(e.Stat) < 0)
                            Problem("object '" + o.Id + "' changes unknown stat '" + e.Stat + "'");
                        bool found = false;
                        foreach (var p in o.Properties) found |= p.Id == e.Param;
                        if (!found)
                            Problem("object '" + o.Id + "' reads unknown property '" + e.Param + "'");
                    }
            }

            var sids = new HashSet<string>();
            foreach (var s in game.Stats)
            {
                if (!sids.Add(s.Id)) Problem("stat '" + s.Id + "' is used twice");
                if (!string.IsNullOrEmpty(s.StartParam) && game.FindParam(s.StartObject, s.StartParam) == null)
                    Problem("stat '" + s.Id + "' starts from unknown parameter '" + s.StartObject +
                            "." + s.StartParam + "'");
                if (!string.IsNullOrEmpty(s.MaxStat) && game.StatIndex(s.MaxStat) < 0)
                    Problem("stat '" + s.Id + "' has unknown upper limit '" + s.MaxStat + "'");
            }

            void CheckCondition(Condition c)
            {
                if (c.Kind == ConditionKind.OnObject && game.ObjectIndex(c.Object) < 0)
                    Problem("a condition refers to unknown object '" + c.Object + "'");
                if (c.Kind != ConditionKind.OnObject && game.StatIndex(c.Stat) < 0)
                    Problem("a condition refers to unknown stat '" + c.Stat + "'");
            }
            foreach (var c in game.Goal.Win) CheckCondition(c);
            foreach (var c in game.Goal.Lose) CheckCondition(c);
            if (game.Goal.Win.Count == 0) Problem("the goal has no win condition");

            var cids = new HashSet<string>();
            foreach (var c in game.Goal.Checks)
                if (!cids.Add(c.Id)) Problem("check '" + c.Id + "' is used twice");
            foreach (var c in game.Goal.Checks)
            {
                if (c.Kind != CheckKind.SpectrumEnds) continue;
                Spectrum s = game.FindSpectrum(c.Spectrum);
                if (s == null || s.Points.Count < 2)
                    Problem("check '" + c.Id + "' needs a spectrum with two ends, not '" + c.Spectrum + "'");
                if (!c.NeedsAgents) Problem("check '" + c.Id + "' plays agents, so it must say NeedsAgents");
                if (!Measures.Known(game, c.TopMeasure)) Problem("check '" + c.Id + "' needs a known TopMeasure, not '" + c.TopMeasure + "'");
                if (!Measures.Known(game, c.BottomMeasure)) Problem("check '" + c.Id + "' needs a known BottomMeasure, not '" + c.BottomMeasure + "'");
            }

            foreach (var c in game.Goal.Checks)
            {
                if (c.Kind != CheckKind.Players) continue;
                if (!c.NeedsAgents) Problem("check '" + c.Id + "' plays agents, so it must say NeedsAgents");
                if (c.Players.Count == 0) Problem("check '" + c.Id + "' needs at least one player");
                foreach (PlayerGoal p in c.Players)
                {
                    if (p.Scales.Count > 0)
                    {
                        if (p.Scales.Count != p.Handles.Count) Problem("check '" + c.Id + "': player '" + p.Name + "' needs one handle per scale");
                        foreach (string s in p.Scales)
                            if (game.FindSpectrum(s) == null) Problem("check '" + c.Id + "': player '" + p.Name + "' stands on an unknown scale '" + s + "'");
                    }
                    else if (game.FindPersona(p.Persona) == null)
                        Problem("check '" + c.Id + "': player '" + p.Name + "' needs scales or a known persona, not '" + p.Persona + "'");
                    if (!Measures.Known(game, p.Measure)) Problem("check '" + c.Id + "': player '" + p.Name + "' needs a known measure, not '" + p.Measure + "'");
                    foreach (string id in new[] { p.MinSetting, p.MaxSetting })
                        if (!string.IsNullOrEmpty(id) && !c.Settings.Exists(s => s.Id == id))
                            Problem("check '" + c.Id + "': player '" + p.Name + "' names a setting it does not have, '" + id + "'");
                }
            }

            bool hpWatched = false;
            foreach (var c in game.Goal.Lose)
                if (c.Kind == ConditionKind.StatAtMost && game.StatIndex(c.Stat) >= 0) hpWatched = true;
            var pids2 = new HashSet<string>();
            foreach (var p in game.Personas)
            {
                if (p.HpLeft != 0 && !hpWatched)
                    Problem("persona '" + p.Id + "' values HP left, but no lose condition watches a stat like HP");
                if (string.IsNullOrEmpty(p.Id)) Problem("a persona has no id");
                if (!pids2.Add(p.Id)) Problem("persona id '" + p.Id + "' is used twice");
                if (p.Step >= 0)
                    Problem("persona '" + p.Id + "' must lose points for each step, or its agent never ends the game");
                if (p.Depth < 1) Problem("persona '" + p.Id + "' must plan at least one target ahead");
                if (!(p.Risk >= 0))
                    Problem("persona '" + p.Id + "' needs a risk of 0 (the best case) or more");
                foreach (var w in p.Takes)
                    if (game.ObjectIndex(w.Object) < 0)
                        Problem("persona '" + p.Id + "' values unknown object '" + w.Object + "'");
            }

            var spectrumIds = new HashSet<string>();
            foreach (var s in game.Spectra)
            {
                if (string.IsNullOrEmpty(s.Id)) Problem("a spectrum has no id");
                if (!spectrumIds.Add(s.Id)) Problem("spectrum id '" + s.Id + "' is used twice");
                if (s.Points.Count < 2) Problem("spectrum '" + s.Id + "' needs at least two reference personas");
                else if (s.Points[0].At != 0 || s.Points[s.Points.Count - 1].At != 100)
                    Problem("spectrum '" + s.Id + "' must have reference personas at 0 and at 100");
                int depth = -1;
                double risk = double.NaN;
                for (int i = 0; i < s.Points.Count; ++i)
                {
                    if (i > 0 && !(s.Points[i].At > s.Points[i - 1].At))
                        Problem("spectrum '" + s.Id + "' lists its reference personas out of order");
                    Persona r = game.FindPersona(s.Points[i].Persona);
                    if (r == null)
                    {
                        Problem("spectrum '" + s.Id + "' names unknown persona '" + s.Points[i].Persona + "'");
                        continue;
                    }
                    if (depth >= 0 && r.Depth != depth)
                        Problem("spectrum '" + s.Id + "' mixes personas that plan to different depths");
                    depth = r.Depth;
                    if (!double.IsNaN(risk) && r.Risk != risk)
                        Problem("spectrum '" + s.Id + "' mixes personas that expect different damage");
                    risk = r.Risk;
                }
                foreach (string m in new[] { s.LowMeasure, s.HighMeasure })
                    if (!string.IsNullOrEmpty(m) && !Measures.Known(game, m))
                        Problem("spectrum '" + s.Id + "' names unknown measure '" + m + "'");
                if (s.Bend.Count > 0)
                {
                    bool ok = s.Bend.Count == 21;
                    for (int i = 1; ok && i < s.Bend.Count; ++i) if (s.Bend[i] < s.Bend[i - 1]) ok = false;
                    if (!ok) Problem("spectrum '" + s.Id + "' needs a bend of 21 points that never go down");
                    else
                        foreach (SpectrumPoint p in s.Points)
                            if (Math.Abs(s.PointAt(p.At) - p.At) > 1e-9)
                                Problem("spectrum '" + s.Id + "' bends its reference at " + p.At + " away from itself");
                }
            }

            if (game.Square != null)
            {
                PlayerSquare q = game.Square;
                if (q.Scales.Count == 0) Problem("the square needs at least one scale");
                foreach (string s in q.Scales)
                    if (game.FindSpectrum(s) == null) Problem("the square names unknown scale '" + s + "'");
                var measureIds = new HashSet<string>();
                foreach (PointMeasure m in q.Measures)
                {
                    if (string.IsNullOrEmpty(m.Id) || !measureIds.Add(m.Id)) Problem("the square's measure id '" + m.Id + "' is empty or used twice");
                    if (!Measures.Known(game, m.Measure) && !Measures.IsCompared(game, m.Measure))
                        Problem("the square's measure '" + m.Id + "' needs a known measure, not '" + m.Measure + "'");
                    int priced = q.Scales.IndexOf(m.Scale);
                    if (priced < 0) Problem("the square's measure '" + m.Id + "' prices a wish on unknown scale '" + m.Scale + "'");
                    if (m.Sides.Count != q.Scales.Count) Problem("the square's measure '" + m.Id + "' needs one side per scale");
                    else if (priced >= 0 && (m.Sides[priced] & ScaleSide.Middle) != 0)
                        Problem("the square's measure '" + m.Id + "' prices a wish at the middle of '" + m.Scale + "', where there is none");
                }
                foreach (PointFact f in q.Facts)
                {
                    if (!MapFacts.Known(game, f.Fact)) Problem("the square names unknown map fact '" + f.Fact + "'");
                    if (f.Sides.Count != 0 && f.Sides.Count != q.Scales.Count) Problem("the square's fact '" + f.Fact + "' needs one side per scale, or none");
                    if (f.Range.Count > 0 && f.Sides.Count == 0) Problem("the square's fact '" + f.Fact + "' has a range, but no side uses it");
                }
            }

            if (game.HeroStartObject() < 0) Problem("no object marks where the hero starts");
            if (game.LevelFiles.Count > 0 && game.DefaultGround() < 0)
                Problem("level files need a default ground object");
            return problems;
        }

        // Generator parameter values from every bound parameter in the definition.
        public static List<(string Name, int Value)> GeneratorValues(GameDefinition game)
        {
            var values = new List<(string Name, int Value)>();
            void Add(Param p)
            {
                if (string.IsNullOrEmpty(p.GeneratorParam)) return;
                if (p.Type == ParamType.Amount)
                {
                    values.Add((p.GeneratorParam + "_min", p.Random ? p.Lo : p.Value));
                    values.Add((p.GeneratorParam + "_max", p.Random ? p.Hi : p.Value));
                }
                else
                {
                    values.Add((p.GeneratorParam, p.Value));
                }
            }
            foreach (var o in game.Objects)
            {
                foreach (var p in o.Properties) Add(p);
                foreach (var p in o.Placement) Add(p);
            }
            return values;
        }
    }
}
